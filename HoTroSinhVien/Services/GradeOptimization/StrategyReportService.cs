using System.Text;
using System.Text.Json;
using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.AcademicIntelligence;
using HoTroSinhVien.Services.Programs;

namespace HoTroSinhVien.Services.GradeOptimization;

public sealed class StrategyReportService(HttpClient http, IConfiguration config, ISkillAnalysisService analysis,
    IProgramProgressService progress, CourseAffinityService affinity)
{
    public record Example(string alias, string role, int Credits);
    public record Report(string Text, Example[] Examples, string? Elective = null)
    {
        public string ModelInput => JsonSerializer.Serialize(new { courses = Examples }, ModelJson);
    }
    private static readonly JsonSerializerOptions ModelJson = new() {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All)
    };
    private record Chunk(string? Response, bool Done, string? Error,
        [property: System.Text.Json.Serialization.JsonPropertyName("done_reason")] string? Reason);

    public async Task<Report> Prepare(string student, OptimizationPlan plan, CancellationToken ct)
    {
        var proposed = plan.WeightSource == "INCLUDE_PROPOSED";
        var profile = await analysis.ProfileAsync(student, ct);
        var curriculum = await progress.GetProgressAsync(student, plan.Track, ct);
        var options = curriculum.Semesters.SelectMany(s => s.Groups).Where(g => !g.Done)
            .SelectMany(g => g.Options).Where(c => c.Status == "NOT_TAKEN")
            .Select(c => c.CourseId).OfType<int>().ToHashSet();
        var ids = CourseAffinityService.Remaining(curriculum)
            .Where(c => c.CourseType == "ELECTIVE" && options.Contains(c.CourseId))
            .Select(c => c.CourseId).Distinct().ToArray();
        var candidates = await affinity.EvaluatePlanAsync(student, ids, proposed, curriculum, ct, profile);
        return Build(plan, proposed ? profile.Reference ?? profile : profile, candidates ?? []);
    }

    public static Report Build(OptimizationPlan plan, SkillProfile profile, IEnumerable<CourseAffinity> options)
    {
        var proposed = plan.WeightSource == "INCLUDE_PROPOSED";
        var text = new StringBuilder();
        text.AppendLine($"GPA dự kiến {plan.PredictedGpa:0.######} trên {plan.TotalGpaCredits} TC. Mục tiêu {plan.TargetGpa:0.######}, đích áp dụng {plan.EffectiveTargetGpa:0.######}.");
        if (proposed) text.AppendLine("Có dùng trọng số đề xuất. Các nhận xét chỉ để tham khảo.");
        if (profile.IsColdStart) text.AppendLine("Chưa đủ tín chỉ chuyên ngành để kết luận về thế mạnh.");
        else foreach (var skill in profile.TopStrengths.Take(3))
            text.AppendLine($"Thế mạnh: {skill.SkillName} đạt {skill.Score100:0.#}/100 từ {skill.CourseCount} môn.");

        text.AppendLine();
        var courses = plan.Details.Select((c, i) =>
        {
            var role = c.IsImprovement ? "Cải thiện" : c.StrategyTag is "Gánh điểm" or "Phòng thủ" or "Ổn định" or "Nâng mục tiêu" or "Chưa đủ dữ liệu"
                ? c.StrategyTag : "Chưa phân loại";
            var alias = $"M{i+1}";
            text.Append($"{alias} · {c.CourseNameSnapshot} ({c.Credits} TC) · {role} · {c.SuggestedGradeLetter}");
            if (c.IsLocked) text.Append(" (đã khóa)");
            if (c.AffinityScore is decimal score) text.Append($" · tương thích {score:P1}");
            if (c.ExpectedGrade is decimal expected && c.SuggestedGrade4 > expected)
                text.Append($" · cần cao hơn mức ước tính {c.SuggestedGrade4-expected:0.###} điểm hệ 4");
            if (c.IsImprovement) text.Append($" · tăng {c.ImprovementGain:0.##} điểm trọng số");
            text.AppendLine();
            return new Example(alias, role, c.Credits);
        }).ToArray();
        text.AppendLine();
        if (plan.Details.Any(c => c.IsImprovement))
            text.AppendLine("Hãy kiểm tra điều kiện đăng ký học cải thiện với phòng đào tạo.");
        foreach (var role in new[]{"Gánh điểm","Phòng thủ"})
        {
            var group = courses.Where(c=>c.role==role).ToArray();
            if (group.Length == 0) text.AppendLine($"Kế hoạch chưa có môn được xếp nhóm “{role}”.");
            else
            {
                var advice = role=="Gánh điểm" ? "Ưu tiên giữ mức điểm cao vì các môn này phù hợp với thế mạnh của bạn."
                    : "Giữ mức điểm đã phân bổ để dành thời gian cho các môn cần nâng điểm.";
                text.AppendLine($"{role} · {string.Join(", ",group.Select(c=>c.alias))} ({group.Sum(c=>c.Credits)} TC). {advice}");
            }
        }
        var best = options.Where(c => c.CourseType == "ELECTIVE" && c.ConfidenceLevel == "SUFFICIENT" &&
                c.AffinityScore != null && (proposed || c.IsVerified == true))
            .OrderByDescending(c => c.AffinityScore).ThenByDescending(c => c.ExpectedGrade)
            .ThenBy(c => c.SemesterOrder).ThenBy(c => c.CourseId).FirstOrDefault();
        var elective = best == null ? "Chưa đủ dữ liệu để đề xuất môn tự chọn." :
            $"Bạn có thể cân nhắc {best.CourseName} (kỳ {best.SemesterOrder}, {best.Credits} TC), độ tương thích {best.AffinityScore:P1}. Kiểm tra lịch mở lớp và môn tiên quyết trước khi đăng ký.";
        text.AppendLine(elective);
        // Giữ toàn bộ số liệu trong báo cáo. Chỉ gửi một ví dụ mỗi vai trò để tránh lẫn điểm giữa các môn.
        var examples = courses.GroupBy(c => c.role).Select(g => g.MaxBy(c => c.Credits)!).ToArray();
        return new(text.ToString(), examples, elective);
    }

    // AI chọn phương pháp. Mã môn, vai trò và câu hiển thị luôn do máy chủ kiểm soát.
    private static string Advice(Example course, string method)
    {
        var focus = course.role switch
        {
            "Gánh điểm" => "các dạng bài nâng cao",
            "Phòng thủ" => "kiến thức nền tảng",
            "Cải thiện" => "những phần từng làm sai",
            "Nâng mục tiêu" => "các phần cần nâng điểm",
            _ => "các nội dung trọng tâm trong đề cương"
        };
        var action = method == "practice"
            ? $"Luyện tập {focus}, sau đó tự chấm và ghi lại lỗi cần sửa."
            : $"Tự trình bày lại {focus} rồi đối chiếu với tài liệu học.";
        return $"{course.alias} · {course.role} · {course.Credits} TC. {action}\n";
    }

    public async Task<bool> Write(Report report, Func<string,Task> send, CancellationToken ct)
    {
        await send(report.Text);
        if (report.Examples.Length == 0)
        {
            await send("\nChưa có môn để tư vấn cách ôn tập.");
            return false;
        }
        var model = config["Ollama:Model"];
        if (string.IsNullOrWhiteSpace(model))
        {
            await send("\nChưa cấu hình Ollama. Báo cáo trên được lập từ số liệu của hệ thống.");
            return false;
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(90));
        var token = timeout.Token;
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/generate") {
            Content = JsonContent.Create(new {
                model, stream = true, think = false, options = new { temperature = 0, num_predict = 160 },
                format = new {
                    type = "object",
                    properties = report.Examples.ToDictionary(c => c.alias,
                        _ => new { type = "string", @enum = new[] { "practice", "recall" } }),
                    required = report.Examples.Select(c => c.alias), additionalProperties = false
                },
                system = "Chọn phương pháp ôn tập cho từng mã môn theo vai trò và tín chỉ. practice là làm bài và sửa lỗi, recall là tự nhớ lại và đối chiếu tài liệu. Ưu tiên practice cho môn gánh điểm hoặc cải thiện, recall cho môn phòng thủ. Chỉ trả JSON ánh xạ alias sang phương pháp.",
                prompt = report.ModelInput
            })
        };
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();
            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(token));
            var buffer = new StringBuilder();
            while (await reader.ReadLineAsync(token) is { } line)
            {
                var chunk = JsonSerializer.Deserialize<Chunk>(line, JsonSerializerOptions.Web);
                if (chunk == null || chunk.Error != null) break;
                buffer.Append(chunk.Response);
                if (buffer.Length > 2048) break;
                if (chunk.Done)
                {
                    if (chunk.Reason is not (null or "stop")) break;
                    var choices = JsonSerializer.Deserialize<Dictionary<string,string>>(buffer.ToString(),
                        new JsonSerializerOptions { AllowDuplicateProperties = false });
                    if (choices == null || choices.Count != report.Examples.Length ||
                        report.Examples.Any(c => !choices.TryGetValue(c.alias, out var method) ||
                            method is not ("practice" or "recall"))) break;
                    await send("\nGợi ý từ AI · Hãy đối chiếu với số liệu phía trên.\n");
                    foreach (var course in report.Examples)
                        await send(Advice(course, choices[course.alias]));
                    return true;
                }
            }
        }
        catch (Exception e) when (!ct.IsCancellationRequested &&
            e is HttpRequestException or IOException or JsonException or OperationCanceledException) { }
        ct.ThrowIfCancellationRequested();
        await send("\nKhông nhận được đầy đủ lời khuyên từ Ollama. Hãy dùng số liệu phía trên hoặc thử lại.");
        return false;
    }
}
