using System.Buffers.Binary;

namespace GyroForAlly.Controllers;

/// <summary>One event as the kernel writes it.</summary>
readonly ref struct InputEvent(ReadOnlySpan<byte> data)
{
    public const int Length = 24;
    public const ushort Sync = 0;
    public const ushort Key = 1;
    public const ushort Axis = 3;
    public const ushort Extra = 4;

    readonly ReadOnlySpan<byte> data = data;

    public ulong Microseconds => (ulong)(BinaryPrimitives.ReadInt64LittleEndian(data) * 1_000_000 + BinaryPrimitives.ReadInt64LittleEndian(data[8..]));
    public ushort Kind => BinaryPrimitives.ReadUInt16LittleEndian(data[16..]);
    public ushort Code => BinaryPrimitives.ReadUInt16LittleEndian(data[18..]);
    public int Value => BinaryPrimitives.ReadInt32LittleEndian(data[20..]);
}

/// <summary>Puts single axis events together to readings.</summary>
/// <param name="start">The kernel only tells what changes, so what the axes said before must be known.</param>
sealed class SensorEvents(bool isNintendo, double[] resolutions, ReadOnlySpan<int> start = default)
{
    public const int AxisCount = 6;

    const ushort Report = 0;
    const ushort SensorClock = 5;

    readonly int[] raw = start.IsEmpty ? new int[AxisCount] : start.ToArray();
    uint? lastClock;
    ulong clock;

    public void Decode(ReadOnlySpan<byte> data, List<Sample> samples)
    {
        for (; data.Length >= InputEvent.Length; data = data[InputEvent.Length..])
        {
            var item = new InputEvent(data);
            switch (item.Kind, item.Code)
            {
                case (InputEvent.Axis, < AxisCount):
                    raw[item.Code] = item.Value;
                    break;
                case (InputEvent.Extra, SensorClock):
                    var now = (uint)item.Value;
                    if (lastClock is { } last)
                        clock += now - last;
                    lastClock = now;
                    break;
                case (InputEvent.Sync, Report):
                    samples.Add(new(lastClock is null ? item.Microseconds : clock, Read(0), Read(3)));
                    break;
            }
        }
    }

    Axes Read(int first)
    {
        var (x, y, z) = (raw[first] / resolutions[first], raw[first + 1] / resolutions[first + 1], raw[first + 2] / resolutions[first + 2]);
        return isNintendo ? new(-y, z, -x) : new(x, y, z);
    }
}

static class KeyEvents
{
    static readonly Dictionary<ushort, Buttons> buttons = new()
    {
        [0x130] = Buttons.South,
        [0x131] = Buttons.East,
        [0x133] = Buttons.North,
        [0x134] = Buttons.West,
        [0x136] = Buttons.LeftShoulder,
        [0x137] = Buttons.RightShoulder,
        [0x138] = Buttons.LeftTrigger,
        [0x139] = Buttons.RightTrigger,
        [0x13A] = Buttons.View,
        [0x13B] = Buttons.Menu,
        [0x13C] = Buttons.Home,
        [0x13D] = Buttons.LeftStick,
        [0x13E] = Buttons.RightStick,
        [0x220] = Buttons.Up,
        [0x221] = Buttons.Down,
        [0x222] = Buttons.Left,
        [0x223] = Buttons.Right,
    };

    const ushort LeftTriggerAxis = 2;
    const ushort RightTriggerAxis = 5;

    /// <param name="hasTriggerAxes">
    /// A PlayStation controller also says how far a trigger is pulled. The one that InputPlumber makes of the Ally's controls says only that and never sends the trigger's button.
    /// </param>
    public static Pad Apply(Pad pad, ReadOnlySpan<byte> data, bool hasTriggerAxes = false)
    {
        for (; data.Length >= InputEvent.Length; data = data[InputEvent.Length..])
        {
            var item = new InputEvent(data);
            if (item.Kind == InputEvent.Key && buttons.TryGetValue(item.Code, out var button))
            {
                if (!hasTriggerAxes || button is not (Buttons.LeftTrigger or Buttons.RightTrigger))
                    pad = With(pad, button, item.Value != 0 ? byte.MaxValue : (byte)0);
            }
            else if (hasTriggerAxes && item is { Kind: InputEvent.Axis, Code: LeftTriggerAxis or RightTriggerAxis })
                pad = With(pad, item.Code == LeftTriggerAxis ? Buttons.LeftTrigger : Buttons.RightTrigger, (byte)Math.Clamp(item.Value, 0, byte.MaxValue));
        }
        return pad;
    }

    /// <summary>From the kernel's list of held keys, one bit for each.</summary>
    public static Pad FromHeld(ReadOnlySpan<byte> keys)
    {
        var pad = default(Pad);
        foreach (var (code, button) in buttons)
            if ((keys[code / 8] & (1 << (code % 8))) != 0)
                pad = With(pad, button, byte.MaxValue);
        return pad;
    }

    static Pad With(Pad pad, Buttons button, byte pulled)
    {
        var held = pulled > Pad.TriggerPulled ? pad.Buttons | button : pad.Buttons & ~button;
        return button switch
        {
            Buttons.LeftTrigger => pad with { Buttons = held, LeftTrigger = pulled },
            Buttons.RightTrigger => pad with { Buttons = held, RightTrigger = pulled },
            _ => pad with { Buttons = held },
        };
    }
}
