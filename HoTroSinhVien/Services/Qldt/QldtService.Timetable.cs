//check
using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Qldt;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Qldt;

public partial class QldtService
{
    // Thời khoá biểu kỳ hiện tại

    /// <summary>Lấy thời khoá biểu HỌC KỲ HIỆN TẠI</summary>
    public async Task<TimetableSyncResponse> SyncTimetableAsync(
        string studentId, QldtLoginRequest request, CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();
        var today = DateOnly.FromDateTime(now);
        var activeSemesters = await _db.Semesters
            .Where(s => s.StartDate <= today && s.EndDate >= today)
            .Take(2).ToListAsync(cancellationToken);
        if (activeSemesters.Count == 0)
            throw new BusinessRuleException("Hôm nay không thuộc học kỳ nào nên chưa có lịch để lấy.");
        if (activeSemesters.Count > 1)
            throw new BusinessRuleException("Có nhiều học kỳ trùng khoảng ngày hiện tại. Vui lòng kiểm tra ngày bắt đầu/kết thúc học kỳ.");
        var semester = activeSemesters[0];
        _logger.LogInformation("TKB: ngày hiện tại {Today}, học kỳ cần lấy {Semester}, từ {Start} đến {End}",
            today, semester.Name, semester.StartDate, semester.EndDate);

        // 1.
        QldtTimetablePage.Result page;
        List<QldtStudyRegisterPage.ClassRow> rows;
        await using (var session = await OpenSessionAsync(studentId, request.StudentCode, request.Password, cancellationToken))
        {
            try
            {
                var (url, html) = await session.Client.GetStudentTimeTablePageAsync(cancellationToken);
                page = QldtTimetablePage.Parse(html);
                if (!page.HasSemesterSelect)
                {
                    _logger.LogWarning("Trang Thời khoá biểu QLĐT không có ô chọn học kỳ (SV {StudentId})", studentId);
                    throw new ExternalServiceException("Giao diện trang Thời khoá biểu trên QLĐT đã thay đổi, hệ thống chưa đọc được. Vui lòng báo quản trị viên.");
                }

                var option = page.Semesters.FirstOrDefault(o => o.SemesterName == semester.Name)
                             ?? throw new BusinessRuleException(
                                 $"QLĐT chưa có thời khoá biểu {SemesterRules.DisplayNameOf(semester.Name).ToLowerInvariant()} của bạn.");

                _logger.LogInformation("TKB QLĐT: kỳ mặc định {Shown}, kỳ cần lấy {Expected}", page.ShownSemester, semester.Name);
                if (!page.IsShowing(semester.Name))
                {
                    // QLĐT đang chọn sẵn học kỳ khác (VD đã sang đợt đăng ký kỳ sau) -> chọn lại học kỳ hiện tại
                    var doc = KmaQldtClient.Load(html);
                    var form = QldtTimetablePage.BuildSemesterForm(doc, page, option);
                    var action = KmaQldtClient.FormAction(doc, url);
                    _logger.LogInformation("TKB QLĐT: POST chọn học kỳ {Semester} tại {Path}", option.Text, action.AbsolutePath);
                    var post = await session.Client.PostFormAsync(action, url, form, cancellationToken);
                    session.Client.EnsureStudentTimeTablePage(post.FinalUrl, post.Html);
                    html = post.Html;
                    page = QldtTimetablePage.Parse(html);
                    _logger.LogInformation("TKB sau postback: select={Selected}, hidden={Hidden}, tiêu đề={Caption}, redirected={Redirected}",
                        page.SelectedSemester, page.HiddenSemester, page.CaptionSemester, post.RedirectedToGet);
                    if (!page.IsShowing(semester.Name))
                    {
                        _logger.LogWarning("Không chọn được học kỳ {Semester} trên trang TKB QLĐT (SV {StudentId})", semester.Name, studentId);
                        throw new ExternalServiceException("Không mở được thời khoá biểu học kỳ hiện tại trên QLĐT. Thử lại sau.");
                    }
                }

                // Chỉ đọc bảng từ trang StudentTimeTable.aspx đã xác minh ở trên.
                if (KmaQldtClient.Load(html).DocumentNode.SelectSingleNode("//table[@id='gridRegistered']") is null)
                {
                    _logger.LogWarning("Trang TKB QLĐT không có bảng gridRegistered (SV {StudentId})", studentId);
                    throw new ExternalServiceException("Không tìm thấy bảng thời khóa biểu trên QLĐT. Lịch cũ được giữ nguyên.");
                }
                rows = QldtStudyRegisterPage.ParseClassGrid(html, "gridRegistered");
                _logger.LogInformation("TKB QLĐT: học kỳ {Semester}, đọc được {Count} lớp", semester.Name, rows.Count);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning("Không mở được trang Thời khoá biểu QLĐT (SV {StudentId}): {Error}", studentId, ex.Message);
                throw new ExternalServiceException("Không mở được trang Thời khoá biểu trên QLĐT. Thử lại sau.");
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new ExternalServiceException("QLĐT phản hồi quá chậm. Thử lại sau ít phút.");
            }
        }   // đọc xong là huỷ phiên QLĐT ngay, trước khi ghi CSDL

        if (rows.Count == 0)
        {
            throw new BusinessRuleException(
                $"QLĐT chưa có lớp nào hoặc hệ thống chưa đọc được bảng thời khoá biểu {SemesterRules.DisplayNameOf(semester.Name).ToLowerInvariant()} của bạn. Lịch cũ được giữ nguyên.");
        }

        // 2.
        var warnings = new List<string>();
        var coursesCreated = new List<string>();
        var codes = rows.Select(r => r.CourseCode).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var byCode = await _db.Courses.Where(c => c.Code != null && codes.Contains(c.Code))
            .ToDictionaryAsync(c => c.Code!, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var uncoded = await HoTroSinhVien.Services.Academic.UncodedCourseMatcher.LoadAsync(_db, cancellationToken);

        var all = new Dictionary<string, (QldtStudyRegisterPage.ClassRow Row, Course Course)>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var sectionCode = SectionRules.Normalize(row.SectionCode);
            if (sectionCode.Length > SectionRules.CodeMaxLength)
            {
                warnings.Add($"Bỏ qua lớp {sectionCode[..40]}…: tên lớp quá dài.");
                continue;
            }

            if (!byCode.TryGetValue(row.CourseCode, out var course))
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(row.CourseCode, CourseRules.CodePattern))
                {
                    warnings.Add($"Bỏ qua lớp {sectionCode}: mã học phần \"{row.CourseCode}\" không hợp lệ.");
                    continue;
                }
                var name = CourseRules.NormalizeName(CourseNameOfSection(sectionCode));
                var code = CourseRules.NormalizeCode(row.CourseCode);
                // Môn cùng tên đang chưa có mã -> điền mã thay vì thêm môn mới
                course = uncoded.Claim(code, name, now);
                if (course is null)
                {
                    course = new Course
                    {
                        Code = code,
                        Name = name.Length > CourseRules.NameMaxLength ? name[..CourseRules.NameMaxLength] : name,
                        Credits = row.Credits,
                        CountsTowardGpa = !GradeRules.LooksNonGpa(name),
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    _db.Courses.Add(course);
                    coursesCreated.Add($"{code} - {course.Name}");
                }
                else
                {
                    course.Credits ??= row.Credits;
                    _logger.LogInformation("Điền mã {Code} cho môn {CourseId} chưa có mã (TKB QLĐT)", code, course.CourseId);
                }
                byCode[code] = course;
            }
            all.TryAdd(sectionCode, (row, course));
        }

