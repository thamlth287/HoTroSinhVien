using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Dtos.Progress;
using HoTroSinhVien.Dtos.Schedule;
using HoTroSinhVien.Services.Grades;
using HoTroSinhVien.Services.Profile;
using HoTroSinhVien.Services.Programs;
using HoTroSinhVien.Services.Schedule;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Chatbot;

public sealed class AcademicChatService(AppDbContext db, IGpaService grades, IProfileService profiles,
    IProgramProgressService programs, IScheduleService schedule, TimeProvider clock)
{
    public const string Denied = "Ruby chỉ tra cứu dữ liệu của tài khoản sinh viên đang đăng nhập.";

    public async Task<string> Answer(string student, StudentQuery query, CancellationToken ct)
    {
        switch(query.Topic)
        {
            case PersonalTopic.Profile:
                var profile=await profiles.GetAsync(student,ct);
                var extra=await db.StudentProfiles.AsNoTracking().Where(x=>x.UserId==student)
                    .Select(x=>new {x.Faculty,x.EnrollmentYear}).FirstOrDefaultAsync(ct);
                var info=profile.Student;
                var lines=new List<string>{profile.FullName+" · "+profile.UserId};
                void Add(string label,string? value)
                {
                    if(!string.IsNullOrWhiteSpace(value)) lines.Add(label+" · "+value);
                }
                Add("Lớp",info?.ClassName??info?.DefaultClassName);
                Add("Ngành",info?.Major);
                Add("Khoa",extra?.Faculty);
                Add("Khóa",info?.Cohort);
                Add("Năm nhập học",extra?.EnrollmentYear?.ToString());
                var at=profile.Email?.IndexOf('@')??-1;
                if(query.Text.Contains("email") && !string.IsNullOrWhiteSpace(profile.Email) && at>0)
                    Add("Email",profile.Email[..1]+"***"+profile.Email[at..]);
                return string.Join("\n",lines);
            case PersonalTopic.Gpa:
                var summary=(await grades.GetDashboardAsync(student,new(){OfficialOnly=true},ct)).Summary;
                return summary.Gpa4 is decimal gpa
                    ? $"GPA tích lũy theo bảng điểm chính thức là {gpa:0.00}/4 trên {summary.GpaCredits} tín chỉ."
                    : "Bạn chưa có điểm chính thức đủ điều kiện tính GPA.";
            case PersonalTopic.Failed:
                return Failed((await grades.GetDashboardAsync(student,new(),ct)).Courses);
            case PersonalTopic.Remaining:
                return Remaining(await programs.GetProgressAsync(student,null,ct),query.Text.Contains("bat buoc"));
            case PersonalTopic.Schedule:
                var today=DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
                var window=ChatDateParser.Parse(query.Text,today);
                if(window==null) return "Ngày chưa hợp lệ. Bạn nhập theo dạng 15/01/2027 nhé.";
                var week=await schedule.GetWeekAsync(student,window.Date,ct);
                if(window.WholeWeek && week.Semester==null)
                    week=await schedule.GetWeekAsync(student,window.Date.AddDays(6),ct);
                return Classes(week,window);
            default: return Denied;
        }
    }

    public static string Failed(IReadOnlyList<GpaCourseResult> courses)
    {
        if(!courses.Any(c=>c.Status is "PASSED" or "FAILED" or "DEBT"))
            return "Chưa có kết quả để kiểm tra môn trượt. Hãy cập nhật bảng điểm.";
        var rows=courses.Where(c=>c.Status is "FAILED" or "DEBT").ToList();
        if(rows.Count==0) return "Bảng điểm hiện tại không ghi nhận môn trượt hoặc nợ.";
        var total=rows.Sum(c=>c.Credits??0);
        var count=rows.Any(c=>c.Credits is not >0)?$"ít nhất {total} TC":$"{total} TC";
        var lines=rows.Select(c=>$"• {c.CourseName} · {c.Credits?.ToString()??"?"} TC · "+
            (c.Status=="FAILED"?"Trượt":"Nợ")+(c.WaitingForExam?" · Chờ thi bù":"")+
            (c.IsOfficial?"":" · Tự nhập"));
        return $"Theo lần học đang được tính, bạn còn {rows.Count} môn chưa đạt ({count}).\n"+string.Join("\n",lines);
    }

    public static string Remaining(ProgressResponse plan,bool requiredOnly)
    {
        if(plan.ProgramId==null) return "Bạn hãy chọn chương trình đào tạo ở mục Tiến độ trước.";
        var required=plan.Semesters.SelectMany(s=>s.Required.Select(c=>(s.SemesterNo,Course:c)))
            .Where(x=>x.Course.Status=="NOT_TAKEN").ToList();
        var pending=required.Count(x=>x.Course.MatchStatus=="NEEDS_REVIEW");
        var rows=required.Where(x=>x.Course.MatchStatus!="NEEDS_REVIEW").ToList();
        var lines=new List<string>{$"{plan.ProgramName} · {rows.Count} môn bắt buộc chưa học đã xác định."};
        foreach(var term in rows.GroupBy(x=>x.SemesterNo).OrderBy(g=>g.Key))
            lines.Add($"Kỳ {term.Key} · "+string.Join(", ",term.Select(x=>x.Course.Name)));
        if(pending>0) lines.Add($"Có {pending} môn bắt buộc cần đối chiếu trong mục Tiến độ.");
        if(!requiredOnly)
        {
            foreach(var group in plan.Semesters.SelectMany(s=>s.Groups).DistinctBy(g=>g.GroupId))
            {
                int need=group.CreditsRequired-group.CreditsEarned-
                    group.Options.Where(c=>c.Status=="IN_PROGRESS").Sum(c=>c.Credits??0);
                if(need<=0) continue;
                var options=group.Options.Where(c=>c.Status=="NOT_TAKEN" && c.MatchStatus!="NEEDS_REVIEW")
                    .Select(c=>c.Name).ToArray();
                lines.Add($"Tự chọn · {group.Title} · cần chọn thêm {need} TC nếu đạt các môn đang học. "+
                    (options.Length>0?"Có thể chọn: "+string.Join(", ",options):"Kiểm tra lại nhóm ở mục Tiến độ."));
            }
        }
        return string.Join("\n",lines);
    }

    public static string Classes(ScheduleWeekResponse week, ScheduleWindow window)
    {
        if(week.Semester==null) return "Ngày hoặc tuần này nằm ngoài học kỳ đã cập nhật.";
        if(week.Timetable==null || week.Timetable.SectionCount==0)
            return "Chưa có thời khóa biểu của học kỳ này. Hãy đồng bộ ở mục Lịch học.";
        var title=window.WholeWeek?$"Tuần {week.WeekStart:dd/MM/yyyy} – {week.WeekEnd:dd/MM/yyyy}":
            $"Ngày {window.Date:dd/MM/yyyy}";
        if(window.Period!="") title+=" · Buổi "+window.Period;
        var lines=new List<string>();
        bool unknown=false;
        foreach(var day in week.Days.Where(d=>window.WholeWeek || d.Date==window.Date).OrderBy(d=>d.Date))
        {
            foreach(var lesson in day.Items.Where(x=>x.Kind==ScheduleItemKinds.Section).OrderBy(x=>x.StartPeriod))
            {
                if(window.Period!="")
                {
                    if(lesson.StartTime is not TimeOnly start){unknown=true;continue;}
                    var period=start.Hour<12?"sáng":start.Hour<18?"chiều":"tối";
                    if(period!=window.Period) continue;
                }
                var date=window.WholeWeek?$"{day.Date:dd/MM} · ":"";
                var hour=lesson.StartTime.HasValue && lesson.EndTime.HasValue
                    ? $" ({lesson.StartTime:HH:mm}–{lesson.EndTime:HH:mm})" : "";
                var room=string.IsNullOrWhiteSpace(lesson.Room)?"Chưa có phòng":"Phòng "+lesson.Room;
                lines.Add($"• {date}{lesson.Title} · Tiết {lesson.StartPeriod}–{lesson.EndPeriod}{hour} · {room}");
            }
        }
        if(unknown) lines.Add("Một số lớp chưa có giờ bắt đầu. Hãy hỏi lịch cả ngày để xem đủ.");
        if(lines.Count==0) lines.Add("Không có lớp trong thời khóa biểu đã đồng bộ.");
        return title+"\n"+string.Join("\n",lines);
    }
}
