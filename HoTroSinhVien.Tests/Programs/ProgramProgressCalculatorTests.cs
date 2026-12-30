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

    [Fact]
    public void MatchByCodeBeforeNameAndRejectAmbiguousNames()
    {
        var plan = new[] { P(1, "One", 3, 1), P(2, "Two", 3, 1), P(3, "Same", 2, 1), P(4, "Same", 2, 1) };
        var grade = G(1, null, "Two", 3, "PASSED");
        grade.CourseCode = " m1 ";
        var result = Compute(1, "Test", plan, [], [grade, G(2, null, "Same", 2, "PASSED")], null);
        Assert.Equal(["PASSED", "NOT_TAKEN", "NOT_TAKEN", "NOT_TAKEN"],
            result.Semesters.Single().Required.Select(c => c.Status));
        Assert.Single(result.OutsideProgram);
    }

    [Fact]
    public void DifferentCreditsRequireApprovalForThisProgram()
    {
        var plan = new[] { P(1, "Linux", 3, 1) };
        var grades = new[] { G(11, 20, "Linux", 4, "PASSED") };
        var result = Compute(2, "Test", plan, [], grades, null, [new(1, 20, 1, 3)]);
        Assert.Equal(0, result.Totals!.EarnedCredits);
        Assert.Equal("NEEDS_REVIEW", result.OutsideProgram.Single().MatchStatus);
        Assert.Equal("NEEDS_REVIEW", result.Semesters.Single().Required.Single().MatchStatus);
        var approved = Compute(2, "Test", plan, [], grades, null, [new(2, 20, 1, 3)]);
        Assert.Equal(3, approved.Totals!.EarnedCredits);
        Assert.Equal(4, approved.Semesters.Single().Required.Single().TranscriptCredits);
        Assert.Equal("VERIFIED_EQUIVALENT", approved.Semesters.Single().Required.Single().MatchStatus);
    }

    [Theory]
    [InlineData("  TRIẾT  học – A", "EXACT_NAME")]
    [InlineData("Triết học, A", "EXACT_NAME")]
    [InlineData("Triet hoc A", "NEEDS_REVIEW")]
    [InlineData("Linux", "UNMATCHED")]
    public void NamesAndSuggestions(string name, string expected)
    {
        var result = Compute(1, "Test", [P(1, "Triết học A", 3, 1)], [],
            [G(11, null, name.Normalize(System.Text.NormalizationForm.FormD), 3, "PASSED")], null);
        Assert.Equal(expected, result.OutsideProgram.SingleOrDefault()?.MatchStatus ??
            result.Semesters.Single().Required.Single().MatchStatus);
    }

    [Fact]
    public void OneGradeCanOnlyCompleteOneCourse()
    {
        var grade = G(7, 1, "Two", 3, "PASSED");
        grade.CourseCode = "M2";
        var result = Compute(1, "Test", [P(1,"One",3,1), P(2,"Two",3,1), P(1,"One",3,2)], [],
            [grade], null, [new(1,1,2,3)]);
        Assert.Equal(3, result.Totals!.EarnedCredits);
        Assert.Equal("EXACT_ID", result.Semesters.First().Required.First().MatchStatus);
    }
}