        if (all.Count == 0)
        {
            throw new ExternalServiceException("Không đọc được lớp hợp lệ từ thời khóa biểu QLĐT. Lịch cũ được giữ nguyên.");
        }

        // 3.
        (int Created, int Updated, int Kept) sections;
        StudentTimetable timetable;
        int sectionCount;
        await using (var transaction = await _db.Database.BeginTransactionAsync(cancellationToken))
        {
            try
            {
                sections = await ApplyClassRowsAsync(semester, all, warnings, now, cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);
                (timetable, sectionCount) = await UpsertTimetableAsync(studentId, semester, all.Keys.ToList(), warnings, now, cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
            {
                throw new ConflictException("Đang có người khác đồng bộ cùng lớp từ QLĐT. Vui lòng thử lại sau vài giây.");
            }
            await transaction.CommitAsync(cancellationToken);
        }

        _logger.LogInformation(
            "SV {StudentId} lấy TKB QLĐT học kỳ {Semester}: {Read} lớp, thêm {Created}, cập nhật {Updated}, TKB {Count} lớp",
            studentId, semester.Name, all.Count, sections.Created, sections.Updated, sectionCount);

        var display = SemesterRules.DisplayNameOf(semester.Name).ToLowerInvariant();
        var message = $"Đã lấy thời khoá biểu {display} từ QLĐT: {sectionCount} lớp."
                      + (sections.Created > 0 ? $" Thêm {sections.Created} lớp mới vào hệ thống." : "")
                      + (sectionCount < all.Count ? $" {all.Count - sectionCount} lớp không đọc được lịch." : "");

        return new TimetableSyncResponse(
            semester.SemesterId, semester.Name, SemesterRules.DisplayNameOf(semester.Name),
            all.Count, sections.Created, sections.Updated, sections.Kept,
            timetable.TimetableId, sectionCount, coursesCreated, warnings.Distinct().Take(30).ToList(), message);
    }

    /// <summary>Tạo/cập nhật thời khoá biểu của SV trong học kỳ: thay danh sách lớp bằng đúng các lớp QLĐT trả về.</summary>
    private async Task<(StudentTimetable Timetable, int Count)> UpsertTimetableAsync(
        string studentId, Semester semester, List<string> sectionCodes, List<string> warnings, DateTime now, CancellationToken cancellationToken)
    {
        var found = await _db.CourseSections
            .Where(s => s.SemesterId == semester.SemesterId && sectionCodes.Contains(s.SectionCode))
            .Select(s => new { s.SectionId, s.SectionCode })
            .ToListAsync(cancellationToken);
        foreach (var missing in sectionCodes.Where(c => !found.Any(s => string.Equals(s.SectionCode, c, StringComparison.OrdinalIgnoreCase))))
        {
            warnings.Add($"Lớp {missing} không đọc được lịch nên chưa có trong thời khoá biểu.");
        }

        if (found.Count == 0)
        {
            // Transaction bên ngoài sẽ rollback; không xóa lịch cũ khi không đọc được lớp nào.
            throw new ExternalServiceException("Không đồng bộ được lớp nào từ thời khóa biểu QLĐT. Lịch cũ được giữ nguyên.");
        }

        var timetable = await _db.StudentTimetables.Include(t => t.Sections)
            .FirstOrDefaultAsync(t => t.StudentId == studentId && t.SemesterId == semester.SemesterId, cancellationToken);
        if (timetable is null)
        {
            timetable = new StudentTimetable { StudentId = studentId, SemesterId = semester.SemesterId, CreatedAt = now };
            _db.StudentTimetables.Add(timetable);
        }

        // So sánh rồi thêm/bớt (không xoá hết rồi thêm lại cùng khoá)
        var wanted = found.Select(s => s.SectionId).ToHashSet();
        timetable.Sections.RemoveAll(x => !wanted.Contains(x.SectionId));
        foreach (var id in wanted.Where(id => timetable.Sections.All(x => x.SectionId != id)))
        {
            timetable.Sections.Add(new StudentTimetableSection { SectionId = id });
        }
        timetable.SyncedAt = now;
        await _db.SaveChangesAsync(cancellationToken);
        return (timetable, wanted.Count);
    }
}
