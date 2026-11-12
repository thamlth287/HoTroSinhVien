using System.Text;
using System.Text.RegularExpressions;
using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.Qldt;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.Academic;
using HoTroSinhVien.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Services.Qldt;

/// <summary>
/// Quy tắc an toàn:
/// - Tên đăng nhập QLĐT = mã SV trong token; sinh viên không kết nối được bằng tài khoản người khác.
/// - Mật khẩu không lưu, không ghi log, không đưa vào thông báo lỗi.
/// - Mỗi SV tối đa N lần / cửa sổ thời gian (mặc định 5 lần / 10 phút): tránh dò mật khẩu qua hệ thống mình
///   và tránh làm QLĐT quá tải (QLĐT có thể khoá tài khoản khi sai nhiều lần).
/// - Lỗi mạng/QLĐT -> 503, sai mật khẩu -> 422.
/// </summary>
public partial class QldtService : IQldtService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly IQldtClientFactory _clientFactory;
    private readonly IMemoryCache _cache;
    private readonly QldtOptions _options;
    private readonly ILogger<QldtService> _logger;

    public QldtService(AppDbContext db, TimeProvider timeProvider, IQldtClientFactory clientFactory, IMemoryCache cache,
        IOptions<QldtOptions> options, ILogger<QldtService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _clientFactory = clientFactory;
        _cache = cache;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<QldtCheckResponse> CheckAsync(string studentId, string studentCode, string password, CancellationToken cancellationToken = default)
    {
        await using var session = await OpenSessionAsync(studentId, studentCode, password, cancellationToken);
        var profile = session.Profile;
        return new QldtCheckResponse(profile.StudentCode, profile.FullName,
            $"Kết nối QLĐT thành công: {profile.StudentCode} - {profile.FullName}. Mật khẩu không được lưu.");
    }

    /// <summary>
    /// Đăng nhập QLĐT và xác nhận đúng tài khoản. Các bước đồng bộ sau (D4.3+) dùng lại session này
    /// rồi Dispose ngay khi xong.
    /// </summary>
    public async Task<QldtSession> OpenSessionAsync(string studentId, string studentCode, string password, CancellationToken cancellationToken)
    {
        // Mã SV gõ vào phải đúng tài khoản đang đăng nhập hệ thống: không cho kéo dữ liệu QLĐT của người khác
        // về tài khoản mình (kể cả khi biết mật khẩu của họ). Kiểm tra TRƯỚC khi gửi gì tới QLĐT.
        if (!string.Equals(NormalizeCode(studentCode), studentId, StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException(
                $"Mã sinh viên không khớp tài khoản đang đăng nhập ({studentId}). Chỉ kết nối được QLĐT của chính bạn.");
        }

        EnsureWithinLimit(studentId);

        var client = _clientFactory.Create();
        try
        {
            var login = await client.LoginAsync(studentId, password, cancellationToken);
            if (!login.Success)
            {
                if (login.LayoutChanged)
                {
                    _logger.LogWarning("QLĐT có thể đã đổi giao diện trang đăng nhập (SV {StudentId}): {Error}", studentId, login.Error);
                    throw new ExternalServiceException("Giao diện QLĐT đã thay đổi, hệ thống chưa đọc được. Vui lòng báo quản trị viên.");
                }
                _logger.LogInformation("SV {StudentId} đăng nhập QLĐT không thành công", studentId);
                throw new BusinessRuleException(login.Error ?? "Đăng nhập QLĐT không thành công.");
            }

            var profile = await client.GetProfileAsync(cancellationToken);
            if (profile is null)
            {
                _logger.LogWarning("Không đọc được hồ sơ QLĐT của SV {StudentId}", studentId);
                throw new ExternalServiceException("Đăng nhập được QLĐT nhưng không đọc được hồ sơ sinh viên. Thử lại sau.");
            }
            if (!string.Equals(profile.StudentCode, studentId, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Hồ sơ QLĐT ({QldtCode}) không khớp tài khoản {StudentId}", profile.StudentCode, studentId);
                throw new BusinessRuleException("Tài khoản QLĐT không khớp mã sinh viên của bạn.");
            }

            _logger.LogInformation("SV {StudentId} kết nối QLĐT thành công", studentId);
            var session = new QldtSession(client, profile);
            client = null;   // session giữ client, Dispose khi xong
            return session;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("Không kết nối được QLĐT (SV {StudentId}): {Error}", studentId, ex.Message);
            throw new ExternalServiceException("Không kết nối được QLĐT. QLĐT có thể đang quá tải hoặc bảo trì, thử lại sau.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("QLĐT phản hồi quá {Seconds} giây (SV {StudentId})", _options.TimeoutSeconds, studentId);
            throw new ExternalServiceException("QLĐT phản hồi quá chậm. Thử lại sau ít phút.");
        }
        finally
        {
            client?.Dispose();
        }
    }

    // ===================== D4.3 - Môn được đăng ký =====================

    public async Task<RegistrationCoursesResponse> SyncRegistrationCoursesAsync(
        string studentId, QldtLoginRequest request, CancellationToken cancellationToken = default)
    {
        // ---- 1. Đọc QLĐT: trang Đăng ký học + bảng lớp của từng môn (D4.4) ----
        QldtStudyRegisterPage.Result page;
        List<QldtStudyRegisterPage.ClassRow> registeredRows;
        var classesByOption = new Dictionary<string, List<QldtStudyRegisterPage.ClassRow>>();
        var warnings = new List<string>();

        await using (var session = await OpenSessionAsync(studentId, request.StudentCode, request.Password, cancellationToken))
        {
            try
            {
                var (url, html) = await session.Client.GetPageAsync(QldtStudyRegisterPage.Path, cancellationToken);
                page = QldtStudyRegisterPage.Parse(html);
                registeredRows = QldtStudyRegisterPage.ParseClassGrid(html, "gridRegistered");

                if (page.HasCourseSelect && page.Courses.Count > 0)
                {
                    await ReadClassesOfCoursesAsync(session.Client, url, html, page.Courses, classesByOption, warnings, cancellationToken);
                }
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning("Không mở được trang Đăng ký học QLĐT (SV {StudentId}): {Error}", studentId, ex.Message);
                throw new ExternalServiceException("Không mở được trang Đăng ký học trên QLĐT. Thử lại sau.");
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new ExternalServiceException("QLĐT phản hồi quá chậm. Thử lại sau ít phút.");
            }
        }   // đọc xong là huỷ phiên QLĐT ngay, trước khi ghi CSDL

        if (!page.HasCourseSelect || page.Term is null || page.AcademicYear is null)
        {
            _logger.LogWarning("Trang Đăng ký học QLĐT không đúng cấu trúc (SV {StudentId})", studentId);
            throw new ExternalServiceException("Giao diện trang Đăng ký học trên QLĐT đã thay đổi, hệ thống chưa đọc được. Vui lòng báo quản trị viên.");
        }

        var semesterName = $"{page.AcademicYear}_{page.Term}";
        var semester = await _db.Semesters.FirstOrDefaultAsync(s => s.Name == semesterName, cancellationToken)
                       ?? throw new BusinessRuleException(
                           $"QLĐT đang mở đăng ký cho {SemesterRules.DisplayNameOf(semesterName)} nhưng hệ thống chưa có học kỳ này. Báo quản trị viên tạo học kỳ {semesterName}.");

        if (page.Courses.Count == 0)
        {
            throw new BusinessRuleException(
                $"QLĐT chưa có môn nào để đăng ký cho {SemesterRules.DisplayNameOf(semesterName)} (có thể chưa mở đợt đăng ký). Danh sách cũ được giữ nguyên.");
        }

        var now = _timeProvider.GetVietnamNow();

        // ---- 2. Mã học phần của từng môn: bảng lớp của môn -> bảng lớp đã đăng ký -> (sau cùng) theo tên ----
        string? CodeOf(QldtStudyRegisterPage.CourseOption option)
        {
            if (classesByOption.TryGetValue(option.QldtValue, out var rows) && rows.Count > 0)
            {
                return rows.GroupBy(r => r.CourseCode).OrderByDescending(g => g.Count()).First().Key;
            }
            var registered = RegisteredOf(option, registeredRows);
            return registered?.CourseCode;
        }

        var catalog = await _db.Courses.ToListAsync(cancellationToken);
        var byCode = catalog.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);
        var byName = catalog.ToLookup(c => NameKey(c.Name));
        var coursesCreated = new List<string>();

        Course? ResolveCourse(QldtStudyRegisterPage.CourseOption option)
        {
            var code = CodeOf(option);
            if (code is not null)
            {
                if (byCode.TryGetValue(code, out var existing))
                {
                    return existing;
                }
                if (System.Text.RegularExpressions.Regex.IsMatch(code, CourseRules.CodePattern))
                {
                    // Danh mục chưa có môn này -> thêm (giống D3b khi nhập file)
                    var name = CourseRules.NormalizeName(option.Name);
                    var course = new Course
                    {
                        Code = CourseRules.NormalizeCode(code),
                        Name = name.Length > CourseRules.NameMaxLength ? name[..CourseRules.NameMaxLength] : name,
                        Credits = option.Credits,
                        CountsTowardGpa = !GradeRules.LooksNonGpa(name),
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    _db.Courses.Add(course);
                    byCode[course.Code] = course;
                    coursesCreated.Add($"{course.Code} - {course.Name}");
                    return course;
                }
                warnings.Add($"Mã học phần \"{code}\" của môn {option.Name} không hợp lệ, bỏ qua.");
            }

            var candidates = byName[NameKey(option.Name)].ToList();
            return candidates.Count == 1 ? candidates[0] : candidates.SingleOrDefault(c => c.Credits == option.Credits);
        }

        var courseOfOption = page.Courses.ToDictionary(o => o.QldtValue, ResolveCourse);

        // ---- 3. Lớp học phần: thêm lớp mới (nguồn QLDT), cập nhật lớp nguồn QLDT, KHÔNG ghi đè lớp Admin ----
        var summary = await UpsertSectionsAsync(semester, page.Courses, courseOfOption, classesByOption, registeredRows, warnings, now, cancellationToken);

        // ---- 4. Danh sách môn được đăng ký của SV: thay toàn bộ (+ D4.5 phương án lớp đã đăng ký) ----
        (int? Id, bool Created, int Count, int Deleted, int Moved) plan = (null, false, 0, 0, 0);
        var rows = page.Courses.Select(option =>
        {
            var registered = RegisteredOf(option, registeredRows);
            var course = courseOfOption[option.QldtValue];
            return new StudentRegistrationCourse
            {
                StudentId = studentId,
                SemesterId = semester.SemesterId,
                CourseName = option.Name.Length > 200 ? option.Name[..200] : option.Name,
                Credits = option.Credits,
                Course = course,
                QldtValue = option.QldtValue.Length > 50 ? option.QldtValue[..50] : option.QldtValue,
                RegisteredSectionCode = registered?.SectionCode,
                SyncedAt = now
            };
        })
        .GroupBy(r => NameKey(r.CourseName)).Select(g => g.First())
        .ToList();

        await using (var transaction = await _db.Database.BeginTransactionAsync(cancellationToken))
        {
            await _db.StudentRegistrationCourses
                .Where(r => r.StudentId == studentId && r.SemesterId == semester.SemesterId)
                .ExecuteDeleteAsync(cancellationToken);
            _db.StudentRegistrationCourses.AddRange(rows);
            try
            {
                await _db.SaveChangesAsync(cancellationToken);   // môn mới + lớp + danh sách: 1 lần lưu
                plan = await UpsertRegisteredPlanAsync(studentId, semester, registeredRows, warnings, now, cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
            {
                // Hai sinh viên cùng lúc thêm cùng một lớp/môn mới
                throw new ConflictException("Đang có người khác đồng bộ cùng lớp từ QLĐT. Vui lòng thử lại sau vài giây.");
            }
            await transaction.CommitAsync(cancellationToken);
        }

        _logger.LogInformation(
            "SV {StudentId} đồng bộ QLĐT học kỳ {Semester}: {Courses} môn, lớp đọc {Read}, thêm {Created}, cập nhật {Updated}",
            studentId, semesterName, rows.Count, summary.ClassesRead, summary.Created, summary.Updated);

        var result = await GetRegistrationCoursesAsync(studentId, semester.SemesterId, cancellationToken);
        var noSections = result.Courses.Count(c => c.SectionCount == 0);
        var message = $"Đã lấy {rows.Count} môn được đăng ký {SemesterRules.DisplayNameOf(semesterName)} từ QLĐT"
                      + $" ({summary.ClassesRead} lớp đọc được: thêm {summary.Created} lớp mới, cập nhật {summary.Updated} lớp)."
                      + (summary.CoursesWithoutClasses.Count > 0
                          ? $" QLĐT không hiển thị lớp cho {summary.CoursesWithoutClasses.Count} môn (có thể ngoài đợt đăng ký)."
                          : "")
                      + (noSections > 0 ? $" {noSections} môn vẫn chưa có lớp nào." : "")
                      + (page.RegistrationPeriod is { } period ? $" Hạn đăng ký trên QLĐT: {period}." : "")
            + (plan.Id is null
                ? " QLĐT chưa ghi nhận lớp nào bạn đã đăng ký."
                : plan.Created
                    ? $" Đã tạo phương án \"{PlanRules.QldtPlanName}\" ({plan.Count} lớp) và đặt làm phương án chính."
                    : $" Phương án \"{PlanRules.QldtPlanName}\" đã cập nhật ({plan.Count} lớp).")
            + (plan.Deleted > 0
                ? $" Đã xoá {plan.Deleted} phương án thử vì bạn đã đăng ký thật"
                  + (plan.Moved > 0 ? $" (chuyển {plan.Moved} môn cá nhân sang lịch đã đăng ký)." : ".")
                : "");
        return result with
        {
            Message = message,
            Sync = summary with
            {
                CoursesCreated = coursesCreated,
                Warnings = warnings.Distinct().Take(30).ToList(),
                RegisteredPlanId = plan.Id,
                RegisteredPlanCreated = plan.Created,
                RegisteredSections = plan.Count,
                DeletedPlans = plan.Deleted,
                MovedCustomCourses = plan.Moved
            }
        };
    }

    /// <summary>
    /// D4.5 - Phương án "Đã đăng ký trên QLĐT" = đúng các lớp QLĐT ghi nhận bạn đã đăng ký.
    /// Người dùng chốt (09/11/2026): trước khi đăng ký được tạo nhiều phương án thử; đăng ký xong thì
    /// học kỳ CHỈ CÒN lịch đã đăng ký:
    /// - Tạo/cập nhật phương án QLĐT (giữ môn cá nhân của nó), luôn là phương án chính.
    /// - Xoá mọi phương án thử của học kỳ; môn cá nhân của phương án thử đang là chính được chuyển sang
    ///   (bỏ môn trùng tên, tối đa theo PlanRules).
    /// - QLĐT không có lớp đã đăng ký nào: không tạo/không đổi/không xoá gì (tránh xoá nhầm khi QLĐT trả trang thiếu).
    /// Chạy trong giao dịch của lần đồng bộ.
    /// </summary>
    private async Task<(int? Id, bool Created, int Count, int Deleted, int Moved)> UpsertRegisteredPlanAsync(
        string studentId, Semester semester, IReadOnlyList<QldtStudyRegisterPage.ClassRow> registeredRows,
        List<string> warnings, DateTime now, CancellationToken cancellationToken)
    {
        var codes = registeredRows.Select(r => SectionRules.Normalize(r.SectionCode)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (codes.Count == 0)
        {
            return (null, false, 0, 0, 0);
        }

        var sectionIds = await _db.CourseSections
            .Where(s => s.SemesterId == semester.SemesterId && codes.Contains(s.SectionCode))
            .Select(s => new { s.SectionId, s.SectionCode })
            .ToListAsync(cancellationToken);
        foreach (var missing in codes.Where(c => !sectionIds.Any(s => string.Equals(s.SectionCode, c, StringComparison.OrdinalIgnoreCase))))
        {
            warnings.Add($"Lớp đã đăng ký {missing} không đọc được lịch nên chưa có trong phương án.");
        }

        var plan = await _db.SchedulePlans.Include(p => p.Sections).Include(p => p.CustomCourses)
            .FirstOrDefaultAsync(p => p.StudentId == studentId && p.SemesterId == semester.SemesterId
                                      && p.Source == PlanRules.Sources.Qldt, cancellationToken);
        var created = plan is null;
        if (plan is null)
        {
            // Tên không trùng phương án SV tự đặt
            var names = await _db.SchedulePlans
                .Where(p => p.StudentId == studentId && p.SemesterId == semester.SemesterId)
                .Select(p => p.Name).ToListAsync(cancellationToken);
            var name = PlanRules.QldtPlanName;
            for (var i = 2; names.Contains(name, StringComparer.CurrentCultureIgnoreCase); i++)
            {
                name = $"{PlanRules.QldtPlanName} ({i})";
            }

            plan = new SchedulePlan
            {
                StudentId = studentId,
                SemesterId = semester.SemesterId,
                Name = name,
                Source = PlanRules.Sources.Qldt,
                Note = "Tự tạo từ các lớp đã đăng ký trên QLĐT. Đồng bộ lại để cập nhật.",
                IsPrimary = false,
                CreatedAt = now
            };
            _db.SchedulePlans.Add(plan);
        }

        // Thay danh sách lớp theo kiểu so sánh (không xoá rồi thêm lại cùng khoá)
        var wanted = sectionIds.Select(s => s.SectionId).ToHashSet();
        plan.Sections.RemoveAll(ps => !wanted.Contains(ps.SectionId));
        foreach (var id in wanted.Where(id => plan.Sections.All(ps => ps.SectionId != id)))
        {
            plan.Sections.Add(new PlanSection { SectionId = id, AddedAt = now });
        }
        plan.SyncedAt = now;
        plan.UpdatedAt = now;

        // Phương án thử của học kỳ: chuyển môn cá nhân của phương án đang là chính, rồi xoá hết
        var trials = await _db.SchedulePlans
            .Include(p => p.CustomCourses).ThenInclude(c => c.Sessions)
            .Where(p => p.StudentId == studentId && p.SemesterId == semester.SemesterId && p.Source != PlanRules.Sources.Qldt)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var moved = 0;
        var donor = trials.FirstOrDefault(p => p.IsPrimary) ?? trials.OrderByDescending(p => p.UpdatedAt).FirstOrDefault();
        if (donor is not null)
        {
            foreach (var custom in donor.CustomCourses.OrderBy(c => c.CreatedAt))
            {
                if (plan.CustomCourses.Count >= PlanRules.MaxCustomCoursesPerPlan
                    || plan.CustomCourses.Any(c => string.Equals(c.Name, custom.Name, StringComparison.CurrentCultureIgnoreCase)))
                {
                    continue;
                }
                plan.CustomCourses.Add(new PlanCustomCourse
                {
                    Name = custom.Name,
                    Note = custom.Note,
                    CreatedAt = now,
                    Sessions = custom.Sessions.Select(x => new PlanCustomSession
                    {
                        DayOfWeek = x.DayOfWeek, StartPeriod = x.StartPeriod, EndPeriod = x.EndPeriod,
                        Room = x.Room, StartWeek = x.StartWeek, EndWeek = x.EndWeek
                    }).ToList()
                });
                moved++;
            }
        }

        _db.SchedulePlans.RemoveRange(trials);   // lớp đã chọn + môn cá nhân của chúng xoá theo (CASCADE)
        await _db.SaveChangesAsync(cancellationToken);

        // Phương án thử (có thể là chính cũ) đã xoá ở lần lưu trên -> giờ mới đặt phương án QLĐT làm chính,
        // không vi phạm ux_schedule_plans_primary
        if (!plan.IsPrimary)
        {
            plan.IsPrimary = true;
            await _db.SaveChangesAsync(cancellationToken);
        }

        return (plan.PlanId, created, wanted.Count, trials.Count, moved);
    }

    /// <summary>Với mỗi môn: chọn môn ở ô "Chọn học phần" rồi bấm "Hiển thị lớp" (một lần gửi form ASP.NET).</summary>
    private async Task ReadClassesOfCoursesAsync(
        KmaQldtClient client, Uri pageUrl, string pageHtml, IReadOnlyList<QldtStudyRegisterPage.CourseOption> courses,
        Dictionary<string, List<QldtStudyRegisterPage.ClassRow>> result, List<string> warnings, CancellationToken cancellationToken)
    {
        var doc = KmaQldtClient.Load(pageHtml);
        var button = doc.DocumentNode.SelectSingleNode("//input[@name='btnViewCourseClass']");
        if (button is null)
        {
            warnings.Add("Trang Đăng ký học không có nút \"Hiển thị lớp\" - chỉ lấy được lớp đã đăng ký.");
            return;
        }
        var buttonValue = System.Net.WebUtility.HtmlDecode(button.GetAttributeValue("value", "Hiển thị lớp"));
        var form = KmaQldtClient.ReadFormFields(doc);

        foreach (var course in courses)
        {
            var post = new Dictionary<string, string>(form)
            {
                ["drpCourse"] = course.QldtValue,
                ["drpWeekDay"] = "0",
                ["__EVENTTARGET"] = "",
                ["__EVENTARGUMENT"] = "",
                ["btnViewCourseClass"] = buttonValue
            };
            try
            {
                var html = await client.PostPageAsync(pageUrl, post, cancellationToken);
                result[course.QldtValue] = QldtStudyRegisterPage.ParseClassGrid(html, "gridRegistration");

                // Dùng __VIEWSTATE mới nhất cho lần gửi sau (cách WebForms hoạt động)
                var next = KmaQldtClient.ReadFormFields(KmaQldtClient.Load(html));
                if (next.ContainsKey("__VIEWSTATE"))
                {
                    form = next;
                }
            }
            catch (HttpRequestException ex)
            {
                warnings.Add($"Không đọc được lớp của môn {course.Name}: {ex.Message}");
            }
        }
    }

    private async Task<SectionSyncSummary> UpsertSectionsAsync(
        Semester semester,
        IReadOnlyList<QldtStudyRegisterPage.CourseOption> options,
        IReadOnlyDictionary<string, Course?> courseOfOption,
        IReadOnlyDictionary<string, List<QldtStudyRegisterPage.ClassRow>> classesByOption,
        IReadOnlyList<QldtStudyRegisterPage.ClassRow> registeredRows,
        List<string> warnings, DateTime now, CancellationToken cancellationToken)
    {

        // Gom lớp: bảng lớp từng môn + lớp đã đăng ký (lớp đã đăng ký có thể không còn trong bảng lớp ngoài đợt)
        var all = new Dictionary<string, (QldtStudyRegisterPage.ClassRow Row, Course Course)>(StringComparer.OrdinalIgnoreCase);
        var withoutClasses = new List<string>();
        foreach (var option in options)
        {
            var course = courseOfOption[option.QldtValue];
            var rows = classesByOption.GetValueOrDefault(option.QldtValue) ?? [];
            if (rows.Count == 0)
            {
                withoutClasses.Add(option.Name);
            }

            var registered = RegisteredOf(option, registeredRows);
            foreach (var row in registered is null ? rows : rows.Append(registered))
            {
                var code = SectionRules.Normalize(row.SectionCode);
                if (course is null || code.Length > SectionRules.CodeMaxLength)
                {
                    continue;
                }
                all.TryAdd(code, (row, course));
            }
        }

        var (created, updated, kept) = await ApplyClassRowsAsync(semester, all, warnings, now, cancellationToken);
        return new SectionSyncSummary(all.Count, created, updated, kept, withoutClasses, [], []);
    }

    /// <summary>
    /// Ghi các lớp đọc từ QLĐT vào course_sections (dùng chung D4.4 và D5):
    /// thêm lớp mới (nguồn QLDT), cập nhật lịch lớp nguồn QLDT, KHÔNG ghi đè lịch lớp Admin đã nhập.
    /// Chưa SaveChanges - người gọi lưu trong giao dịch của mình.
    /// </summary>
    private async Task<(int Created, int Updated, int Kept)> ApplyClassRowsAsync(
        Semester semester,
        IReadOnlyDictionary<string, (QldtStudyRegisterPage.ClassRow Row, Course Course)> all,
        List<string> warnings, DateTime now, CancellationToken cancellationToken)
    {
        var weeks = SemesterRules.WeeksBetween(semester.StartDate, semester.EndDate);
        var codes = all.Keys.ToList();
        var existing = await _db.CourseSections.Include(s => s.Sessions)
            .Where(s => s.SemesterId == semester.SemesterId && codes.Contains(s.SectionCode))
            .ToDictionaryAsync(s => s.SectionCode, StringComparer.OrdinalIgnoreCase, cancellationToken);

        int created = 0, updated = 0, kept = 0;
        foreach (var (code, (row, course)) in all)
        {
            var room = row.Location?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (room is { Length: > SectionRules.RoomMaxLength }) room = room[..SectionRules.RoomMaxLength];
            var lecturer = row.Lecturer is { Length: > SectionRules.LecturerMaxLength } l ? l[..SectionRules.LecturerMaxLength] : row.Lecturer;
            short? capacity = row.Capacity is > 0 and <= SectionRules.MaxCapacity ? row.Capacity : null;

            existing.TryGetValue(code, out var section);
            if (section is not null && section.Source != SectionRules.Sources.Qldt)
            {
                // Lớp Admin nhập: giữ nguyên lịch; chỉ điền giảng viên nếu file để trống
                if (string.IsNullOrEmpty(section.LecturerName) && !string.IsNullOrEmpty(lecturer))
                {
                    section.LecturerName = lecturer;
                    section.UpdatedAt = now;
                }
                kept++;
                continue;
            }

            var (sessions, problems) = QldtScheduleText.Parse(row.TimeText, semester.StartDate, weeks, room);
            if (problems.Count > 0 || sessions.Count == 0 || sessions.Count > SectionRules.MaxSessions || HasOverlap(sessions))
            {
                var why = problems.Count > 0 ? string.Join("; ", problems.Take(2))
                    : sessions.Count == 0 ? "không có buổi học"
                    : sessions.Count > SectionRules.MaxSessions ? $"quá {SectionRules.MaxSessions} buổi"
                    : "các buổi trùng nhau";
                warnings.Add($"Bỏ qua lớp {code}: {why}.");
                continue;
            }

            if (section is null)
            {
                section = new CourseSection
                {
                    SemesterId = semester.SemesterId,
                    SectionCode = code,
                    Status = SectionRules.Statuses.Planned,
                    Source = SectionRules.Sources.Qldt,
                    Note = "Lấy từ QLĐT khi sinh viên đồng bộ.",
                    CreatedAt = now
                };
                _db.CourseSections.Add(section);
                created++;
            }
            else
            {
                updated++;
            }

            section.Course = course;
            section.LecturerName = lecturer;
            section.Capacity = capacity;
            section.UpdatedAt = now;
            section.Sessions.Clear();
            section.Sessions.AddRange(sessions);
        }

        return (created, updated, kept);
    }

    private static bool HasOverlap(List<SectionSession> sessions)
    {
        for (var i = 0; i < sessions.Count; i++)
            for (var j = 0; j < i; j++)
                if (SectionImportService.Overlaps(sessions[i], sessions[j])) return true;
        return false;
    }

    /// <summary>Lớp đã đăng ký của một môn: theo mã nội bộ QLĐT, nếu không có thì theo tên môn tách từ tên lớp.</summary>
    private static QldtStudyRegisterPage.ClassRow? RegisteredOf(
        QldtStudyRegisterPage.CourseOption option, IReadOnlyList<QldtStudyRegisterPage.ClassRow> registeredRows) =>
        registeredRows.FirstOrDefault(r => r.QldtCourseValue is not null
                                           && string.Equals(r.QldtCourseValue, option.QldtValue, StringComparison.OrdinalIgnoreCase))
        ?? registeredRows.FirstOrDefault(r => NameKey(CourseNameOfSection(r.SectionCode)) == NameKey(option.Name));

    public async Task<RegistrationCoursesResponse> GetRegistrationCoursesAsync(
        string studentId, int semesterId, CancellationToken cancellationToken = default)
    {
        var semester = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.SemesterId == semesterId, cancellationToken)
                       ?? throw new NotFoundException($"Không tìm thấy học kỳ có mã {semesterId}.");

        var rows = await _db.StudentRegistrationCourses.AsNoTracking()
            .Where(r => r.StudentId == studentId && r.SemesterId == semesterId)
            .Select(r => new { r.CourseName, r.Credits, r.CourseId, CourseCode = r.Course != null ? r.Course.Code : null, r.RegisteredSectionCode, r.SyncedAt })
            .ToListAsync(cancellationToken);

        var courseIds = rows.Where(r => r.CourseId != null).Select(r => r.CourseId!.Value).Distinct().ToList();
        var counts = await _db.CourseSections.AsNoTracking()
            .Where(s => s.SemesterId == semesterId && courseIds.Contains(s.CourseId))
            .GroupBy(s => s.CourseId)
            .Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count, cancellationToken);

        var items = rows
            .OrderBy(r => r.CourseName)
            .Select(r => new RegistrationCourseItem(
                r.CourseName, r.Credits, r.CourseId, r.CourseCode,
                r.CourseId is { } id ? counts.GetValueOrDefault(id) : 0,
                r.RegisteredSectionCode))
            .ToList();

        return new RegistrationCoursesResponse(
            semester.SemesterId, semester.Name, SemesterRules.DisplayNameOf(semester.Name),
            rows.Count > 0 ? rows.Max(r => r.SyncedAt) : null, items, null, null);
    }

    /// <summary>"Kiến trúc máy tính-1-26 (A21C901)" -> "Kiến trúc máy tính" (cùng quy tắc D3b).</summary>
    private static string CourseNameOfSection(string sectionCode)
    {
        var m = SectionNameRegex().Match(sectionCode);
        return m.Success ? m.Groups[1].Value : sectionCode;
    }

    /// <summary>Khoá so sánh tên môn: Unicode dựng sẵn, chữ thường, gộp khoảng trắng.</summary>
    private static string NameKey(string name) =>
        string.Join(' ', name.Normalize(NormalizationForm.FormC).ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [GeneratedRegex(@"^(.*?)-\d+-\d+\s*\(.*\)\s*$")]
    private static partial Regex SectionNameRegex();

    /// <summary>Bỏ khoảng trắng và ký tự ẩn hay dính khi dán mã SV, viết hoa.</summary>
    private static string NormalizeCode(string code) =>
        new string(code.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c)
                                   && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).ToArray())
            .ToUpperInvariant();

    private void EnsureWithinLimit(string studentId)
    {
        var key = $"qldt-attempts:{studentId}";
        var window = _cache.GetOrCreate(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(_options.WindowMinutes);
            return new AttemptWindow();
        })!;

        if (Interlocked.Increment(ref window.Count) > _options.MaxAttemptsPerWindow)
        {
            throw new TooManyRequestsException(
                $"Bạn đã kết nối QLĐT {_options.MaxAttemptsPerWindow} lần trong {_options.WindowMinutes} phút. Vui lòng thử lại sau.");
        }
    }

    private sealed class AttemptWindow
    {
        public int Count;
    }
}

/// <summary>Một phiên QLĐT đã đăng nhập. Dispose -> cookie QLĐT bị huỷ.</summary>
public sealed class QldtSession : IAsyncDisposable
{
    public QldtSession(KmaQldtClient client, KmaQldtClient.Profile profile)
    {
        Client = client;
        Profile = profile;
    }

    public KmaQldtClient Client { get; }

    public KmaQldtClient.Profile Profile { get; }

    public ValueTask DisposeAsync()
    {
        Client.Dispose();
        return ValueTask.CompletedTask;
    }
}
