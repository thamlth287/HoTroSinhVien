using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.Gpa;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Grades;

/// <summary>Chuyển từ GpaService của bản GPA-Nhaphockma, GIỮ NGUYÊN quy tắc tính.</summary>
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
        // 1.
        var conversions = await _db.GradeConversions.AsNoTracking()
            .OrderByDescending(g => g.MinScore)
            .ToListAsync(cancellationToken);

        // 2.
        var rows = _db.StudentCourses.AsNoTracking()
            .Where(sc => sc.StudentId == studentId);

        // Lọc năm học / kỳ theo tên học kỳ: "2025-2026" + kỳ 1 -> tên "2025_2026_1"
        if (!string.IsNullOrWhiteSpace(query.AcademicYear))
        {
            var prefix = query.AcademicYear.Replace('-', '_') + "_";
            rows = rows.Where(sc => sc.Semester.Name.StartsWith(prefix));
        }

        if (query.TermNo is { } term)
        {
            var suffix = "_" + term;
            rows = rows.Where(sc => sc.Semester.Name.EndsWith(suffix));
        }

        var items = await rows
            .OrderBy(sc => sc.Semester.StartDate)
            .Select(sc => new
            {
                sc.StudentCourseId,
                sc.CourseId,
                sc.SemesterId,
                SemesterName = sc.Semester.Name,
                CourseName = sc.CourseId != null ? sc.Course!.Name : sc.CustomName!,
                CourseCode = sc.CourseId != null ? sc.Course!.Code : sc.CustomCode,
                Credits = sc.CourseId != null ? (int?)sc.Course!.Credits : sc.CustomCredits,
                CountsTowardGpa = sc.CourseId != null ? sc.Course!.CountsTowardGpa : sc.CustomCountsTowardGpa!.Value,
                sc.ComponentScore1,
                sc.ComponentScore2,
                sc.ComponentScore,
                sc.FinalExamScore,
                sc.CourseScore,
                sc.SpecialGradeCode
            })
            .ToListAsync(cancellationToken);

        var result = new GpaDashboardResponse();
        result.Summary.AcademicYear = query.AcademicYear;
        result.Summary.TermNo = query.TermNo;

        var totalWeightedPoints = 0m;
        var totalGpaCredits = 0;

        foreach (var item in items.OrderBy(i => i.SemesterName).ThenBy(i => i.CourseName))
        {
            SemesterRules.TryParseName(item.SemesterName, out var academicYear, out var termNo);
            var credits = item.Credits ?? 0;

            var row = new GpaCourseResult
            {
                StudentCourseId = item.StudentCourseId,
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
                SpecialGradeCode = item.SpecialGradeCode,
                IncludeInGpa = item.CountsTowardGpa
            };

            // Tín chỉ đăng ký
            result.Summary.RegisteredCredits += credits;
            if (item.Credits is null)
            {
                result.Summary.MissingCreditCourses++;
            }

            // Mã N: nợ môn, tính 0 điểm vào GPA
            if (!string.IsNullOrWhiteSpace(row.SpecialGradeCode))
            {
                row.Status = "DEBT";
                row.LetterGrade = "F";
                row.Grade4 = 0m;
                result.Summary.DebtCredits += credits;
                if (row.IncludeInGpa && credits > 0)
                {
                    totalGpaCredits += credits;
                }
                result.Courses.Add(row);
                continue;
            }

            // Chưa đủ điểm
            if (item.CourseScore is not { } courseScore || item.FinalExamScore is not { } examScore)
            {
                row.Status = "PENDING";
                result.Courses.Add(row);
                continue;
            }

            row.CourseScore = courseScore;

            // Quy đổi điểm chữ / hệ 4
            var conversion = conversions.FirstOrDefault(g => courseScore >= g.MinScore && courseScore <= g.MaxScore);
            if (conversion is null)
            {
                row.Status = "UNMAPPED";
                result.Courses.Add(row);
                continue;
            }

            // Quy chế KMA: điểm thi dưới 2 -> F (0 điểm hệ 4) dù điểm học phần quy đổi được D trở lên.
            var examTooLow = examScore < GradeRules.MinFinalExamScore;
            var gradePoint = examTooLow ? 0m : conversion.GradePoint;
            row.LetterGrade = examTooLow ? "F" : conversion.LetterGrade;
            row.Grade4 = gradePoint;

            var failed = examTooLow || courseScore < 4m || !conversion.IsPassed;
            if (failed)
            {
                row.Status = "FAILED";
                result.Summary.DebtCredits += credits;
            }
            else
            {
                row.Status = "PASSED";
                result.Summary.EarnedCredits += credits;
            }

            // Môn trượt vẫn tính GPA theo hệ 4; môn không tính GPA và môn chưa có tín chỉ thì bỏ
            if (row.IncludeInGpa && credits > 0)
            {
                totalWeightedPoints += gradePoint * credits;
                totalGpaCredits += credits;
            }

            result.Courses.Add(row);
        }

        result.Summary.TotalCourses = result.Courses.Count;
        result.Summary.GpaCredits = totalGpaCredits;
        if (totalGpaCredits > 0)
        {
            result.Summary.Gpa4 = Math.Round(totalWeightedPoints / totalGpaCredits, 2, MidpointRounding.AwayFromZero);
        }

        return result;
    }
}
