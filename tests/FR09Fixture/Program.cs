using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.GradeOptimization;
using HoTroSinhVien.Services.Grades;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

// Local integration fixture only. Never inherit the web project's default connection.
using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(@"Server=.\SQLEXPRESS;Database=HoTroSinhVien_SkillTest_1797332037387;Integrated Security=true;TrustServerCertificate=true").Options);
if (db.Database.GetDbConnection().Database != "HoTroSinhVien_SkillTest_1797332037387") throw new InvalidOperationException("Sai database thử nghiệm.");
var password = Environment.GetEnvironmentVariable("FR09_TEST_PASS");
if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
    throw new InvalidOperationException("Đặt FR09_TEST_PASS cho hồ sơ kiểm thử trước khi chạy.");
var fr12 = args.Contains("--fr12");
if (fr12 && args.Contains("--fr13"))
{
    if (!(await db.Database.GetAppliedMigrationsAsync()).Contains("20261216075042_AddOptimizationPlans"))
        throw new InvalidOperationException("Database thử chưa có migration AddOptimizationPlans.");
    if (!await db.Semesters.AnyAsync())
    {
        db.Semesters.Add(new Semester { Name="2025_2026_1", StartDate=new(2025,9,1), EndDate=new(2025,12,28) });
        await db.SaveChangesAsync();
    }
}
var scenarios = args.Contains("--fr10");
var prefix = fr12 ? "FR12" : scenarios ? "FR10" : "FR09";
var sizes = fr12 ? new[] { 15, 5, 10, 20, 40 } : new[] { 16, 80 };
if (fr12 && args.Contains("--fr13")) sizes = [15, 5];
foreach (var size in sizes)
{
    var previous = fr12 ? size : 16;
    var remaining = fr12 ? (size == 15 ? 16 : size*2) : size;
    var student = fr12 ? $"CT0898{size:D2}" : scenarios ? (size == 16 ? "CT089994" : "CT089995") : (size == 16 ? "CT089992" : "CT089993");
    var u = await db.Users.SingleOrDefaultAsync(x => x.UserId == student);
    if (u == null)
    {
        using var tx = await db.Database.BeginTransactionAsync();
        var program = new TrainingProgram { Name = prefix + " TEST " + size, CreatedAt = DateTime.Now, UpdatedAt = DateTime.Now };
        u = new User { UserId = student, Email = StudentAccountRules.SchoolEmailOf(student), FullName = prefix + " Test", StudentProfile = new StudentProfile { Program = program }, CreatedAt = DateTime.Now, UpdatedAt = DateTime.Now };
        u.PasswordHash = new PasswordHasher<User>().HashPassword(u, password);
        db.Users.Add(u);
        var semester = await db.Semesters.OrderBy(s => s.StartDate).FirstAsync();
        for (int i = 1; i <= previous + remaining; i++)
        {
            int j = i - previous;
            var credit = fr12 ? (size == 15 && (i == 1 || j == 1) ? 4 : size == 15 && j == 2 ? 2 : 3) : i == 16 ? 1 : size == 16 && j == 1 ? 4 : size == 16 && j == 2 ? 2 : 3;
            var course = new Course { Code = $"{(fr12 ? "R" : scenarios ? "S" : "T")}{size:D2}M{i:D3}", Name = $"{prefix} {size} Test {i:D3}", Credits = (byte)credit, CreatedAt = DateTime.Now, UpdatedAt = DateTime.Now };
            program.Courses.Add(new ProgramCourse { Course = course, SemesterNo = (byte)(i <= previous ? 1 : 2 + (j - 1) / 10), SortOrder = (short)i });
            if (i <= previous)
            {
                // 4 C + 3 C+ + 6 A + 9 B+ + 24 B = 46 credits and 141.5 points.
                var (mark, letter) = fr12 ? (size != 15 ? (7.2m,"B") : i switch
                {
                    1 => (5.6m,"C"), 2 => (6.5m,"C+"), <=4 => (8.6m,"A"), <=7 => (8m,"B+"), _ => (7.2m,"B")
                }) : i <= 2 ? (9.2m, "A+") : i <= 4 ? (5.6m, "C") : i >= 14 ? (8m, "B+") : (7.2m, "B");
                db.StudentCourses.Add(new StudentCourse { Student = u, Course = course, Semester = semester, ComponentScore1 = mark, ComponentScore2 = mark, FinalExamScore = mark, OfficialCourseScore = mark, OfficialLetterGrade = letter, CreatedAt = DateTime.Now, UpdatedAt = DateTime.Now });
            }
            await db.SaveChangesAsync();
            var skill = i <= 16 ? (i <= 2 ? 1 : i <= 4 ? 2 : 6) : (j % 3 == 0 ? 1 : j % 3 == 1 ? 2 : 6);
            // Keep the same 46 credits and GPA, but supply evidence for five skills.
            if (scenarios) skill = i <= 16 ? (i <= 2 ? 1 : i <= 4 ? 2 : i <= 7 ? 4 : i <= 10 ? 5 : 6)
                : new[] { 1, 2, 4, 5, 6 }[j % 5];
            if (fr12) skill = new[] {1,2,4,5,6}[i%5];
            if (j % 8 != 0 || j <= 0) db.CourseSkillWeights.Add(new CourseSkillWeight { CourseId = course.CourseId, SkillId = skill, Weight = 1, IsVerified = false, Source = prefix + "_TEST", UpdatedAt = DateTime.Now });
            await db.SaveChangesAsync();
        }
        tx.Commit();
    }
    if (u.FullName != prefix + " Test" || u.Role != UserRoles.Student) throw new InvalidOperationException("Không phải hồ sơ thử.");
    u.PasswordHash = new PasswordHasher<User>().HashPassword(u, password);
    await db.SaveChangesAsync();
    Console.WriteLine(prefix + " ready " + size);
}

