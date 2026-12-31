namespace GyroForAlly;

/// <summary>Buttons in the order of the four button bytes of a DSU packet.</summary>
[Flags]
enum Buttons : uint
{
    None = 0,
    View = 1 << 0,
    LeftStick = 1 << 1,
    RightStick = 1 << 2,
    Menu = 1 << 3,
    Up = 1 << 4,
    Right = 1 << 5,
    Down = 1 << 6,
    Left = 1 << 7,
    LeftTrigger = 1 << 8,
    RightTrigger = 1 << 9,
    LeftShoulder = 1 << 10,
    RightShoulder = 1 << 11,
    North = 1 << 12,
    East = 1 << 13,
    South = 1 << 14,
    West = 1 << 15,
    Home = 1 << 16,

    // NOTE: DSU has no back buttons. The mod reads these two bits of the unused touchpad byte.
    LeftBack = 1 << 25,
    RightBack = 1 << 26,
}

/// <summary>What is held, and how far the triggers are pulled (0 to 255).</summary>
readonly record struct Pad(Buttons Buttons, byte LeftTrigger = 0, byte RightTrigger = 0)
{
    /// <summary>A trigger counts as a held button from here on.</summary>
    public const int TriggerPulled = 76;
}

/// <summary>x points right, y up and z towards the player, as in SDL.</summary>
readonly record struct Axes(double X, double Y, double Z);

/// <summary>One reading: acceleration in g, turning in degrees per second.</summary>
readonly record struct Sample(ulong Microseconds, Axes Acceleration, Axes Turning);
