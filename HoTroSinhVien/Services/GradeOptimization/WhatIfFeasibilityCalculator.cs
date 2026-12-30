using HoTroSinhVien.Dtos.GradeOptimization;

namespace HoTroSinhVien.Services.GradeOptimization;

public static class WhatIfFeasibilityCalculator
{
    // Theoretical bounds ignore fixed quotas. CP-SAT checks indivisible courses separately.
    public static WhatIfBounds Calculate(Problem p, decimal requested)
    {
        int locked = 0;
        decimal points = 0, low = 0, high = 0;
        for (int i = 0; i < p.Courses.Length; i++)
        {
            var c = p.Courses[i];
            int g = p.WhatIfLocks![i];
            if (g >= 0)
            {
                locked += c.Credits;
                points += c.Credits * p.Levels[g].Grade.GradePoint;
            }
            else
            {
                low += c.Credits * p.Levels.First(l => l.Grade.GradePoint >= c.Floor).Grade.GradePoint;
                high += c.Credits * p.Levels[^1].Grade.GradePoint;
            }
        }
        int free = p.Total - p.Known - locked;
        decimal required = p.Target*p.Total - p.Points - points;
        decimal max = (p.Points + points + high)/p.Total;
        return new(p.Known,p.Points,p.Total,locked,points,free,required,free == 0 ? null : required/free,
            max,(p.Points+points+low)/p.Total,p.Target,Math.Max(0,required-high),Math.Max(0,max-requested));
    }
}
