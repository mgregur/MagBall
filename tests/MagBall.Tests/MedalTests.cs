using System.Numerics;
using MagBall.Core;

namespace MagBall.Tests;

public class MedalTests
{
    private static readonly Medals Times = new(1000, 800, 500);

    [Theory]
    [InlineData(1001, Medal.None)]
    [InlineData(1000, Medal.Bronze)]
    [InlineData(501, Medal.Silver)]
    [InlineData(500, Medal.Gold)]
    [InlineData(null, Medal.None)]
    public void Reaching_the_time_exactly_earns_the_medal(int? time, Medal expected) => Assert.Equal(expected, Times.Earned(time));

    [Fact]
    public void Next_medal_is_the_one_after_the_best_time()
    {
        Assert.Equal((Medal.Bronze, 1000), Times.Next(null));
        Assert.Equal((Medal.Gold, 500), Times.Next(501));
        Assert.Null(Times.Next(500));
    }

    [Theory]
    [InlineData(600, 500)]
    [InlineData(605, 504)] // 5.0417 s
    [InlineData(599, 499)] // 4.9917 s
    public void Time_is_cut_off_to_whole_hundredths(int steps, int expected)
    {
        var world = new World(new Level(new(4, 0), default, new(15, 9), [Vector2.Zero]), new Tuning());
        world.TryAttach(Vector2.Zero);
        for (int i = 0; i < steps; i++) world.Step();
        Assert.Equal(expected, world.Hundredths);
    }
}
