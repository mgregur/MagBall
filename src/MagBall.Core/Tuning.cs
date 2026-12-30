namespace MagBall.Core;

/// <summary>Physics values that can be changed while the game runs.</summary>
public sealed class Tuning
{
    /// <summary>Radius of the ring around an anchor that the ball settles onto.</summary>
    public float OrbitRadius = 2.5f;

    /// <summary>Speed along the ring that the ball settles to.</summary>
    public float OrbitSpeed = 9f;

    /// <summary>Pull per unit of distance to the ring (k).</summary>
    public float Stiffness = 12f;

    /// <summary>How quickly the ball settles into the orbit (c). Low values wobble around the ring.</summary>
    public float Damping = 3f;

    /// <summary>Upper limit on the pull, so distant anchors don't yank the ball.</summary>
    public float MaxPull = 25f;

    /// <summary>How far from the ball an anchor can be and still be grabbed.</summary>
    public float Range = 8f;

    /// <summary>Speed that a repeller right next to the ball adds per second. It fades to nothing at the edge of the range.</summary>
    public float RepelPower = 30f;

    /// <summary>A repeller adds nothing once the ball moves away from it this fast.</summary>
    public float RepelTopSpeed = 16f;

    /// <summary>Speed gained per second while burning nitro.</summary>
    public float NitroPower = 16f;

    /// <summary>Nitro does not push the ball past this speed.</summary>
    public float NitroTopSpeed = 22f;
}
