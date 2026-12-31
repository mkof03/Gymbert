using Gymbert;
using Xunit;

public class AnalysisTests
{
    [Fact]
    public void UsesPreviousMatchingTemplateAndExcludesWarmups()
    {
        var card = Fixtures.Run(0);
        var bench = card.Exercises[0];
        Assert.Equal("Weight PR", bench.Record);
        Assert.Equal(1200m, bench.Previous!.Volume);
        Assert.Equal(1275m, bench.Current.Volume);
        Assert.Equal(99.2m, bench.Current.Estimate);
        Assert.Equal(15, bench.Current.Reps);
        Assert.Equal(3, bench.Current.Sets);
        Assert.Null(card.Exercises[1].Record);
    }

    [Fact]
    public void LighterAndHigherVolumeGetsCredit()
    {
        var card = Fixtures.Run(1);
        Assert.Equal("Volume PR", card.Exercises.Single().Record);
        Assert.Contains("Volume change: 690 kg", Analysis.Facts(card).Single());
        Assert.Equal("Rep PR", Fixtures.Run(2).Exercises.Single().Record);
        Assert.Null(Fixtures.Run(3).Exercises.Single().Previous);
        Assert.Null(Fixtures.Run(4).Exercises.Single().Record);
    }

    [Fact]
    public void AReboundIsNotARecordAndFutureAndDuplicateSessionsDoNotCount()
    {
        Workout Sample(string id, int day, decimal load, string template = "A") => new(id, "Lift",
            DateTimeOffset.UnixEpoch.AddDays(day), [new(template, "Same name", [new(load, 5)])]);
        var result = Analysis.Compare(Sample("now", 0, 90), [Sample("best",-4,100), Sample("prev",-3,80),
            Sample("now",-2,200), Sample("future",1,130), Sample("other",-1,50,"B")]).Exercises.Single();
        Assert.Null(result.Record);
        Assert.Equal(80m, result.Previous!.Kg);
    }

    [Fact]
    public void HighRepAndBodyweightSetsDoNotInventMaxes()
    {
        Assert.Null(Fixtures.Run(2).Exercises.Single().Current.Estimate);
        var current = Fixtures.Run(3).Exercises.Single().Current;
        Assert.Null(current.Estimate);
        Assert.Null(current.Volume);
    }

    [Fact]
    public void ExplanationsUseHistoricalBestAndAvoidMadeUpEstimates()
    {
        Assert.Contains("80 kg", Analysis.Facts(Fixtures.Run(0))[0]);
        Assert.Contains("10 to 12", Analysis.Facts(Fixtures.Run(2))[0]);
        Assert.DoesNotContain("estimated 1RM", Analysis.Facts(Fixtures.Run(2))[0].Split(" Previous:")[0]);
        Assert.Contains("13 total reps", Analysis.Facts(Fixtures.Run(3))[0]);
    }

    [Fact]
    public async Task PausedWorkoutDoesNotGenerateMessages()
    {
        var user = new Account { Id = "demo:a", Paused = true };
        Assert.Null(await new Conversation(null!, null!, null!).Workout(user, Fixtures.Run(0)));
        Assert.Empty(user.Entries);
    }
}


