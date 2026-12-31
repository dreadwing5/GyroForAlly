using System.Buffers.Binary;

namespace LinuxGyro.Controllers;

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

    public static Pad Apply(Pad pad, ReadOnlySpan<byte> data)
    {
        var held = pad.Buttons;
        for (; data.Length >= InputEvent.Length; data = data[InputEvent.Length..])
        {
            var item = new InputEvent(data);
            if (item.Kind == InputEvent.Key && buttons.TryGetValue(item.Code, out var button))
                held = item.Value != 0 ? held | button : held & ~button;
        }
        return With(held);
    }

    /// <summary>From the kernel's list of held keys, one bit for each.</summary>
    public static Pad FromHeld(ReadOnlySpan<byte> keys)
    {
        var held = Buttons.None;
        foreach (var (code, button) in buttons)
            if ((keys[code / 8] & (1 << (code % 8))) != 0)
                held |= button;
        return With(held);
    }

    static Pad With(Buttons held) =>
        new(held, held.HasFlag(Buttons.LeftTrigger) ? byte.MaxValue : (byte)0, held.HasFlag(Buttons.RightTrigger) ? byte.MaxValue : (byte)0);
}
