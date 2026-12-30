using Google.OrTools.Sat;

namespace HoTroSinhVien.Tests.GradeOptimization;

public class NativeSolverTests
{
    [Fact]
    public void NativeRuntimeSolvesABinaryModel()
    {
        var model = new CpModel();
        var choice = model.NewBoolVar("choice");
        model.Maximize(choice);
        var solver = new CpSolver();
        Assert.Equal(CpSolverStatus.Optimal, solver.Solve(model));
        Assert.Equal(1L, solver.Value(choice));
    }
}
