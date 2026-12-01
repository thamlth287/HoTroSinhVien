using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.Review;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Controllers;

[ApiController]
[Route("api/review")]
[Authorize(Roles = UserRoles.Student + "," + UserRoles.Admin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Tags("Ôn tập")]
public sealed class ReviewController(AppDbContext db, TimeProvider clock, IConfiguration configuration) : ControllerBase
{
    private bool IsAdmin => User.IsInRole(UserRoles.Admin);
    private string UserId => User.GetUserId();

    [HttpGet("sets")]
    public async Task<IActionResult> ListSets(int? courseId, CancellationToken token)
    {
        var sets = IsAdmin
            ? db.Set<ReviewSet>().Where(x => x.OwnerId == null)
            : db.Set<ReviewSet>().Where(x => x.OwnerId == null || x.OwnerId == UserId);
        if (courseId is not null) sets = sets.Where(x => x.CourseId == courseId);

        return Ok(await sets.AsNoTracking().OrderBy(x => x.Course.Name).ThenBy(x => x.Title)
            .Select(x => new
            {
                x.Id, x.CourseId, CourseName = x.Course.Name, x.Title, x.QuestionCount,
                IsPrivate = x.OwnerId != null
            }).ToListAsync(token));
    }

    [HttpPost("sets")]
    [RequestSizeLimit(1_500_000)]
    public async Task<IActionResult> CreateSet(SaveReviewSet request, CancellationToken token)
    {
        var title = request.Title.Trim();
        if (title.Length == 0)
            return Problem(statusCode: 400, detail: "Vui lòng nhập tên đề.");
        var course = await db.Courses.AnyAsync(x => x.CourseId == request.CourseId, token);
        if (!course)
            return Problem(statusCode: 400, detail: "Môn học không tồn tại.");

        var questions = ReviewTemplate.Parse(request.Template);
        var set = new ReviewSet
        {
            Id = Guid.NewGuid(),
            CourseId = request.CourseId,
            Title = title,
            OwnerId = IsAdmin ? null : UserId,
            QuestionCount = questions.Length,
            QuestionsJson = JsonSerializer.Serialize(questions)
        };
        db.Add(set);
        await db.SaveChangesAsync(token);
        return StatusCode(201, new { set.Id, set.QuestionCount });
    }

    [HttpGet("sets/{id:guid}")]
    [Authorize(Roles = UserRoles.Admin)]
    public async Task<IActionResult> GetSharedSet(Guid id, CancellationToken token)
    {
        var set = await db.Set<ReviewSet>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == null, token);
        if (set is null) return NotFound();

        return Ok(new
        {
            set.Id, set.CourseId, set.Title,
            Template = ReviewTemplate.Format(ReadQuestions(set.QuestionsJson))
        });
    }

    [HttpPut("sets/{id:guid}")]
    [Authorize(Roles = UserRoles.Admin)]
    [RequestSizeLimit(1_500_000)]
    public async Task<IActionResult> UpdateSharedSet(Guid id, SaveReviewSet request, CancellationToken token)
    {
        var set = await db.Set<ReviewSet>()
            .SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == null, token);
        if (set is null) return NotFound();
        if (!await db.Courses.AnyAsync(x => x.CourseId == request.CourseId, token))
            return Problem(statusCode: 400, detail: "Môn học không tồn tại.");

        var questions = ReviewTemplate.Parse(request.Template);
        set.CourseId = request.CourseId;
        set.Title = request.Title.Trim();
        set.QuestionCount = questions.Length;
        set.QuestionsJson = JsonSerializer.Serialize(questions);
        if (!await SaveChanges(token)) return Conflict();

        return Ok(new { set.Id, set.QuestionCount });
    }

    [HttpDelete("sets/{id:guid}")]
    public async Task<IActionResult> DeleteSet(Guid id, CancellationToken token)
    {
        var owner = IsAdmin ? null : UserId;
        var query = db.Set<ReviewSet>().Where(x => x.Id == id);
        query = owner is null ? query.Where(x => x.OwnerId == null) : query.Where(x => x.OwnerId == owner);
        return await query.ExecuteDeleteAsync(token) == 0 ? NotFound() : NoContent();
    }

    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ReviewFileReader.RequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = ReviewFileReader.RequestLimit)]
    public async Task<IActionResult> Import([FromForm] IFormFile file, CancellationToken token)
    {
        var source = await ReviewFileReader.ReadAsync(file, configuration["Review:LibreOfficePath"], token);
        var content = ReviewTemplate.ReadImport(source);
        if (content.Template.Length > ReviewTemplate.MaxTextLength)
            return Problem(statusCode: 400, detail: "Nội dung trích xuất vượt quá 160.000 ký tự.");
        var courseId = content.Course is null ? null : await ResolveCourseId(content.Course, token);
        return Ok(new { content.Template, content.Title, CourseHint = content.Course, CourseId = courseId });
    }

    private async Task<int?> ResolveCourseId(string value, CancellationToken token)
    {
        var code = value.ToUpperInvariant();
        var byCode = await db.Courses.Where(x => x.Code == code)
            .Select(x => (int?)x.CourseId).FirstOrDefaultAsync(token);
        if (byCode is not null) return byCode;

        var byName = await db.Courses.Where(x => x.Name == value)
            .Select(x => x.CourseId).Take(2).ToListAsync(token);
        return byName.Count == 1 ? byName[0] : null;
    }

    [HttpPost("sets/{id:guid}/attempts")]
    [Authorize(Roles = UserRoles.Student)]
    public async Task<IActionResult> Start(Guid id, StartReviewAttempt request, CancellationToken token)
    {
        var set = await db.Set<ReviewSet>().AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == id && (x.OwnerId == null || x.OwnerId == UserId), token);
        if (set is null) return NotFound();

        var questions = ReadQuestions(set.QuestionsJson);
        if (request.Shuffle) Random.Shared.Shuffle(questions.AsSpan());
        var attempt = new ReviewAttempt
        {
            Id = Guid.NewGuid(),
            StudentId = UserId,
            IsExam = request.IsExam,
            Deadline = request.IsExam ? clock.GetUtcNow().AddMinutes(request.Minutes) : null,
            QuestionsJson = JsonSerializer.Serialize(questions)
        };
        db.Add(attempt);
        await db.SaveChangesAsync(token);
        return Ok(Present(attempt, questions));
    }

    [HttpGet("attempts/{id:guid}")]
    [Authorize(Roles = UserRoles.Student)]
    public async Task<IActionResult> GetAttempt(Guid id, CancellationToken token)
    {
        var attempt = await OwnAttempt(id, token);
        return attempt is null ? NotFound() : Ok(Present(attempt, ReadQuestions(attempt.QuestionsJson)));
    }

    [HttpPut("attempts/{id:guid}/answers/{index:int}")]
    [Authorize(Roles = UserRoles.Student)]
    public async Task<IActionResult> Answer(Guid id, int index, SubmitReviewAnswer request, CancellationToken token)
    {
        var attempt = await OwnAttempt(id, token);
        if (attempt is null) return NotFound();
        if (IsClosed(attempt)) return Closed();

        var questions = ReadQuestions(attempt.QuestionsJson);
        if (index < 0 || index >= questions.Length || (!attempt.IsExam && index != attempt.Position))
            return Problem(statusCode: 409, detail: "Câu hỏi hiện tại đã thay đổi.");
        if (!attempt.IsExam && attempt.CanAdvance)
            return Ok(new { correct = (bool?)true });

        var question = questions[index];
        var values = request.Values;
        if (values.Any(x => x is null || x.Length > 2000) ||
            (question.Options.Length == 0 && values.Length != 1) ||
            (question.Options.Length > 0 &&
             ((question.Correct.Length == 1 && values.Length > 1) ||
              values.Any(value => !question.Options.Any(option => option.Key == value)))))
            return Problem(statusCode: 400, detail: "Đáp án không hợp lệ.");

        if (attempt.IsExam)
        {
            var answers = ReadAnswers(attempt);
            answers[index] = values;
            attempt.AnswersJson = JsonSerializer.Serialize(answers);
        }
        else
        {
            attempt.CanAdvance = ReviewTemplate.IsCorrect(question, values);
        }

        if (!await SaveChanges(token)) return Conflict();
        return Ok(new { correct = attempt.IsExam ? null : (bool?)attempt.CanAdvance });
    }

    [HttpPost("attempts/{id:guid}/next")]
    [Authorize(Roles = UserRoles.Student)]
    public async Task<IActionResult> Next(Guid id, AdvanceReviewAttempt request, CancellationToken token)
    {
        var attempt = await OwnAttempt(id, token);
        if (attempt is null) return NotFound();
        var questions = ReadQuestions(attempt.QuestionsJson);
        if (attempt.IsExam || attempt.Position != request.Index || !attempt.CanAdvance || attempt.Finished)
            return Problem(statusCode: 409, detail: "Chỉ chuyển câu sau khi trả lời đúng câu hiện tại.");

        attempt.Position++;
        attempt.CanAdvance = false;
        attempt.Finished = attempt.Position == questions.Length;
        if (!await SaveChanges(token)) return Conflict();
        return Ok(Present(attempt, questions));
    }

    [HttpPost("attempts/{id:guid}/finish")]
    [Authorize(Roles = UserRoles.Student)]
    public async Task<IActionResult> Finish(Guid id, CancellationToken token)
    {
        var attempt = await OwnAttempt(id, token);
        if (attempt is null) return NotFound();
        if (!attempt.IsExam) return BadRequest();
        if (!attempt.Finished)
        {
            attempt.Finished = true;
            if (!await SaveChanges(token)) return Conflict();
        }
        return Ok(Present(attempt, ReadQuestions(attempt.QuestionsJson)));
    }

    private Task<ReviewAttempt?> OwnAttempt(Guid id, CancellationToken token) =>
        db.Set<ReviewAttempt>().SingleOrDefaultAsync(x => x.Id == id && x.StudentId == UserId, token);

    private bool IsClosed(ReviewAttempt attempt) =>
        attempt.Finished || (attempt.Deadline is { } deadline && clock.GetUtcNow() >= deadline);

    private ObjectResult Closed() =>
        Problem(statusCode: 409, detail: "Bài làm đã kết thúc. Hãy tải lại để xem kết quả.");

    private async Task<bool> SaveChanges(CancellationToken token)
    {
        try
        {
            await db.SaveChangesAsync(token);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private static ReviewQuestion[] ReadQuestions(string json) =>
        JsonSerializer.Deserialize<ReviewQuestion[]>(json)!;

    private static Dictionary<int, string[]> ReadAnswers(ReviewAttempt attempt) =>
        JsonSerializer.Deserialize<Dictionary<int, string[]>>(attempt.AnswersJson)!;

    private object Present(ReviewAttempt attempt, ReviewQuestion[] questions)
    {
        var answers = ReadAnswers(attempt);
        var closed = IsClosed(attempt);
        int? score = null;
        if (closed)
        {
            score = attempt.IsExam
                ? questions.Where((question, index) => answers.TryGetValue(index, out var values)
                    && ReviewTemplate.IsCorrect(question, values)).Count()
                : questions.Length;
        }

        var presented = questions.Select((question, index) => new
        {
            Index = index, question.Text, question.Options,
            AllowsMultiple = question.Options.Length > 0 && question.Correct.Length > 1,
            Values = answers.GetValueOrDefault(index)
        });
        return new
        {
            attempt.Id, attempt.IsExam, attempt.Deadline, ServerTime = clock.GetUtcNow(),
            Finished = closed, Total = questions.Length, Score = score, attempt.CanAdvance,
            Questions = closed ? presented.Take(0)
                : attempt.IsExam ? presented : presented.Skip(attempt.Position).Take(1)
        };
    }
}

public sealed record SaveReviewSet(
    [Range(1, int.MaxValue)] int CourseId,
    [Required, StringLength(200)] string Title,
    [Required, StringLength(ReviewTemplate.MaxTextLength)] string Template);

public sealed record StartReviewAttempt(bool IsExam, bool Shuffle, [Range(1, 180)] int Minutes);
public sealed record SubmitReviewAnswer([Required, MaxLength(4)] string[] Values);
public sealed record AdvanceReviewAttempt(int Index);
