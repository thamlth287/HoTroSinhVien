using System.Security.Cryptography;
using System.Text.Json;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.AcademicIntelligence;
using HoTroSinhVien.Services.Grades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HoTroSinhVien.Services.GradeOptimization;

public sealed class OptimizationPlanService(AppDbContext db, IMemoryCache cache, IGpaService grades, IConfiguration config)
{
    private record Pending(string Source,string Cost,byte[] Snapshot);
    private static string Hash(object value)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));

    public async Task<string> Fingerprint(string student,CancellationToken ct)
    {
        var program=await db.StudentProfiles.Where(x=>x.UserId==student).Select(x=>x.ProgramId).SingleOrDefaultAsync(ct);
        var transcript=await db.StudentCourses.AsNoTracking().Where(x=>x.StudentId==student)
            .OrderBy(x=>x.StudentCourseId).ToArrayAsync(ct);
        var sim=await db.SimulationPlans.Where(x=>x.StudentId==student).Select(x=>x.RowVersion).SingleOrDefaultAsync(ct);
        var draft=await db.SimulationCourses.Where(x=>x.Plan.StudentId==student).OrderBy(x=>x.SimulationCourseId)
            .Select(x=>x.RowVersion).ToArrayAsync(ct);
        var programData=await db.TrainingPrograms.AsNoTracking().SingleOrDefaultAsync(x=>x.ProgramId==program,ct);
        var curriculum=await db.ProgramCourses.AsNoTracking().Where(x=>x.ProgramId==program)
            .OrderBy(x=>x.ProgramCourseId).ToArrayAsync(ct);
        var groups=await db.ElectiveGroups.AsNoTracking().Where(x=>x.ProgramId==program).OrderBy(x=>x.GroupId).ToArrayAsync(ct);
        var catalog=await db.Courses.Where(x=>db.ProgramCourses.Any(c=>c.ProgramId==program && c.CourseId==x.CourseId) ||
            db.StudentCourses.Any(c=>c.StudentId==student && c.CourseId==x.CourseId))
            .OrderBy(x=>x.CourseId).Select(x=>new{x.CourseId,x.Name,x.Code,x.Credits,x.CountsTowardGpa}).ToArrayAsync(ct);
        var scale=await db.GradeConversions.AsNoTracking().OrderBy(x=>x.LetterGrade).ToArrayAsync(ct);
        var (skills,matrix)=await CourseSkillMappingService.LoadAsync(db,catalog.Select(c=>c.CourseId).ToArray(),ct);
        var source = Hash(new {program,programData,transcript,sim,draft,curriculum,groups,catalog,scale,
            skills=skills.OrderBy(s=>s.SkillId),
            weights=matrix.OrderBy(m=>m.Key).Select(m=>new {CourseId=m.Key,Rows=m.Value.OrderBy(w=>w.SkillId)})});
        var policy = CourseAttemptRules.Read(config);
        return policy == CourseAttemptRules.Policy.LegacyLatest ? source : Hash(new { source, policy });
    }

    internal OptimizationPlan? Original(string student,Guid? ticket,string source)
    {
        if(ticket==null || cache.Get<Pending>((student,ticket.Value)) is not {} stored || stored.Source!=source)
            return null;
        return JsonSerializer.Deserialize<OptimizationPlan>(stored.Snapshot);
    }

    private Pending RequirePreview(string student,Guid ticket)=>cache.Get<Pending>((student,ticket))??
        throw new ConflictException("Bản xem trước không tồn tại hoặc đã hết hạn. Hãy tạo lại kế hoạch.");

    public OptimizationPlan Preview(string student,Guid ticket)
    {
        var pending=RequirePreview(student,ticket);
        var plan=JsonSerializer.Deserialize<OptimizationPlan>(pending.Snapshot)!;
        plan.SourceHash=pending.Source;
        plan.CostHash=pending.Cost;
        return plan;
    }

    public async Task<OptimizationPlan> ForReport(string student,ReportRequest request,CancellationToken ct)
    {
        if(request.PlanId.HasValue==request.Ticket.HasValue)
            throw new BusinessRuleException("Hãy chọn một kế hoạch đã lưu hoặc một bản xem trước.");
        var plan=request.PlanId is long id ? await Get(student,id,ct) : Preview(student,request.Ticket!.Value);
        if(plan.SourceHash!=await Fingerprint(student,ct))
            throw new ConflictException("Dữ liệu đã thay đổi. Hãy tính lại trước khi xem báo cáo.");
        return plan;
    }

    public SavePreview? Prepare(OptimizationPlan p,object costBasis)
    {
        if(p.SolverStatus is not ("OPTIMAL" or "FEASIBLE" or "VALIDATED")) return null;
        var remaining=p.Details.Where(x=>!x.IsImprovement).ToArray();
        var points=p.KnownWeightedPoints+p.ImprovementGain+remaining.Sum(x=>x.Credits*x.SuggestedGrade4);
        if(remaining.Length==0 || p.TotalGpaCredits<=0 || p.CompletedCredits+remaining.Sum(x=>x.Credits)!=p.TotalGpaCredits ||
            points<p.EffectiveTargetGpa*p.TotalGpaCredits || points/p.TotalGpaCredits!=p.PredictedGpa) return null;
        // Compare effort only for identical inputs, including candidate pool and cost policy.
        p.CostHash=Hash(new {costBasis,p.SourceHash,p.WeightSource,p.MinimumGrade,p.Track,
            policy=config.GetSection("GradeOptimization").Get<OptimizationPolicy>(),
            retake=config.GetSection("GradeImprovement").Get<RetakePolicy>(),
            rows=p.Details.Select(x=>new{x.CourseId,x.SimulationCourseId,x.StudentCourseId,x.Credits,
                x.AffinityScore,x.ExpectedGrade,x.EffortCost,x.MinimumGrade,x.IsImprovement})});
        cache.Set((p.StudentId,p.RequestId),new Pending(p.SourceHash,p.CostHash,JsonSerializer.SerializeToUtf8Bytes(p)),
            TimeSpan.FromMinutes(15));
        return new(p.RequestId,p.CurrentGpa,p.TargetGpa,p.PredictedGpa,p.TotalGpaCredits,remaining.Length,
            remaining.Count(x=>x.IsLocked),p.Details.Count-remaining.Length,p.ImprovementStrategy??p.ScenarioType);
    }

    private IQueryable<OptimizationPlan> Mine(string student)=>db.OptimizationPlans.Where(x=>x.StudentId==student);
    private IQueryable<OptimizationPlan> Full(string student)=>Mine(student).AsSplitQuery().Include(x=>x.Details.OrderBy(c=>c.Position));
    private static NotFoundException Missing()=>new("Không tìm thấy kế hoạch.");
    public async Task<OptimizationPlan> Get(string student,long id,CancellationToken ct)=>
        await Full(student).AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct)??throw Missing();

    public async Task<object> List(string student,CancellationToken ct)=>await Mine(student).OrderByDescending(x=>x.IsActive)
        .ThenByDescending(x=>x.UpdatedAt).Select(x=>new{x.Id,x.Name,x.Description,x.CreatedAt,x.TargetGpa,x.PredictedGpa,
            x.ScenarioType,x.ImprovementStrategy,x.IsActive,x.IsArchived,x.RowVersion,
            Improvements=x.Details.Count(c=>c.IsImprovement)}).ToListAsync(ct);

    // Serialize writes per student, including the interval between clearing and setting the filtered unique key.
    private async Task Lock(string student,CancellationToken ct)
    {
        var key="gpa-plan-"+student;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @result int;
            EXEC @result=sys.sp_getapplock @Resource={key}, @LockMode='Exclusive', @LockOwner='Transaction';
            IF @result<0 THROW 50001, 'Plan lock failed', 1;
            """,ct);
    }

    private Task ClearActive(string student,CancellationToken ct)=>Mine(student).Where(x=>x.IsActive)
        .ExecuteUpdateAsync(u=>u.SetProperty(x=>x.IsActive,false).SetProperty(x=>x.UpdatedAt,DateTimeOffset.UtcNow),ct);

    public async Task<OptimizationPlan> Save(string student,NewPlan request,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        await Lock(student,ct);
        var existing=await Mine(student).Where(x=>x.RequestId==request.Ticket).Select(x=>(long?)x.Id).SingleOrDefaultAsync(ct);
        if(existing.HasValue) return await Get(student,existing.Value,ct);
        var plan=Preview(student,request.Ticket);
        if(plan.SourceHash!=await Fingerprint(student,ct))
            throw new ConflictException("Dữ liệu học tập, chương trình hoặc trọng số kỹ năng đã thay đổi. Hãy tạo lại kế hoạch và kiểm tra trước khi lưu.");
        plan.StudentId=student;
        plan.RequestId=request.Ticket;
        plan.Name=request.Name.Trim();
        plan.Description=request.Description?.Trim()??"";
        plan.IsActive=request.Activate;
        if(plan.IsActive) await ClearActive(student,ct);
        plan.CreatedAt=plan.UpdatedAt=DateTimeOffset.UtcNow;
        db.Add(plan);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return plan;
    }

    public async Task<OptimizationPlan> Change(string student,long id,string version,string action,EditPlan? edit,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await Lock(student,ct);
        var plan=await Full(student).SingleOrDefaultAsync(x=>x.Id==id,ct)??throw Missing();
        if(Convert.ToBase64String(plan.RowVersion)!=version) throw new ConflictException("Kế hoạch đã thay đổi. Hãy tải lại danh sách.");
        switch(action)
        {
            case "edit":
                plan.Name=edit!.Name.Trim();
                plan.Description=edit.Description?.Trim()??"";
                break;
            case "duplicate":
                db.ChangeTracker.Clear();
                plan.Id=0;
                plan.RowVersion=[];
                plan.RequestId=Guid.NewGuid();
                plan.Name="Bản sao "+plan.Name[..Math.Min(112,plan.Name.Length)];
                plan.CreatedAt=DateTimeOffset.UtcNow;
                plan.IsActive=plan.IsArchived=false;
                foreach(var row in plan.Details) {row.Id=0;row.OptimizationPlanId=0;}
                db.Add(plan);
                break;
            case "activate":
                if(!plan.IsActive) await ClearActive(student,ct);
                plan.IsActive=true;
                plan.IsArchived=false;
                break;
            case "archive":
                plan.IsActive=false;
                plan.IsArchived=true;
                break;
            default: throw Missing();
        }
        plan.UpdatedAt=DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return plan;
    }

    public async Task<object> Compare(string student,long[] ids,CancellationToken ct)
    {
        if(ids.Distinct().Count()!=ids.Length) throw new BusinessRuleException("Hãy chọn các kế hoạch khác nhau.");
        var rows=await Mine(student).AsNoTracking().Where(x=>ids.Contains(x.Id)).ToListAsync(ct);
        if(rows.Count!=ids.Length) throw Missing();
        // Only authorized plans reach this query. Sort the bounded set in memory, avoiding
        // SQL Server memory grants for an ordered join of wide snapshot rows.
        var details=await db.OptimizationPlanDetails.AsNoTracking()
            .Where(x=>ids.Contains(x.OptimizationPlanId)).ToListAsync(ct);
        foreach(var p in rows)
            p.Details=details.Where(c=>c.OptimizationPlanId==p.Id).OrderBy(c=>c.Position).ToList();
        var sameScope=rows.Select(p=>Hash(new {p.TotalGpaCredits,p.CompletedCredits,p.KnownWeightedPoints,p.Track,
            courses=p.Details.Select(c=>new{c.CourseId,c.SimulationCourseId,c.Credits,c.IsImprovement,c.CourseNameSnapshot})
                .OrderBy(c=>c.CourseId).ThenBy(c=>c.SimulationCourseId).ThenBy(c=>c.CourseNameSnapshot)})).Distinct().Count()==1;
        var sameSource=rows.Select(x=>x.WeightSource).Distinct().Count()==1;
        var compareEffort=sameScope && sameSource && rows.All(x=>x.EstimatedEffort!=null && x.CostHash==rows[0].CostHash);
        return new {plans=rows.OrderBy(x=>Array.IndexOf(ids,x.Id)),sameScope,sameSource,compareEffort};
    }

    public async Task<object> Restore(string student,long id,CancellationToken ct)
    {
        var plan=await Get(student,id,ct);
        return new {plan,sourceChanged=plan.SourceHash!=await Fingerprint(student,ct)};
    }

    public static string Classify(OptimizationPlanDetail c,GpaCourseResult? r)
    {
        if(c.CourseId==null || r is {IsOfficial:false}) return "NEEDS_REVIEW";
        if(r==null) return c.IsImprovement || c.ReplacedGrade!=null?"NEEDS_REVIEW":"NOT_STARTED";
        if(r.CourseId!=c.CourseId || r.Credits!=c.Credits || !r.IncludeInGpa || r.WaitingForExam) return "NEEDS_REVIEW";
        if(c.IsImprovement || c.ReplacedGrade!=null)
        {
            if(c.StudentCourseId==null) return "NEEDS_REVIEW";
            if(r.StudentCourseId==c.StudentCourseId)
                return r.Grade4==(c.ReplacedGrade??c.OriginalGrade4)?"NOT_STARTED":"NEEDS_REVIEW";
            // GpaService selects the latest official attempt by semester. IDs do not encode chronology.
            if(r.Attempts<2) return "NEEDS_REVIEW";
        }
        if(r.Grade4==null) return r.Status=="PENDING"?"NOT_STARTED":"NEEDS_REVIEW";
        return r.Grade4==c.SuggestedGrade4?"ACHIEVED":r.Grade4>c.SuggestedGrade4?"EXCEEDED":"BELOW_TARGET";
    }

    public async Task<object> Progress(string student,long id,CancellationToken ct)
    {
        var plan=await Get(student,id,ct);
        var official=await grades.GetDashboardAsync(student,new(){OfficialOnly=true},ct);
        var lookup=official.Courses.Where(x=>x.CourseId!=null).ToLookup(x=>x.CourseId);
        var items=plan.Details.Select(c=>{
            var matches=lookup[c.CourseId].ToArray();
            var r=matches.FirstOrDefault();
            var status=matches.Length>1?"NEEDS_REVIEW":Classify(c,r);
            bool done=status is "ACHIEVED" or "EXCEEDED" or "BELOW_TARGET";
            return new {c.Position,c.CourseNameSnapshot,c.Credits,c.SuggestedGrade4,status,done,actual=done?r!.Grade4:null};
        }).ToArray();
        var completed=items.Where(x=>x.done).ToArray();
        var counted=official.Courses.Where(c=>c.IncludeInGpa && c.Grade4.HasValue && c.Credits>0).ToArray();
        decimal points=counted.Sum(c=>c.Credits!.Value*c.Grade4!.Value);
        int credits=counted.Sum(c=>c.Credits!.Value);
        decimal? actualGpa=credits>0?points/credits:null;
        foreach(var x in items.Where(x=>!x.done))
        {
            var c=plan.Details[x.Position];
            var old=c.ReplacedGrade??(c.IsImprovement?c.OriginalGrade4:null);
            points+=(x.SuggestedGrade4-(old??0))*x.Credits;
            if(old==null) credits+=x.Credits;
        }
        decimal? projected=counted.Sum(c=>c.Credits)==official.Summary.GpaCredits && credits==plan.TotalGpaCredits && items.All(x=>x.status!="NEEDS_REVIEW")?points/credits:null;
        return new {items,completed=completed.Length,achieved=completed.Count(x=>x.status!="BELOW_TARGET"),
            below=completed.Count(x=>x.status=="BELOW_TARGET"),completedCredits=completed.Sum(x=>x.Credits),
            actualGpa,projected,difference=projected-plan.TargetGpa,sourceChanged=plan.SourceHash!=await Fingerprint(student,ct)};
    }
}
