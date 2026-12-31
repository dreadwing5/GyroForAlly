using System.Buffers.Binary;
using System.Diagnostics;

namespace GyroForAlly.Controllers;

/// <summary>A controller whose motion sensors the kernel shows as an input device of their own, such as the 8BitDo in Switch mode.</summary>
sealed class SensorController : Controller
{
    const int Nintendo = 0x057E;
    const int Sony = 0x054C;
    const int KeyBytes = 96;
    const uint AskKeys = (2u << 30) | (KeyBytes << 16) | ('E' << 8) | 0x18;
    const uint AskAxis = (2u << 30) | (AxisBytes << 16) | ('E' << 8) | 0x40;
    const int AxisBytes = 24;
    const int EventsAtOnce = 128;

    static readonly TimeSpan quietBeforeWaking = TimeSpan.FromSeconds(1);
    static readonly TimeSpan betweenWakings = TimeSpan.FromSeconds(3);
    static readonly TimeSpan betweenCommands = TimeSpan.FromMilliseconds(50);

    readonly int motion;
    readonly int? keys;
    readonly string? rawPath;
    readonly bool isNintendo;
    readonly bool hasTriggerAxes;
    readonly SensorEvents events;
    long lastSample = Stopwatch.GetTimestamp();
    long lastWaking;
    byte commandCount;

    public SensorController(string device, string name, int vendor, string deviceFolder)
        : base(device, name)
    {
        isNintendo = vendor == Nintendo;
        hasTriggerAxes = vendor == Sony;
        motion = Linux.OpenToRead(device);
        try
        {
            var (values, resolutions) = Axes();
            events = new(isNintendo, resolutions, values);
        }
        catch
        {
            Linux.Close(motion);
            throw;
        }
        rawPath = Folders(Path.Combine(deviceFolder, "device", "device", "hidraw"), "hidraw*").Select(f => "/dev/" + Path.GetFileName(f)).FirstOrDefault();
        keys = OpenKeys(deviceFolder);
        Log.Say($"found {name}: motion {device}, {(keys is null ? "no buttons" : "buttons too")}, {rawPath ?? "no hidraw"}");
    }

    public override IReadOnlyList<int> Handles => keys is { } handle ? [motion, handle] : [motion];

    public override void Read(int handle, List<Sample> samples)
    {
        Span<byte> buffer = stackalloc byte[InputEvent.Length * EventsAtOnce];
        var data = buffer[..Linux.Read(handle, buffer)];
        if (handle == keys)
        {
            Pad = KeyEvents.Apply(Pad, data, hasTriggerAxes);
            return;
        }
        var before = samples.Count;
        events.Decode(data, samples);
        if (samples.Count > before)
            lastSample = Stopwatch.GetTimestamp();
    }

    /// <summary>
    /// Switches the motion sensor on again. The 8BitDo falls back to reports without motion when Steam and the kernel both talk to it.
    /// </summary>
    public override void KeepAwake()
    {
        if (!isNintendo || rawPath is null || Stopwatch.GetElapsedTime(lastSample) < quietBeforeWaking)
            return;
        if (lastWaking != 0 && Stopwatch.GetElapsedTime(lastWaking) < betweenWakings)
            return;
        lastWaking = Stopwatch.GetTimestamp();
        try
        {
            var raw = Linux.OpenToWrite(rawPath);
            try
            {
                Send(raw, 0x40, 0x01); // NOTE: motion sensor on
                Send(raw, 0x03, 0x30); // NOTE: full reports
            }
            finally
            {
                Linux.Close(raw);
            }
            Log.Say($"no motion from {Name}; switched its sensor on again through {rawPath}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Say($"could not switch on the sensor of {Name}: {e.Message}");
        }
    }

    void Send(int raw, byte command, byte value)
    {
        Linux.Write(raw, [0x01, (byte)(commandCount++ & 0xF), 0x00, 0x01, 0x40, 0x40, 0x00, 0x01, 0x40, 0x40, command, value]);
        Thread.Sleep(betweenCommands);
    }

    /// <summary>What the sensors say now, and how many counts make 1 g or 1 degree per second.</summary>
    (int[] Values, double[] Resolutions) Axes()
    {
        var values = new int[SensorEvents.AxisCount];
        var resolutions = new double[SensorEvents.AxisCount];
        Span<byte> answer = stackalloc byte[AxisBytes];
        for (var axis = 0; axis < values.Length; axis++)
        {
            Linux.Ask(motion, AskAxis + (uint)axis, answer);
            values[axis] = BinaryPrimitives.ReadInt32LittleEndian(answer);
            var resolution = BinaryPrimitives.ReadInt32LittleEndian(answer[20..]);
            resolutions[axis] = resolution == 0 ? 1 : resolution;
        }
        return (values, resolutions);
    }

    int? OpenKeys(string deviceFolder)
    {
        var own = Path.GetFileName(deviceFolder);
        foreach (var input in Folders(Path.Combine(deviceFolder, "device", "device", "input"), "input*"))
        foreach (var node in Folders(input, "event*"))
        {
            if (Path.GetFileName(node) == own)
                continue;
            try
            {
                var handle = Linux.OpenToRead("/dev/input/" + Path.GetFileName(node));
                Span<byte> held = stackalloc byte[KeyBytes];
                Linux.Ask(handle, AskKeys, held);
                Pad = KeyEvents.FromHeld(held);
                WasPressed = false;
                return handle;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Say($"cannot read the buttons of {Name}: {e.Message}");
            }
        }
        return null;
    }

    static IEnumerable<string> Folders(string parent, string pattern) =>
        Directory.Exists(parent) ? Directory.GetDirectories(parent, pattern).Order(StringComparer.Ordinal) : [];
}
