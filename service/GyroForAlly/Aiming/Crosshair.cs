namespace GyroForAlly.Aiming;

enum CrosshairShape
{
    None,
    Dot,
    Circle,
    CircleDot,
    Cross,
    CrossDot,
}

/// <summary>A sign in the middle of the screen, where Lara will aim. The panel draws it; the service only knows when. Lengths are in pixels of Steam's own screen.</summary>
sealed record Crosshair
{
    public CrosshairShape Shape { get; init; }

    /// <summary>Red, green and blue, as in FFFFFF.</summary>
    public string Color { get; init; } = "FFFFFF";
    public float Size { get; init; } = 16;
    public float Thickness { get; init; } = 2;

    /// <summary>From the middle to where the lines of a cross begin.</summary>
    public float Gap { get; init; } = 4;

    /// <summary>In percent.</summary>
    public float Opacity { get; init; } = 80;

    /// <summary>A dark edge, to see it on snow.</summary>
    public bool Outline { get; init; } = true;

    /// <summary>The game has its own while Lara aims.</summary>
    public bool WhileAiming { get; init; }

    /// <summary>The camera moves to the side when Lara starts to aim. This turns it, so that what was under the crosshair still is.</summary>
    public bool KeepTarget { get; init; } = true;
}
