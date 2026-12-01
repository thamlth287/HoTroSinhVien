namespace HoTroSinhVien.Entities;

public sealed class ReviewSet
{
    public Guid Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    // Null biểu thị đề dùng chung do admin tạo.
    public string? OwnerId { get; set; }
    public string Title { get; set; } = "";
    public int QuestionCount { get; set; }
    public string QuestionsJson { get; set; } = "";
}

public sealed class ReviewAttempt
{
    public Guid Id { get; set; }
    public string StudentId { get; set; } = "";
    public bool IsExam { get; set; }
    public DateTimeOffset? Deadline { get; set; }
    // Lưu bản chụp đề theo thứ tự của lần làm bài.
    public string QuestionsJson { get; set; } = "";
    public string AnswersJson { get; set; } = "{}";
    public int Position { get; set; }
    public bool CanAdvance { get; set; }
    public bool Finished { get; set; }
    public byte[] Version { get; set; } = [];
}
