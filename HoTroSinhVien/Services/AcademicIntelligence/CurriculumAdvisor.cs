using HoTroSinhVien.Dtos.Progress;
using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Entities;

namespace HoTroSinhVien.Services.AcademicIntelligence;

public record SubjectGroup(string Name, decimal? Average, int Credits, List<CourseEvidence> Evidence, string Advice);
public record SubjectAdvice(int? Id, string Name, int Semester, int? Credits, string Kind, string Group,
    decimal? Estimate, string? Goal, string Action, string Reason, string Method, int Priority);
public record CurriculumAdvice(List<SubjectGroup> Groups, List<SubjectAdvice> Remaining, string Summary);

public static class CurriculumAdvisor
{
    private const string Thinking="Tư duy và toán học", Politics="Lý luận chính trị",
        Engineering="Kỹ thuật và hệ thống", Coding="Lập trình và phần mềm",
        Security="An toàn thông tin và mật mã", Data="Dữ liệu và AI",
        Language="Ngoại ngữ", Practice="Đồ án và thực tập", General="Pháp luật và kỹ năng chung",
        Physical="Thể chất và quốc phòng", Other="Chưa phân nhóm";
    private static readonly Dictionary<string,string> Methods = new()
    {
        [Thinking]="Tự giải một bài mỗi dạng. Sau hai ngày, làm lại bước sai mà không xem đáp án.",
        [Politics]="Lập bảng so sánh các khái niệm, ghi mốc lịch sử và tự trình bày một ví dụ cho từng luận điểm.",
        [Engineering]="Vẽ sơ đồ khối, dự đoán đầu ra rồi kiểm tra bằng bài thực hành.",
        [Coding]="Viết một chức năng nhỏ mỗi tuần, chạy thử cả trường hợp biên và giải thích từng lỗi.",
        [Security]="Vẽ luồng dữ liệu, xác định yêu cầu bảo vệ và đối chiếu với tình huống trong giáo trình.",
        [Data]="Làm một ví dụ nhỏ bằng tay rồi đối chiếu kết quả trên bộ dữ liệu mẫu.",
        [Language]="Ôn cụm từ theo chủ đề, đọc một đoạn ngắn và tóm tắt thành lời.",
        [Practice]="Chia sản phẩm thành các mốc theo tuần, thống nhất tiêu chí nghiệm thu với giảng viên.",
        [General]="Tóm tắt nguyên tắc chính rồi áp dụng vào một tình huống thực tế.",
        [Physical]="Kiểm tra chuẩn đạt và tập theo nội dung giảng viên hướng dẫn.",
        [Other]="Đọc đề cương, xác định kiến thức đầu vào và làm bài tự kiểm tra trước khi đặt mục tiêu."
    };

    public static string Classify(string title)
    {
        var s=System.Text.RegularExpressions.Regex.Replace(title.ToLowerInvariant().Normalize(), @"[\s_–—-]+", " ").Trim();
        if ((s.Contains("chuyên ngành") && s.Contains("bắt buộc")) ||
            s.Contains("thực tập cơ sở chuyên ngành") || s.Contains("thực tập tốt nghiệp") ||
            s.Contains("thực tập cơ sở ngành") || s.Contains("thực tập cs chuyên ngành") ||
            s.Contains("thực tập cơ sở cn") || s.Contains("học phần cn bắt buộc"))
            return Coding;
        bool Has(params string[] words) => words.Any(w=>s.Contains(w,StringComparison.Ordinal));
        if (Has("tiếng anh","ngoại ngữ","tiếng nhật","tiếng trung","english")) return Language;
        if (Has("triết học","kinh tế chính trị","tư tưởng hồ chí minh","chủ nghĩa xã hội","lịch sử đảng","đường lối","lý luận chính trị","mác","lênin","cnxh","mac-lenin")) return Politics;
        if (Has("thể chất","quốc phòng","gdtc","gdqp","quân sự","thể dục")) return Physical;
        if (Has("đồ án","thực tập","khóa luận","khoá luận")) return Practice;
        if (Has("an toàn","bảo mật","mật mã","attt","an ninh","điều tra số","mã độc","lỗ hổng","giấu tin","chứng thực","phòng thủ")) return Security;
        if (Has("cơ sở dữ liệu","csdl","trí tuệ nhân tạo","học máy","học sâu","khai phá","thị giác máy tính","khoa học dữ liệu","dữ liệu lớn","xử lý ngôn ngữ","mạng nơ","mạng neural")) return Data;
        if (Has("lập trình","phát triển ứng dụng","android","phần mềm","phầm mềm","giao diện người dùng","ứng dụng web",".net","tin học","hệ thống thông tin","cấu trúc dữ liệu","giải thuật","thuật toán")) return Coding;
        if (Has("toán cao cấp","toán ứng dụng","toán cơ sở","giải tích","tối ưu hoá","toán rời rạc","toán học","giải tích","đại số","xác suất","thống kê","phương pháp tính","độ phức tạp","logic","lôgic","tư duy","tối ưu hóa","vật lý","vật lí","hình học")) return Thinking;
        if (Has("điện","vi mạch","mạch","tín hiệu","đám mây","điện toán","vi xử lý","cảm biến","đo lường","điều khiển","nhúng","mạng","máy tính","linux","hệ điều hành","viễn thông","truyền","iot","plc","vlsi","soc","robot","kỹ thuật","kĩ thuật","xử lý ảnh","hệ thống","tin số")) return Engineering;
        if (Has("pháp luật","kỹ năng","kinh tế","quản trị","khởi nghiệp","nghiên cứu khoa học","môi trường","văn hóa","giao tiếp")) return General;
        return Other;
    }

