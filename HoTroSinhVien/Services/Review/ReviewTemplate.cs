using System.Text;
using System.Text.RegularExpressions;
using HoTroSinhVien.Exceptions;

namespace HoTroSinhVien.Services.Review;

public sealed record ReviewOption(string Key, string Text);
public sealed record ReviewQuestion(string Text, ReviewOption[] Options, string[] Correct);

public sealed record ReviewImportContent(string? Course, string? Title, string Template);

public static partial class ReviewTemplate
{
    public const int MaxTextLength = 160_000;

    [GeneratedRegex(@"^Câu\s+[0-9]+\s*[.):]\s*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex QuestionLine();

    [GeneratedRegex(@"^(\*)?\s*([A-D])\s*\.\s*(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex OptionLine();

    [GeneratedRegex("^\\*\\s*\"(.+)\"$")]
    private static partial Regex AnswerLine();

    public static ReviewImportContent ReadImport(string source)
    {
        string? course = null;
        string? title = null;
        using var reader = new StringReader(source.Normalize());
        while (reader.ReadLine() is { } raw)
        {
            var line = raw.Trim().TrimStart('\uFEFF').Trim();
            if (line.Length == 0) continue;

            if (QuestionLine().IsMatch(line))
                return new ReviewImportContent(course, title, string.Join("\n", line, reader.ReadToEnd()).Trim());

            var separator = line.IndexOf(':');
            var label = separator < 0 ? "" : line[..separator].Trim().ToUpperInvariant();
            var value = separator < 0 ? "" : line[(separator + 1)..].Trim();
            if (value.Length == 0 || value.Length > 200)
                throw new BusinessRuleException("Trước câu hỏi, dùng dòng 'Môn: ...' hoặc 'Tên bộ đề: ...' với nội dung tối đa 200 ký tự.");

            switch (label)
            {
                case "MÔN" or "MÔN HỌC" when course is null:
                    course = value;
                    break;
                case "TÊN BỘ ĐỀ" or "TÊN ĐỀ" when title is null:
                    title = value;
                    break;
                default:
                    throw new BusinessRuleException($"Dòng đầu đề không hợp lệ hoặc bị lặp: {label}.");
            }
        }

        throw new BusinessRuleException("Không tìm thấy câu hỏi trong file.");
    }

    public static string Format(IReadOnlyList<ReviewQuestion> questions)
    {
        var lines = new List<string>();
        for (var index = 0; index < questions.Count; index++)
        {
            var question = questions[index];
            lines.Add($"Câu {index + 1}. {question.Text}");
            if (question.Options.Length == 0)
            {
                lines.AddRange(question.Correct.Select(value => $"*\"{value}\""));
                continue;
            }

            foreach (var option in question.Options)
            {
                var mark = question.Correct.Contains(option.Key) ? "*" : "";
                lines.Add($"{mark}{option.Key}. {option.Text}");
            }
        }

        return string.Join("\n", lines);
    }

    public static ReviewQuestion[] Parse(string source)
    {
        if (string.IsNullOrWhiteSpace(source) || source.Length > MaxTextLength)
            throw new BusinessRuleException("Nội dung đề phải có từ 1 đến 160.000 ký tự.");

        var questions = new List<ReviewQuestion>();
        var options = new List<ReviewOption>();
        var correct = new List<string>();
        var prompt = new StringBuilder();
        var lineNumber = 0;
        var questionStart = 0;

        void FinishQuestion()
        {
            if (questionStart == 0) return;
            if (prompt.Length == 0 || correct.Count == 0 || (options.Count != 0 && options.Count != 4))
                throw new BusinessRuleException($"Câu ở dòng {questionStart} cần có nội dung và đủ A–D với ít nhất một dấu *, hoặc đáp án dạng *\"đáp án\".");
            if (questions.Count >= 200)
                throw new BusinessRuleException("Một đề có tối đa 200 câu.");
            questions.Add(new ReviewQuestion(prompt.ToString(), options.ToArray(), correct.ToArray()));
            options.Clear();
            correct.Clear();
            prompt.Clear();
        }

        using var reader = new StringReader(source.Normalize());
        while (reader.ReadLine() is { } raw)
        {
            lineNumber++;
            var line = raw.Trim().TrimStart('\uFEFF').Trim();
            if (line.Length == 0) continue;
            var heading = QuestionLine().Match(line);
            if (heading.Success)
            {
                FinishQuestion();
                questionStart = lineNumber;
                prompt.Append(heading.Groups[1].Value.Trim());
                continue;
            }
            if (questionStart == 0)
                throw new BusinessRuleException($"Dòng {lineNumber} phải bắt đầu bằng Câu 1.");

            var option = OptionLine().Match(line);
            if (option.Success)
            {
                var key = option.Groups[2].Value.ToUpperInvariant();
                if (options.Count >= 4 || key[0] != 'A' + options.Count || (options.Count == 0 && correct.Count != 0))
                    throw new BusinessRuleException($"Dòng {lineNumber} phải theo thứ tự A, B, C, D và chỉ dùng một kiểu đáp án.");
                options.Add(new ReviewOption(key, option.Groups[3].Value.Trim()));
                if (option.Groups[1].Success) correct.Add(key);
                continue;
            }

            var answer = AnswerLine().Match(line);
            if (answer.Success && options.Count == 0 && answer.Groups[1].Value.Trim().Length > 0)
            {
                var value = answer.Groups[1].Value.Trim();
                if (value.Length > 2000)
                    throw new BusinessRuleException($"Đáp án ở dòng {lineNumber} vượt quá 2.000 ký tự.");
                correct.Add(value);
                continue;
            }
            if (options.Count != 0 || correct.Count != 0 || line.StartsWith('*'))
                throw new BusinessRuleException($"Dòng {lineNumber} sai mẫu. Mỗi lựa chọn hoặc đáp án chiếm một dòng.");
            if (prompt.Length != 0) prompt.AppendLine();
            prompt.Append(line);
        }

        FinishQuestion();
        if (questions.Count == 0) throw new BusinessRuleException("Không tìm thấy câu hỏi theo mẫu.");
        return questions.ToArray();
    }

    public static bool IsCorrect(ReviewQuestion question, string[] answer)
    {
        if (question.Options.Length == 0)
        {
            if (answer.Length != 1) return false;
            var value = NormalizeAnswer(answer[0]);
            return question.Correct.Any(expected => string.Equals(
                NormalizeAnswer(expected), value, StringComparison.OrdinalIgnoreCase));
        }
        return new HashSet<string>(question.Correct, StringComparer.Ordinal).SetEquals(answer);
    }

    private static string NormalizeAnswer(string text) => Regex.Replace(text.Trim().Normalize(), @"\s+", " ");
}
