namespace Gymbert;

public static class Fixtures
{
    public static readonly string[] Scenarios = ["Push day", "More volume", "Rep record", "First lift", "Steady sets"];
    public static Card Run(int index)
    {
        var today = DateTimeOffset.UtcNow;
        Lift Bench(decimal kg, int reps) => new("bench", "Bench Press", [new(20, 8, "warmup"), new(kg, reps), new(kg, reps), new(kg, reps)]);
        Lift Row(int reps) => new("row", "Cable Row", [new(60, reps), new(60, reps)]);
        Lift Press() => new("ohp", "Overhead Press", [new(40, 8), new(40, 7), new(40, 6)]);
        Workout[] history = [
            new("older", "Upper", today.AddDays(-14), [Bench(80, 4), Row(10), Press()]),
            new("last", "Upper", today.AddDays(-7), [Bench(80, 5), Row(9), Press()]),
            new("other", "Legs", today.AddDays(-2), [new("squat", "Squat", [new(120, 5)])])
        ];
        Lift[] lifts = index switch
        {
            0 => [Bench(85, 5), Press()],
            1 => [Bench(70, 9)],
            2 => [Row(12)],
            3 => [new("chin", "Chin Up", [new(null, 7), new(null, 6)])],
            _ => [Press()]
        };
        return Analysis.Compare(new("sample", Scenarios[index], today, lifts), history);
    }
}
