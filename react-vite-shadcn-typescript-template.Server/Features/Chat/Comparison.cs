using System.Globalization;

namespace Gymbert;

public record Set(decimal? Kg, int? Reps, string Type = "normal");
public record Lift(string Template, string Name, Set[] Sets);
public record Workout(string Id, string Title, DateTimeOffset Start, Lift[] Lifts);
public record Stats(int Sets, int Reps, decimal? Kg, int TopReps, decimal? Estimate, decimal? Volume);
public record Comparison(string Name, Stats Current, Stats? Previous, string? Record, DateTimeOffset? PreviousDate, string? Evidence);
public record Card(string Title, DateTimeOffset Date, Comparison[] Exercises);

public static class Analysis
{
    static Set[] Work(Workout workout, string template) => workout.Lifts
        .Where(l => l.Template == template).SelectMany(l => l.Sets)
        .Where(s => s.Type is "normal" or "failure" or "dropset" && s.Reps > 0 && s.Kg is null or >= 0)
        .ToArray();

    static Stats? Measure(Set[] sets)
    {
        if (sets.Length == 0) return null;
        var top = sets.OrderByDescending(s => s.Kg ?? 0).ThenByDescending(s => s.Reps).First();
        var loaded = sets.All(s => s.Kg > 0);
        // Mixed assisted/bodyweight and loaded sets are ambiguous without a known body mass.
        if (!loaded && sets.Any(s => s.Kg > 0)) return null;
        var estimate = loaded ? sets.Where(s => s.Reps <= 10)
            .Max(s => s.Reps == 1 ? s.Kg : s.Kg * (1 + s.Reps / 30m)) : null;
        return new(sets.Length, sets.Sum(s => s.Reps!.Value), loaded ? top.Kg : null, top.Reps!.Value,
            estimate.HasValue ? decimal.Round(estimate.Value, 1) : null,
            loaded ? sets.Sum(s => s.Kg * s.Reps) : null);
    }

    public static Card Compare(Workout now, IEnumerable<Workout> history)
    {
        var past = history.Where(w => w.Id != now.Id && w.Start < now.Start).OrderByDescending(w => w.Start).ToArray();
        List<Comparison> results = [];
        foreach (var lift in now.Lifts.DistinctBy(l => l.Template))
        {
            if (string.IsNullOrWhiteSpace(lift.Template)) continue;
            var sets = Work(now, lift.Template);
            var current = Measure(sets);
            if (current == null) continue;
            var previous = past.Select(w => (w.Start, Sets: Work(w, lift.Template)))
                .Select(w => (w.Start, w.Sets, Stats: Measure(w.Sets)))
                .Where(w => w.Stats != null && w.Stats.Kg.HasValue == current.Kg.HasValue).ToArray();
            string? record = null;
            string? evidence = null;
            if (previous.Length > 0)
            {
                var best = previous.Max(p => p.Stats!.Kg);
                var sameLoad = previous.SelectMany(p => p.Sets).Where(s => (s.Kg ?? 0) == (current.Kg ?? 0)).ToArray();
                var maxReps = sameLoad.Max(s => s.Reps);
                var maxVolume = previous.Max(p => p.Stats!.Volume);
                if (current.Kg > best)
                    (record, evidence) = ("Weight PR", $"Previous heaviest set was {Number(best)} kg. This one was {Number(current.Kg)} kg.");
                else if (current.TopReps > maxReps)
                    (record, evidence) = ("Rep PR", $"Best at this load went from {maxReps} to {current.TopReps} reps.");
                else if (current.Volume > maxVolume)
                    (record, evidence) = ("Volume PR", $"Best session volume went from {Number(maxVolume)} to {Number(current.Volume)} kg.");
            }
            results.Add(new(lift.Name, current, previous.FirstOrDefault().Stats, record,
                previous.Length == 0 ? null : previous[0].Start, evidence));
        }
        return new(now.Title, now.Start, results.ToArray());
    }

    static string Number(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture) ?? "–";
    public static string Top(Stats s) => s.Kg.HasValue ? $"{Number(s.Kg)} kg × {s.TopReps}" : $"{s.TopReps} reps";
    public static string[] Facts(Card card) => card.Exercises
        .OrderByDescending(e => e.Record != null)
        .ThenByDescending(e => e.Current.Volume > e.Previous?.Volume)
        .Select(e =>
        {
            var name = e.Name.Length > 120 ? e.Name[..120] : e.Name;
            var current = e.Current;
            var previous = e.Previous;
            string Metrics(Stats stats) => $"{Top(stats)}; {stats.Sets} sets, {stats.Reps} total reps"
                + (stats.Volume.HasValue ? $"; volume {Number(stats.Volume)} kg" : "")
                + (stats.Estimate.HasValue ? $"; estimated 1RM {Number(stats.Estimate)} kg" : "");
            var fact = $"{name}: {Metrics(current)}.";
            if (previous == null) return fact + " First comparable session.";
            fact += $" Previous: {Metrics(previous)}.";
            if (current.Volume.HasValue && previous.Volume.HasValue)
                fact += $" Volume change: {Number(current.Volume - previous.Volume)} kg.";
            return fact + (e.Record == null ? " No new record in available history." : $" {e.Record}. {e.Evidence}");
        }).ToArray();
}
