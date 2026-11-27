namespace HoTroSinhVien.Common;

/// <summary>Quy tắc chương trình đào tạo.</summary>
public static class ProgramRules
{
    public const int NameMaxLength = 200;

    public const int NoteMaxLength = 500;

    public const int GroupTitleMaxLength = 200;

    public const int MaxSemesterNo = 12;

    /// <summary>Số TC tối đa của một nhóm tự chọn.</summary>
    public const int MaxGroupCredits = 60;

    public static class Requirements
    {
        public const string Required = "REQUIRED";
        public const string Elective = "ELECTIVE";
    }

    public static class Tracks
    {
        /// <summary>Làm đồ án tốt nghiệp.</summary>
        public const string Thesis = "DO_AN";
        /// <summary>Thi tốt nghiệp.</summary>
        public const string Exam = "THI_TN";
    }
}
