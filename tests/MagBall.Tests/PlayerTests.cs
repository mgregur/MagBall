using MagBall.Core;
using Xunit.Abstractions;

namespace MagBall.Tests;

public class PlayerTests(ITestOutputHelper output)
{
    /// <summary>
    /// The solver never slips, so a level can pass every other test and still be too hard for a person. Someone who
    /// knows the way and misses each moment by about 0.04 s must get to the exit at least every third try.
    /// </summary>
    [Theory]
    [MemberData(nameof(LevelTests.Ids), MemberType = typeof(LevelTests))]
    public void Level_forgives_imprecise_timing(string id)
    {
        Level level = LevelTests.Levels.Single(l => l.Id == id).Level;
        double chance = Player.BestChance(level);
        output.WriteLine($"{id}: {chance:0%}");
        Assert.True(chance >= 0.33, $"Only {chance:0%} of the tries reach the exit.");
    }

    /// <summary>
    /// Coins may be hard, but not a matter of luck. The solver collects them all with perfect timing, which says little
    /// about a coin that is just off the way everyone flies.
    /// </summary>
    [Theory]
    [MemberData(nameof(LevelTests.Ids), MemberType = typeof(LevelTests))]
    public void Every_coin_can_be_collected_with_imprecise_timing(string id)
    {
        Level level = LevelTests.Levels.Single(l => l.Id == id).Level;
        for (int i = 0; i < level.Coins.Count; i++)
        {
            double chance = Player.BestChance(level, coin: i);
            output.WriteLine($"{id}: coin at {level.Coins[i]} {chance:0%}");
            Assert.True(chance >= 0.15, $"Only {chance:0%} of the tries reach the exit with the coin at {level.Coins[i]}.");
        }
    }

    /// <summary>
    /// A level that introduces a repeller, a well or a portal has to be about it. If ordinary anchors are enough, a
    /// player gets through without noticing the new thing, or wonders what it is for.
    /// </summary>
    [Theory]
    [InlineData("w2-01-push-off")]
    [InlineData("w2-02-bank-shot")]
    [InlineData("w2-03-slingshot")]
    [InlineData("w2-04-brake")]
    [InlineData("w2-08-blast-door")]
    [InlineData("w3-03-whiplash")]
    [InlineData("w3-04-doorway")]
    [InlineData("w3-05-same-speed")]
    [InlineData("w3-07-wrong-door")]
    public void Level_needs_the_thing_it_is_about(string id)
    {
        Level level = LevelTests.Levels.Single(l => l.Id == id).Level;
        double chance = Player.BestChance(level with { Anchors = [.. level.Anchors.Where(a => !a.Repels)], Wells = [], Portals = [] });
        Assert.True(chance <= 0.02, $"{chance:0%} of the tries reach the exit without it.");
    }
}
