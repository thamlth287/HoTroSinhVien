using System.Globalization;
using System.Text;
using System.Text.Json;
using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.AcademicIntelligence;
using HoTroSinhVien.Services.GradeOptimization;
using HoTroSinhVien.Services.Grades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HoTroSinhVien.Services.Chatbot;

public sealed class AcademicChatService(AppDbContext db, IGpaService grades, ISkillAnalysisService skills,
    OptimizationPlanService plans, StrategyReportService reports, ISimulationService simulation,
    GradeWhatIfService whatIf, GradeImprovementService improvements, IMemoryCache cache)
{
    public readonly record struct Conversation(string Student, long Session, Guid Id);
    private record Reference(long PlanId, byte[] Version, int Position);
    public void Forget(Conversation chat) => cache.Remove(chat);

    private const string Example = "Hãy nhập tên hoặc mã môn trong kế hoạch, ví dụ “Nếu môn Mạng máy tính được C thì GPA của mình thế nào?”";

    public async Task<string> Answer(Conversation chat, JsonElement query, CancellationToken ct)
    {
        var student = chat.Student;
        string? Field(string key) => query.ValueKind == JsonValueKind.Object && query.TryGetProperty(key,out var v)
            && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        var topic = Field("topic");
        var previous = topic is "follow_up" or "course_info" ? cache.Get<Reference>(chat) : null;
        if (previous == null) Forget(chat);
        if (topic == "forget") return "Đã quên môn vừa hỏi. Kế hoạch và lịch sử tin nhắn vẫn được giữ nguyên.";
        if (topic is "follow_up" or "course_info" && previous == null)
            return "Mình chưa xác định được môn bạn đang nói tới. "+Example;
        if (topic == "gpa")
        {
            var summary = (await grades.GetDashboardAsync(student,new(){OfficialOnly=true},ct)).Summary;
            return summary.Gpa4 is decimal gpa ? $"GPA tích lũy theo bảng điểm chính thức là {gpa:0.00}/4 trên {summary.GpaCredits} tín chỉ."
                : "Bạn chưa có điểm chính thức đủ điều kiện tính GPA.";
        }
        if (topic == "skills")
        {
            var profile = await skills.ProfileAsync(student,ct);
            var overview = profile.Coverage is { HasProgram: true } p
                ? (p.Ready ? "Đánh giá tổng quan" : "Nhận xét sơ bộ") +
                    $" · {p.GradedCourses}/{p.TotalCourses} môn{(p.EstimatedCourseCount ? " (ước tính)" : "")} · {p.GradedCredits}/{p.TotalCredits} tín chỉ. " +
                    p.Overview + (p.Ready ? "" : " Mốc đánh giá là 30% số môn hoặc 30% tín chỉ.")
                : "Hãy chọn chương trình đào tạo trong mục Tiến độ để tính tỷ lệ toàn ngành.";
            if (profile.Curriculum is { Groups.Count: > 0 } guide)
            {
                var next=guide.Remaining.Take(3).Select(c=>$"{c.Name} · {c.Group} · {c.Action}. {c.Reason} {c.Method}");
                return string.Join("\n", new[]{overview,guide.Summary}.Concat(next));
            }
            if (profile.IsColdStart) return overview;
            var lines = profile.TopStrengths.Take(3).Select(s=>$"Thế mạnh · {s.SkillName} {s.Score100:0.#}/100 từ {s.CourseCount} môn.")
                .Concat(profile.ImprovementAreas.Take(2).Select(s=>$"Cần cải thiện · {s.SkillName} {s.Score100:0.#}/100 từ {s.CourseCount} môn."));
            var answer = string.Join("\n",lines);
            return overview + (answer.Length > 0 ? "\n" + answer : " Chưa đủ căn cứ để xếp hạng từng kỹ năng.");
        }
        if (topic is not ("plan" or "elective" or "what_if" or "follow_up" or "course_info")) return Example;

        var id = await db.OptimizationPlans.Where(p=>p.StudentId==student && p.IsActive && !p.IsArchived)
            .Select(p=>(long?)p.Id).SingleOrDefaultAsync(ct);
        if (id == null)
        {
            Forget(chat);
            return "Bạn chưa có kế hoạch đang thực hiện. Mở GPA mục tiêu → Kế hoạch đã lưu và chọn “Đặt làm kế hoạch đang thực hiện”.";
        }
        try
        {
            var plan = await plans.ForReport(student,new(PlanId:id),ct);
            if (previous != null && (previous.PlanId!=plan.Id || !previous.Version.SequenceEqual(plan.RowVersion)))
            {
                Forget(chat);
                return "Kế hoạch đang thực hiện đã thay đổi. "+Example;
            }
            var note = plan.WeightSource=="INCLUDE_PROPOSED" ? "\nKế hoạch dùng trọng số đề xuất, chỉ để tham khảo." : "";
            if (topic=="elective") return (await reports.Prepare(student,plan,ct)).Elective + note;
            if (topic is "what_if" or "follow_up" or "course_info")
            {
                var key = Key(Field("course"));
                var matches = plan.Details.Where(c=>!c.IsImprovement && (previous!=null
                    ? c.Position==previous.Position
                    : key.Length>0 && (Key(c.CourseNameSnapshot)==key || Key(c.CourseCodeSnapshot)==key))).ToArray();
                if (matches.Length!=1) return "Không xác định được duy nhất một môn còn lại trong kế hoạch. "+Example;
                var selected = matches[0];
                cache.Set(chat,new Reference(plan.Id,plan.RowVersion,selected.Position),TimeSpan.FromMinutes(15));
                if (topic=="course_info")
                    return $"{selected.CourseNameSnapshot} có {selected.Credits} tín chỉ. Kế hoạch đang thực hiện đặt mục tiêu {selected.SuggestedGradeLetter} ({selected.SuggestedGrade4:0.##}/4), {(selected.IsLocked?"đã khóa":"chưa khóa")}."+note;
                return await Simulate(student,plan,selected,Field("grade"),Field("target"),ct) + note;
            }
            var lines = new List<string> { $"Kế hoạch {plan.Name} · GPA dự kiến {plan.PredictedGpa:0.######}, mục tiêu {plan.TargetGpa:0.######} trên {plan.TotalGpaCredits} tín chỉ." };
            foreach (var role in new[]{"Gánh điểm","Phòng thủ"})
            {
                var rows = plan.Details.Where(c=>c.StrategyTag==role)
                    .Select(c=>$"{c.CourseNameSnapshot} ({c.Credits} TC, {c.SuggestedGradeLetter})");
                lines.Add($"{role} · "+string.Join(", ",rows.DefaultIfEmpty("chưa có môn được phân loại")));
            }
            return string.Join("\n",lines)+note;
        }
        catch (ConflictException) { Forget(chat); return "Dữ liệu học tập đã thay đổi. Hãy tính lại và kích hoạt bản mới trong Kế hoạch đã lưu."; }
        catch (BusinessRuleException e) { return e.Message; }
    }

    private static string Key(string? name) => string.Concat(CourseRules.NameKey(name).Replace('đ','d')
        .Normalize(NormalizationForm.FormD).Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark));

    private async Task<string> Simulate(string student, OptimizationPlan plan, OptimizationPlanDetail selected, string? grade,
        string? target, CancellationToken ct)
    {
        if (grade is not { Length: 1 or 2 }) return Example;
        if (target!=null && (!decimal.TryParse(target,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var value)
            || value!=plan.TargetGpa)) return $"Kế hoạch đang thực hiện có mục tiêu {plan.TargetGpa:0.######}. Hãy tạo kế hoạch mới nếu muốn đổi mục tiêu.";
        var rows = plan.Details.Where(c=>!c.IsImprovement).ToArray();
        if (rows.Any(c=>c.SimulationCourseId<0)) return "Kế hoạch có môn tạm. Hãy lưu môn vào bảng giả lập rồi tính lại.";
        var dashboard = await simulation.GetDashboardAsync(student,new(),ct);
        if (!dashboard.Goal.GradeScales.Any(g=>g.IsPassed && g.LetterGrade==grade && g.GradePoint>=selected.MinimumGrade))
            return "Điểm này không thuộc thang điểm đạt hoặc thấp hơn điểm sàn của môn.";
        var locks = rows.Where(c=>c==selected || c.IsLocked).Select(c=>
            new WhatIfLock(c.CourseId,c.SimulationCourseId,c==selected ? grade : c.SuggestedGradeLetter)).ToArray();
        var retakes = plan.Details.Where(c=>c.IsImprovement).ToArray();
        var margin = plan.EffectiveTargetGpa-plan.TargetGpa;
        decimal? prediction;
        string status;
        if (retakes.Length>0)
        {
            var result = await improvements.CalculateAsync(student,new(plan.TargetGpa,plan.TotalGpaCredits,
                rows.Select(c=>new ScenarioSelection(c.CourseId,c.SimulationCourseId,c.ReplacedGrade!=null,c.MinimumGrade)).ToArray(),
                dashboard.RowVersion,plan.WeightSource,plan.Track,plan.MinimumGrade,ScenarioType:plan.ScenarioType,
                SafetyMargin:margin,LockedGrades:locks,Selected:retakes.Select(c=>
                    new RetakeSelection(c.StudentCourseId!.Value,c.SuggestedGradeLetter)).ToArray()),true,ct);
            var solution = result.Recommendations.Single();
            prediction = solution.IsFeasible ? solution.PredictedFinalGpa : null;
            status = solution.SolverStatus;
        }
        else
        {
            var courses = rows.Select(c=>new Selection(c.CourseId,c.SimulationCourseId,c.SuggestedGradeLetter,
                c.ReplacedGrade!=null,c.MinimumGrade)).ToArray();
            var distribution = rows.GroupBy(c=>c.SuggestedGradeLetter).Select(g=>new GradeDistribution(g.Key,g.Sum(c=>c.Credits))).ToArray();
            var result = await whatIf.CalculateAsync(student,new(plan.TargetGpa,plan.TotalGpaCredits,courses,locks,
                dashboard.RowVersion,plan.ScenarioType,"REBALANCE",distribution,margin,plan.WeightSource,plan.Track,plan.MinimumGrade),ct);
            prediction = result.IsFeasible ? result.NewGpa : null;
            status = result.BusinessStatus;
        }
        var outcome = prediction.HasValue ? $"GPA dự kiến {prediction:0.######}, đạt mục tiêu {plan.TargetGpa:0.######}."
            : status switch {
                "INFEASIBLE" or "GPA_UNREACHABLE" => "Không có phương án đạt mục tiêu với các khóa này.",
                "SAFETY_MARGIN_UNREACHABLE" => "Không đạt được biên an toàn của kế hoạch.",
                _ => "Chưa xác nhận được phương án. Hãy kiểm tra trong mục What-if."
            };
        return $"Nếu {selected.CourseNameSnapshot} đạt {grade}, giữ các khóa khác và cân đối tự do: {outcome} "+
            (retakes.Length>0 ? $"Giả định giữ {retakes.Length} môn cải thiện. " : "")+"Kế hoạch đã lưu không thay đổi.";
    }
}
