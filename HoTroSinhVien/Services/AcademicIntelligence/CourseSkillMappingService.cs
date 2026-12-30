using HoTroSinhVien.Data.Configurations;
using System.Data;
using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic.FileIO;

namespace HoTroSinhVien.Services.AcademicIntelligence;

public record SkillWeight(int SkillId, decimal Weight, string Source, bool IsVerified);
public record SkillMatrixUpdate(SkillWeight[] Previous, SkillWeight[] Weights);

public class CourseSkillMappingService(AppDbContext db, TimeProvider clock)
{
    private static readonly Lazy<IReadOnlyList<Proposal>> Proposals = new(ReadProposals);

    public static async Task<(Skill[] Skills, Dictionary<int, List<SkillWeight>> Matrix)> LoadAsync(
        AppDbContext db, int[] ids, CancellationToken token)
    {
        // Enable the read-only preview before the migration is deployed.
        var deployed = (await db.Database.GetAppliedMigrationsAsync(token)).Contains("20261215105327_AddAcademicSkills");
        var skills = deployed ? await db.Skills.AsNoTracking().ToArrayAsync(token) : SkillConfiguration.InitialSkills();
        var matrix = new Dictionary<int, List<SkillWeight>>();
        if (deployed && ids.Length > 0)
        {
            var entries = await db.CourseSkillWeights.AsNoTracking().Where(w => ids.Contains(w.CourseId)).ToListAsync(token);
            matrix = entries.GroupBy(w => w.CourseId).ToDictionary(g => g.Key,
                g => g.Select(w => new SkillWeight(w.SkillId, w.Weight, w.Source, w.IsVerified)).ToList());
        }
        var byCode = skills.ToDictionary(s => s.SkillCode);
        var catalog = await db.Courses.AsNoTracking().Where(c => ids.Contains(c.CourseId))
            .ToDictionaryAsync(c => c.CourseId, token);
        foreach (var group in Proposals.Value.Where(p => ids.Contains(p.CourseId)).GroupBy(p => p.CourseId))
        {
            if (matrix.ContainsKey(group.Key)) continue;
            if (!catalog.TryGetValue(group.Key, out var course)) continue;
            if (group.Any(p => p.Name != course.Name || p.Code != (course.Code ?? "") ||
                p.Credits != course.Credits || !byCode.ContainsKey(p.SkillCode))) continue;
            matrix.Add(group.Key, group.Select(p => new SkillWeight(byCode[p.SkillCode].SkillId, p.Weight, p.Source, false)).ToList());
        }

        return (skills, matrix);
    }

    public static bool Valid(IReadOnlyList<SkillWeight> rows) =>
        rows.Count > 0 && rows.All(r => r != null) && rows.Select(r => r.IsVerified).Distinct().Count() == 1 && rows.Select(r => r.SkillId).Distinct().Count() == rows.Count &&
        rows.All(r => r.Weight is > 0 and <= 1 && decimal.Round(r.Weight, 6) == r.Weight &&
            !string.IsNullOrWhiteSpace(r.Source) && r.Source.Length <= 250) &&
        rows.Sum(r => r.Weight) == 1m;

    public async Task<object> GetAsync(int courseId, CancellationToken token)
    {
        if (!await db.Courses.AnyAsync(c => c.CourseId == courseId, token))
            throw new NotFoundException("Không tìm thấy môn học.");
        var (skills, matrix) = await LoadAsync(db, [courseId], token);
        return new {
            Skills = skills.OrderBy(s => s.DisplayOrder).Select(s => new { s.SkillId, s.SkillName, s.IsActive }),
            Weights = matrix.GetValueOrDefault(courseId, [])
        };
    }

    public async Task ReplaceAsync(int courseId, SkillMatrixUpdate update, CancellationToken token)
    {
        var rows = update.Weights;
        if (!Valid(rows)) throw new BusinessRuleException("Trọng số phải dương, không trùng kỹ năng và có tổng bằng 1.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var (_, matrix) = await LoadAsync(db, [courseId], token);
        if (!matrix.GetValueOrDefault(courseId, []).OrderBy(w => w.SkillId)
                .SequenceEqual(update.Previous.OrderBy(w => w?.SkillId)))
            throw new ConflictException("Trọng số đã thay đổi. Hãy mở lại môn trước khi lưu.");
        var ids = rows.Select(w => w.SkillId).ToArray();
        if (!await db.Courses.AnyAsync(c => c.CourseId == courseId, token) ||
            await db.Skills.CountAsync(s => ids.Contains(s.SkillId) && s.IsActive, token) != ids.Length)
            throw new BusinessRuleException("Môn hoặc kỹ năng không hợp lệ.");

        var current = await db.CourseSkillWeights.Where(w => w.CourseId == courseId).ToDictionaryAsync(w => w.SkillId, token);
        var now = clock.GetVietnamNow();
        foreach (var w in rows)
        {
            if (!current.Remove(w.SkillId, out var entity))
            {
                entity = new CourseSkillWeight { CourseId = courseId, SkillId = w.SkillId };
                db.CourseSkillWeights.Add(entity);
            }
            entity.Weight = w.Weight;
            entity.Source = w.Source.Trim();
            entity.IsVerified = w.IsVerified;
            entity.UpdatedAt = now;
        }
        db.CourseSkillWeights.RemoveRange(current.Values);
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
    }

    public record Proposal(int CourseId, string Code, string Name, int Credits, string SkillCode, decimal Weight, string Source);
    public static IReadOnlyList<Proposal> ReadProposals()
    {
        using var stream = typeof(CourseSkillMappingService).Assembly.GetManifestResourceStream("course-skills.csv")!;
        using var parser = new TextFieldParser(stream);
        parser.SetDelimiters(",");
        parser.ReadFields();
        var proposals = new List<Proposal>();
        while (!parser.EndOfData)
        {
            var fields = parser.ReadFields()!;
            proposals.Add(new(int.Parse(fields[0]), fields[1], fields[2], int.Parse(fields[3]), fields[4],
                decimal.Parse(fields[5], System.Globalization.CultureInfo.InvariantCulture), fields[6]));
        }
        return proposals;
    }
}
