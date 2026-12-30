#:property PublishAot=false
#:project ../tests/MagBall.Tests/MagBall.Tests.csproj
// Lets the solver look for the fastest run of every level and suggests medal times from it.
//   dotnet run -c Release tools/medals.cs [part of a level's file name]
// People aren't solvers: typical best times of the first real player were three times as long as the solver's, which these
// factors are based on. Change the times in the level files where that doesn't fit.

using System.Globalization;
using MagBall.Core;
using MagBall.Tests;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
foreach (LevelEntry entry in LevelFile.LoadFolder("levels").Where(l => l.Id.Contains(args.ElementAtOrDefault(0) ?? "")))
{
    if (Solver.FindFastest(entry.Level) is not { } fastest)
    {
        Console.WriteLine($"{entry.Id,-22} no way to the exit found");
        continue;
    }
    string now = entry.Level.Medals is { } m ? string.Join(", ", new[] { m.Bronze, m.Silver, m.Gold }.Select(Seconds)) : "none";
    string suggested = string.Join(", ", new[] { 4.8, 3.12, 2.04 }.Select(factor => Seconds(RoundUp(fastest * factor))));
    Console.WriteLine($"{entry.Id,-22} solver {Seconds(fastest)}   \"medals\": [{suggested}]   now: {now}");
}

// To the next 0.05 s.
static int RoundUp(double hundredths) => (int)Math.Ceiling(hundredths / 5 - 0.001) * 5;

static string Seconds(int hundredths) => (hundredths / 100.0).ToString("0.00");
