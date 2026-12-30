using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.Gpa;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Grades;

/// <summary>Bảng điểm và GPA của sinh viên (GPA v2: học lại lấy lần mới nhất, ưu tiên điểm Khảo thí).</summary>
public class GpaService : IGpaService
{
    private readonly AppDbContext _db;

    public GpaService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<GpaSemesterItem>> GetSemestersAsync(CancellationToken cancellationToken = default)
    {
        var names = await _db.Semesters.AsNoTracking()
            .Select(s => new { s.SemesterId, s.Name })
            .ToListAsync(cancellationToken);

        // Tên đúng dạng 2025_2026_1 mới tách được năm học/kỳ
        return names
            .Select(s => SemesterRules.TryParseName(s.Name, out var year, out var term)
                ? new GpaSemesterItem(s.SemesterId, year, term)
                : null)
            .OfType<GpaSemesterItem>()
            .OrderByDescending(s => s.AcademicYear)
            .ThenBy(s => s.TermNo)
            .ToList();
    }

    public async Task<GpaDashboardResponse> GetDashboardAsync(string studentId, GpaDashboardQuery query, CancellationToken cancellationToken = default)
    {
        var conversions = await _db.GradeConversions.AsNoTracking()
            .OrderByDescending(g => g.MinScore)
            .ToListAsync(cancellationToken);

        // Lấy MỌI lần học rồi mới chọn lần mới nhất, sau đó mới lọc năm học/kỳ (giống bản GPA-Nhaphockma)
        var all = await _db.StudentCourses.AsNoTracking()
            .Where(sc => sc.StudentId == studentId)
            .Select(sc => new Row
            {
                Id = sc.StudentCourseId,
                CourseId = sc.CourseId,
                SemesterId = sc.SemesterId,
                SemesterName = sc.Semester.Name,
                SemesterStart = sc.Semester.StartDate,
                UpdatedAt = sc.UpdatedAt,
                CourseName = sc.CourseId != null ? sc.Course!.Name : sc.CustomName!,
                CourseCode = sc.CourseId != null ? sc.Course!.Code : sc.CustomCode,
                Credits = sc.CourseId != null ? (int?)sc.Course!.Credits : sc.CustomCredits,
                CountsTowardGpa = sc.CourseId != null ? sc.Course!.CountsTowardGpa : sc.CustomCountsTowardGpa!.Value,
                ComponentScore1 = sc.ComponentScore1,
                ComponentScore2 = sc.ComponentScore2,
                ComponentScore = sc.ComponentScore,
                FinalExamScore = sc.FinalExamScore,
                CourseScore = sc.CourseScore,
                SpecialGradeCode = query.OfficialOnly ? null : sc.SpecialGradeCode,
                OfficialCourseScore = sc.OfficialCourseScore,
                OfficialLetterGrade = sc.OfficialLetterGrade,
                OfficialResultCode = sc.OfficialResultCode,
                FromImport = sc.LastImportBatchId != null,
                IsRetakeResult = sc.IsRetakeResult
            })
            .ToListAsync(cancellationToken);

        // An unofficial retake must not hide an earlier official result in skill analysis.
        if (query.OfficialOnly)
            all.RemoveAll(row => !new GpaCalculator.GradeInput(null, null, null,
                row.OfficialCourseScore, row.OfficialLetterGrade, row.OfficialResultCode, row.FromImport).IsOfficial);

        var latest = CourseAttemptRules.SelectLatest(all);
        var repeatHistory = all.GroupBy(x=>CourseAttemptRules.NameKey(x.CourseName))
            .Where(group=>{
                var ordered=CourseAttemptRules.NewestFirst(group)
                    .Where(x=>x.Code!=GpaCalculator.WaitingCode).ToList();
                return ordered.Select((x,index)=>{
                    var grade=GpaCalculator.Evaluate(new GpaCalculator.GradeInput(x.CourseScore,
                        x.FinalExamScore,x.SpecialGradeCode,x.OfficialCourseScore,x.OfficialLetterGrade,
                        x.OfficialResultCode,x.FromImport),conversions);
                    return grade.IsDebt || x.IsRetakeResult || index>0 && grade.IsPassed;
                }).Any(flag=>flag);
            }).Select(g=>g.Key).ToHashSet();
        var waiting = all.GroupBy(r=>CourseAttemptRules.NameKey(r.CourseName))
            .Where(g=>CourseAttemptRules.NewestFirst(g).First().Code==GpaCalculator.WaitingCode)
            .Select(g=>g.Key).ToHashSet();

        var result = new GpaDashboardResponse();
        result.Summary.AcademicYear = query.AcademicYear;
        result.Summary.TermNo = query.TermNo;

        var gpaCourses = new List<(decimal Grade4, int Credits)>();

        foreach (var (item, attempts) in latest.OrderBy(x => x.Attempt.SemesterStart)
                     .ThenBy(x => x.Attempt.SemesterName).ThenBy(x => x.Attempt.CourseName))
        {
            SemesterRules.TryParseName(item.SemesterName, out var academicYear, out var termNo);

            // Lọc năm học "2025-2026" / kỳ 1..3
            if (!string.IsNullOrWhiteSpace(query.AcademicYear) && academicYear != query.AcademicYear)
            {
                continue;
            }

            if (query.TermNo is { } term && termNo != term)
            {
                continue;
            }

            var credits = item.Credits ?? 0;
            var input = new GpaCalculator.GradeInput(item.CourseScore, item.FinalExamScore, item.SpecialGradeCode,
                item.OfficialCourseScore, item.OfficialLetterGrade, item.OfficialResultCode, item.FromImport);
            var outcome = GpaCalculator.Evaluate(input, conversions);

            var row = new GpaCourseResult
            {
                StudentCourseId = item.Id,
                CourseId = item.CourseId,
                SemesterId = item.SemesterId,
                CourseName = item.CourseName,
                CourseCode = item.CourseCode,
                Credits = item.Credits,
                AcademicYear = academicYear,
                TermNo = termNo,
                TP1 = item.ComponentScore1,
                TP2 = item.ComponentScore2,
                ComponentScore = item.ComponentScore,
                FinalExam = item.FinalExamScore,
                SpecialGradeCode = input.Code.Length == 0 ? null : input.Code,
                IncludeInGpa = item.CountsTowardGpa,
                Status = outcome.Status,
                LetterGrade = outcome.LetterGrade,
                Grade4 = outcome.Grade4,
                CourseScore = outcome.CourseScore,
                IsOfficial = input.IsOfficial,
                IsRetakeResult = item.IsRetakeResult,
                WaitingForExam = waiting.Contains(CourseAttemptRules.NameKey(item.CourseName)),
                HasRepeatHistory = repeatHistory.Contains(CourseAttemptRules.NameKey(item.CourseName)),
                Attempts = attempts
            };

            // Tín chỉ đăng ký
            result.Summary.RegisteredCredits += credits;
            if (item.Credits is null)
            {
                result.Summary.MissingCreditCourses++;
            }

            if (outcome.IsPassed)
            {
                result.Summary.EarnedCredits += credits;
            }
            else if (outcome.IsDebt)
            {
                result.Summary.DebtCredits += credits;
            }

            // Môn trượt vẫn tính GPA theo hệ 4; môn không tính GPA và môn chưa có tín chỉ thì bỏ
            if (outcome.CountsInGpa && row.IncludeInGpa && credits > 0)
            {
                gpaCourses.Add((outcome.Grade4!.Value, credits));
            }

            result.Courses.Add(row);
        }

        result.Summary.TotalCourses = result.Courses.Count;
        result.Summary.GpaCredits = gpaCourses.Sum(c => c.Credits);
        if (GpaCalculator.Average(gpaCourses) is { } gpa)
        {
            result.Summary.Gpa4 = gpa;
        }

        return result;
    }

    /// <summary>Một lần học đọc từ CSDL.</summary>
    private sealed class Row : CourseAttemptRules.IAttempt
    {
        public long Id { get; init; }
        public int? CourseId { get; init; }
        public int SemesterId { get; init; }
        public string SemesterName { get; init; } = string.Empty;
        public DateOnly SemesterStart { get; init; }
        public DateTime UpdatedAt { get; init; }
        public string CourseName { get; init; } = string.Empty;
        public string? CourseCode { get; init; }
        public int? Credits { get; init; }
        public bool CountsTowardGpa { get; init; }
        public decimal? ComponentScore1 { get; init; }
        public decimal? ComponentScore2 { get; init; }
        public decimal? ComponentScore { get; init; }
        public decimal? FinalExamScore { get; init; }
        public decimal? CourseScore { get; init; }
        public string? SpecialGradeCode { get; init; }
        public decimal? OfficialCourseScore { get; init; }
        public string? OfficialLetterGrade { get; init; }
        public string? OfficialResultCode { get; init; }
        public bool FromImport { get; init; }
        public bool IsRetakeResult { get; init; }

        public string Code => GpaCalculator.NormalizeCode(OfficialResultCode ?? SpecialGradeCode);
    }
}