    public static CurriculumAdvice Build(ProgressResponse plan, IReadOnlyList<GradeConversion> scale)
    {
        var all=plan.Semesters.SelectMany(s=>s.Required.Select(c=>(Course:c,Term:s.SemesterNo,Group:(ProgressGroupItem?)null))
            .Concat(s.Groups.SelectMany(g=>g.Options.Select(c=>(Course:c,Term:s.SemesterNo,Group:(ProgressGroupItem?)g))))).ToList();
        var graded=all.Where(x=>x.Course.StudentCourseId!=null && x.Course.Grade4 is >=0 and <=4 &&
            x.Course.Credits>0 && (x.Course.Status is "PASSED" or "FAILED"))
            .DistinctBy(x=>x.Course.StudentCourseId).ToList();
        var groups=new List<SubjectGroup>();
        foreach(var (name,method) in Methods)
        {
            var evidence=graded.Where(x=>Classify(x.Course.Name)==name).Select(x=>new CourseEvidence(
                x.Course.CourseId??0,x.Course.Code,x.Course.Name,"Kỳ "+x.Term,x.Course.Credits!.Value,x.Course.Grade4!.Value))
                .OrderByDescending(e=>e.Grade4).ToList();
            int credits=evidence.Sum(e=>e.Credits);
            decimal? average=credits==0 || name==Other ? null : evidence.Sum(e=>e.Grade4*e.Credits)/credits;
            groups.Add(new(name,average,credits,evidence,method));
        }
        var remaining=new List<SubjectAdvice>();
        var levels=scale.Where(g=>g.IsPassed && g.GradePoint>=2m).OrderBy(g=>g.GradePoint).ToList();
        foreach(var (c,term,group) in all)
        {
            if(c.Status=="PASSED" || (group?.Done==true && c.Status!="IN_PROGRESS")) continue;
            var subject=Classify(c.Name);
            var area=groups.Single(g=>g.Name==subject);
            var evidence=area.Evidence.Where(e=>e.CourseId!=c.CourseId).ToList();
            var credits=evidence.Sum(e=>e.Credits);
            decimal? mean=credits==0 || area.Name==Other ? null : evidence.Sum(e=>e.Grade4*e.Credits)/credits;
            var retry=c.Status=="FAILED";
            var kind=group==null?"Bắt buộc":$"Tự chọn · {group.Title} · còn {Math.Max(0,group.CreditsRequired-group.CreditsEarned)} TC";
            if(retry) kind+=group==null?" · Học lại":" · Đã trượt";
            if(c.Status=="IN_PROGRESS") kind+=" · Đang học";
            var check=c.MatchStatus=="NEEDS_REVIEW" || c.Credits is not >0;
            var action=check?"Kiểm tra dữ liệu":retry && group!=null?"Cân nhắc học lại hoặc đổi môn":retry?"Ôn lại trước":mean==null?"Kiểm tra đầu vào":
                mean<2.5m?"Củng cố nền tảng":mean>=3.2m && evidence.Count>=2?"Tận dụng thế mạnh":"Luyện tập đều";
            var reason=mean==null?"Chưa có điểm môn cùng nhóm đủ để ước lượng.":
                $"TB {evidence.Count} môn cùng nhóm ({credits} TC), gồm "+string.Join(", ",evidence.Take(2).Select(e=>$"{e.Name} {e.Grade4:0.##}/4"))+
                (evidence.Count==1?". Chỉ có một dẫn chứng.":".");
            if(retry) reason="Đã có kết quả chưa đạt. "+reason;
            if(!c.CountsTowardGpa) reason+=" Không tính vào GPA.";
            var goal=check?null:!c.CountsTowardGpa?"Đạt":mean==null?null:
                (levels.FirstOrDefault(g=>g.GradePoint>=mean.Value)??levels.LastOrDefault())?.LetterGrade;
            if (check) { mean=null; reason="Cần đối chiếu môn hoặc số tín chỉ trước khi tính điểm."; }
            var priority=(retry && group==null?100:0)+(c.Status=="IN_PROGRESS"?50:0)+(mean<2.5m?10:0)+(c.Credits??0);
            remaining.Add(new(c.CourseId,c.Name,term,c.Credits,kind,area.Name,mean,goal,action,reason,area.Advice,priority));
        }
        var ranked=groups.Where(g=>g.Average!=null && g.Evidence.Count>=2).OrderByDescending(g=>g.Average).ToList();
        var summary=ranked.Count==0?"Mỗi nhóm cần ít nhất hai môn có điểm để so sánh.":
            $"Nhóm có điểm cao nhất trong các nhóm đủ dữ liệu: {ranked[0].Name} ({ranked[0].Average:0.##}/4).";
        var weak=ranked.LastOrDefault(g=>g.Average<2.5m && remaining.Any(c=>c.Group==g.Name));
        if(weak!=null) summary+=$" Nên ôn {weak.Name} ({weak.Average:0.##}/4). "+weak.Advice;
        return new(groups.Where(g=>g.Evidence.Count>0 || remaining.Any(c=>c.Group==g.Name)).ToList(),
            remaining.OrderByDescending(c=>c.Priority>=50).ThenBy(c=>c.Semester).ThenByDescending(c=>c.Priority).ToList(),summary);
    }
}
