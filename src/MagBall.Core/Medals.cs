namespace MagBall.Core;

public enum Medal { None, Bronze, Silver, Gold }

/// <summary>The slowest time that still earns each medal, in hundredths of a second like every time the player sees.</summary>
public sealed record Medals(int Bronze, int Silver, int Gold)
{
    public Medal Earned(int? time) =>
        time <= Gold ? Medal.Gold :
        time <= Silver ? Medal.Silver :
        time <= Bronze ? Medal.Bronze : Medal.None;

    /// <summary>The medal to aim for after this best time, or null if there is none left.</summary>
    public (Medal Medal, int Time)? Next(int? best) => Earned(best) switch
    {
        Medal.None => (Medal.Bronze, Bronze),
        Medal.Bronze => (Medal.Silver, Silver),
        Medal.Silver => (Medal.Gold, Gold),
        _ => null,
    };
}