if (fr12 && args.Contains("--check-weights"))
{
    const string student = "CT089815";
    using var cache = new MemoryCache(new MemoryCacheOptions());
    var plans = new OptimizationPlanService(db, cache, null!, new ConfigurationBuilder().Build());
    var before = await plans.Fingerprint(student, default);
    var ticket = plans.Prepare(new OptimizationPlan { StudentId=student, RequestId=Guid.NewGuid(),
        SourceHash=before, SolverStatus="OPTIMAL", TotalGpaCredits=3, PredictedGpa=4,
        Details=[new(){Credits=3,SuggestedGrade4=4}] },new{})!.Ticket;
    await using var tx = await db.Database.BeginTransactionAsync();
    var course = await db.Courses.SingleAsync(c => c.Code == "R15M001");
    var weight = await db.CourseSkillWeights.SingleAsync(w => w.CourseId == course.CourseId && w.Source == "FR12_TEST");
    weight.IsVerified = !weight.IsVerified;
    await db.SaveChangesAsync();
    if (before == await plans.Fingerprint(student, default))
        throw new InvalidOperationException("Không phát hiện thay đổi xác minh trọng số.");
    try
    {
        await plans.ForReport(student,new(Ticket:ticket),default);
        throw new InvalidOperationException("Báo cáo đã dùng trọng số cũ.");
    }
    catch (HoTroSinhVien.Exceptions.ConflictException) {}
    await tx.RollbackAsync();
    await plans.ForReport(student,new(Ticket:ticket),default);
    if (before != await plans.Fingerprint(student, default))
        throw new InvalidOperationException("Dấu nhận diện không khớp sau hoàn tác.");
    Console.WriteLine("FR12 weight fingerprint OK");
}

if (fr12 && args.Contains("--check-rollback"))
{
    const string student = "CT089815";
    using var cache = new MemoryCache(new MemoryCacheOptions());
    var plans = new OptimizationPlanService(db, cache, new GpaService(db), new ConfigurationBuilder().Build());
    var mine = db.OptimizationPlans.AsNoTracking().Where(p => p.StudentId == student);
    var active = await mine.SingleAsync(p => p.IsActive);
    var count = await mine.CountAsync();
    // Duplicate positions force the detail insert to fail after the active plan has been cleared.
    var broken = new OptimizationPlan { StudentId=student, RequestId=Guid.NewGuid(),
        SourceHash=await plans.Fingerprint(student, default), SolverStatus="OPTIMAL",
        TotalGpaCredits=6, PredictedGpa=4, Details=[
            new(){Position=0,Credits=3,SuggestedGrade4=4},new(){Position=0,Credits=3,SuggestedGrade4=4}] };
    var ticket = plans.Prepare(broken,new{})!.Ticket;
    try
    {
        await plans.Save(student,new(ticket,"Rollback",Activate:true),default);
        throw new InvalidOperationException("Đã lưu chi tiết trùng vị trí.");
    }
    catch (DbUpdateException e) when (e.InnerException is Microsoft.Data.SqlClient.SqlException {Number: 2601 or 2627}) {}
    db.ChangeTracker.Clear();
    if (await mine.CountAsync()!=count || !(await mine.SingleAsync(p=>p.IsActive)).RowVersion.SequenceEqual(active.RowVersion))
        throw new InvalidOperationException("Giao dịch lỗi làm thay đổi kế hoạch.");
    Console.WriteLine("FR12 rollback OK");

    var saved = await mine.Where(p=>p.Details.Any(c=>c.IsImprovement && c.CourseCodeSnapshot=="R15M001" &&
        c.SuggestedGrade4==4)).OrderByDescending(p=>p.Id).FirstAsync();
    await using var tx = await db.Database.BeginTransactionAsync();
    var course = await db.Courses.SingleAsync(c=>c.Code=="R15M001");
    var semester = await db.Semesters.OrderByDescending(s=>s.StartDate).FirstAsync();
    db.StudentCourses.Add(new StudentCourse { StudentId=student, Course=course, Semester=semester,
        OfficialCourseScore=9.2m, OfficialLetterGrade="A+", CreatedAt=DateTime.Now, UpdatedAt=DateTime.Now });
    await db.SaveChangesAsync();
    var progress = System.Text.Json.JsonSerializer.SerializeToElement(await plans.Progress(student,saved.Id,default));
    if (progress.GetProperty("completed").GetInt32()!=1 || progress.GetProperty("achieved").GetInt32()!=1 ||
        progress.GetProperty("completedCredits").GetInt32()!=4 || !progress.GetProperty("sourceChanged").GetBoolean() ||
        Math.Abs(progress.GetProperty("projected").GetDecimal()-saved.PredictedGpa)>0.00000001m)
        throw new InvalidOperationException("Tiến độ tính sai lần học cải thiện.");
    await tx.RollbackAsync();
    Console.WriteLine("FR12 official retake OK");
}

