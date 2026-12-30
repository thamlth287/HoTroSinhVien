using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Services.Grades;

namespace HoTroSinhVien.Services.GradeOptimization;

public record RetakePolicy(decimal BaseRetakeCost=1m, decimal? MaximumGrade=null,
    decimal HighAverage=3.7m, decimal HighTopShare=.70m, decimal PressureDrop=.10m,
    int TimeLimitMs=1250, int[]? ExcludedCourseIds=null);
public record RetakeOption(Subject Subject,decimal Old,decimal Cap,long StudentCourseId);
public record RetakeSearch(RetakeOption[] Candidates,string Strategy,int MaxCourses,int MaxCredits,
    bool HasCosts,int[]? Preview=null,decimal? PressureLimit=null);

public static class ImprovementCandidateBuilder
{
    public static decimal Gain(int credits,decimal oldGrade,decimal next)=>credits*(next-oldGrade);

    public static RetakeCourse Classify(GpaCourseResult row,Problem p,RetakePolicy policy)
    {
        var source=p.GoalRows.Where(x=>x.SourceStudentCourseId==row.StudentCourseId).ToArray();
        var id=row.CourseId;
        bool taken=p.Courses.Any(c=>id!=null && c.CourseId==id ||
            c.SimulationCourseId!=null && source.Any(s=>s.SimulationCourseId==c.SimulationCourseId) ||
            CourseAttemptRules.NameKey(c.Name)==CourseAttemptRules.NameKey(row.CourseName) ||
            !string.IsNullOrWhiteSpace(row.CourseCode) && CourseRules.NormalizeCode(c.Code??"")==CourseRules.NormalizeCode(row.CourseCode));
        decimal? cap=p.Levels.Where(l=>l.Grade.GradePoint<= (policy.MaximumGrade??4))
            .Max(l=>(decimal?)l.Grade.GradePoint);
        var (state,reason)=Rule();
        return new(id,row.StudentCourseId,row.CourseCode,row.CourseName,$"{row.AcademicYear} HK {row.TermNo}",
            row.Credits??0,row.Grade4,row.LetterGrade,row.Credits*row.Grade4,state,reason,row.IncludeInGpa,taken,
            cap,null,null,null,"NO_DATA",null,[],row.Attempts>1 || row.IsRetakeResult
                ? ["Đã có nhiều lần học hoặc thi lại. Cần xác minh quyền học tiếp."] : []);

        (string,string) Rule()
        {
            if (!row.IsOfficial || !row.IncludeInGpa || row.Credits is not >0 || GradeRules.LooksNonGpa(row.CourseName))
                return ("INELIGIBLE","Thiếu kết quả chính thức hoặc môn không tính GPA.");
            if (taken) return ("ALREADY_IN_PLAN","Đã nằm trong phạm vi kế hoạch.");
            if (row.WaitingForExam || row.Grade4 is not (>=0 and <=4) || row.Status is "PENDING" or "UNMAPPED")
                return ("INELIGIBLE","Chờ thi bù hoặc chưa có điểm hợp lệ.");
            if (row.Status is "FAILED" or "DEBT")
                return ("REQUIRED_RETAKE","Môn trượt hoặc nợ. Xử lý riêng theo quy định học lại.");
            if (!string.Equals(row.LetterGrade?.Trim(),"D",StringComparison.OrdinalIgnoreCase))
                return ("INELIGIBLE","Chỉ môn có điểm D được xét cải thiện.");
            if (row.Status!="PASSED" || cap==null || row.Grade4>=cap ||
                id.HasValue && policy.ExcludedCourseIds?.Contains(id.Value)==true)
                return ("INELIGIBLE","Không còn mức điểm cao hơn được phép trong mô phỏng.");
            if (source.Length!=1 || !source[0].IncludeInGpa || source[0].Status!="PASSED" ||
                source[0].Credits!=row.Credits || source[0].Grade4!=row.Grade4 ||
                CourseAttemptRules.NameKey(source[0].Name)!=CourseAttemptRules.NameKey(row.CourseName))
                return ("INELIGIBLE","Chưa đối chiếu được đúng điểm và tín chỉ cũ trong bảng giả lập.");
            return ("NEEDS_VERIFICATION","Chỉ mô phỏng thay điểm. Cần xác minh điều kiện đăng ký.");
        }
    }

    public static RetakeOption Option(RetakeCourse c,CourseAffinity? score)=>new(
        new(c.CourseId,null,c.CourseCode,c.CourseName,c.Credits,null,"IMPROVEMENT",0,null,score),
        c.CurrentGradePoint!.Value,c.MaximumAllowedGrade!.Value,c.StudentCourseId);

    public static RetakeCourse Describe(RetakeCourse c,RetakeOption option,Problem p,CostRow? costs)
    {
        var a=option.Subject.Affinity;
        var choices=p.Levels.Select((l,g)=>(l.Grade,g))
            .Where(x=>x.Grade.GradePoint>option.Old && x.Grade.GradePoint<=option.Cap)
            .Select(x=>{
                decimal gain=Gain(c.Credits,option.Old,x.Grade.GradePoint);
                return new GainOption(x.Grade.LetterGrade,x.Grade.GradePoint,x.Grade.MinScore,gain,gain/p.Total,
                    costs?.Values[x.g]);
            }).ToArray();
        return c with {Options=choices,EffortCost=a?.EffortCost,ExpectedGrade=a?.ExpectedGrade,SkillFitScore=a?.SkillFitScore,
            AffinityScore=a?.AffinityScore,ConfidenceLevel=a?.ConfidenceLevel??"NO_MAPPING",CostSource=costs?.Source,
            Warnings=[..c.Warnings,..a?.Warnings??[]]};
    }
}
