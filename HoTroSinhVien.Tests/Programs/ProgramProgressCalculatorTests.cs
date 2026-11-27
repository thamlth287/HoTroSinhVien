using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Services.Programs;
using static HoTroSinhVien.Services.Programs.ProgramProgressCalculator;

namespace HoTroSinhVien.Tests.Programs;

/// <summary>Tiến độ chương trình: ghép môn theo mã hoặc tên, nhóm tự chọn, hướng tốt nghiệp.</summary>
public class ProgramProgressCalculatorTests
{
    private static PlanCourse P(int id, string name, byte credits, byte sem, int? group = null, string? track = null, short order = 0) =>
        new(id, $"M{id}", name, credits, sem, group is null ? "REQUIRED" : "ELECTIVE", group, track, order);

    private static GpaCourseResult G(long scId, int? courseId, string name, int credits, string status, string? letter = null) => new()
    {
        StudentCourseId = scId, CourseId = courseId, CourseName = name, Credits = credits, Status = status,
        LetterGrade = letter, AcademicYear = "2025-2026", TermNo = 1
    };

    [Fact]
    public void TrangThai_VaTongTinChi()
    {
        var plan = new[]
        {
            P(1, "Giải tích 1", 3, 1), P(2, "Đại số tuyến tính", 3, 1), P(3, "Lập trình C", 3, 1), P(4, "Cấu trúc dữ liệu", 3, 2),
            P(5, "Triết học", 2, 2, group: 100), P(6, "Kinh tế chính trị", 2, 2, group: 100)
        };
        var groups = new[] { new PlanGroup(100, 2, "Lựa chọn (chọn 1)", null, 2) };
        var grades = new[]
        {
            G(1, 1, "Giải tích 1", 3, "PASSED", "B"),
            G(2, 2, "Đại số tuyến tính", 3, "FAILED", "F"),
            G(3, null, "Lập trình  C", 3, "PENDING"),          // nhập tay, không có mã: ghép theo tên
            G(4, 6, "Kinh tế chính trị", 2, "PASSED", "A"),
            G(5, 99, "Tiếng Nhật", 2, "PASSED", "A")            // ngoài chương trình
        };

        var r = Compute(1, "CNTT", plan, groups, grades, null);

        var sem1 = r.Semesters[0].Required;
        Assert.Equal(["PASSED", "FAILED", "IN_PROGRESS"], sem1.Select(c => c.Status));
        Assert.Equal("NOT_TAKEN", r.Semesters[1].Required[0].Status);
        var group = r.Semesters[1].Groups.Single();
        Assert.True(group.Done);
        Assert.Equal(2, group.CreditsEarned);

        Assert.Equal(14, r.Totals!.RequiredCredits);   // 12 bắt buộc + 2 nhóm
        Assert.Equal(5, r.Totals.EarnedCredits);       // 3 + 2
        Assert.Equal(3, r.Totals.InProgressCredits);
        Assert.Equal(1, r.Totals.FailedCourses);
        Assert.Equal(1, r.Totals.NotTakenCourses);
        Assert.Equal("Tiếng Nhật", Assert.Single(r.OutsideProgram).Name);
    }

    [Fact]
    public void HocLaiDat_LayLanDat()
    {
        var plan = new[] { P(1, "Giải tích 1", 3, 1) };
        var grades = new[] { G(1, null, "Giải tích 1", 3, "FAILED"), G(2, 1, "Giải tích 1", 3, "PASSED", "C") };

        var r = Compute(1, "x", plan, [], grades, null);

        Assert.Equal("PASSED", r.Semesters[0].Required[0].Status);
        Assert.Equal(3, r.Totals!.EarnedCredits);
    }

    [Fact]
    public void HuongTotNghiep_MacDinhTheoBangDiem()
    {
        var plan = new[]
        {
            P(1, "Đồ án tốt nghiệp", 10, 8, track: "DO_AN"),
            P(2, "Thi tốt nghiệp chuyên ngành", 5, 8, track: "THI_TN"),
            P(3, "Thực tập", 3, 8)
        };

        var noGrades = Compute(1, "x", plan, [], [], null);
        Assert.True(noGrades.HasTracks);
        Assert.Equal("DO_AN", noGrades.Track);
        Assert.Equal(13, noGrades.Totals!.RequiredCredits);

        var exam = Compute(1, "x", plan, [], [G(1, 2, "Thi tốt nghiệp chuyên ngành", 5, "PENDING")], null);
        Assert.Equal("THI_TN", exam.Track);
        Assert.Equal(8, exam.Totals!.RequiredCredits);
        Assert.Equal(["Thi tốt nghiệp chuyên ngành", "Thực tập"], exam.Semesters[0].Required.Select(c => c.Name).Order());
    }
}
