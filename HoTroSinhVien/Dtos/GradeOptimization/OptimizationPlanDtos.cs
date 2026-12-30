using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace HoTroSinhVien.Dtos.GradeOptimization;

public record SavePreview(Guid Ticket,decimal? CurrentGpa,decimal TargetGpa,decimal PredictedGpa,
    int TotalCredits,int Courses,int Locks,int Improvements,string Strategy);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record NewPlan(Guid Ticket,[Required,MaxLength(120)]string Name,[MaxLength(2000)]string? Description=null,bool Activate=false);
public record PreviewTicket(Guid Ticket);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record ReportRequest(long? PlanId=null,Guid? Ticket=null);
public record PlanVersion([Required] string RowVersion);
public record EditPlan([Required] string RowVersion,[Required,MaxLength(120)]string Name,[MaxLength(2000)]string? Description);
public record ComparePlans([Required,MinLength(2),MaxLength(3)]long[] Ids);
