using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GyroForAlly.Cameras;

/// <summary>
/// Tomb Raider (2013). One manager holds the cameras of up to 150 owners, each in five lists. Two classes matter: one follows Lara, the other aims.
/// </summary>
/// <remarks>That these two classes hold the angles, and where in them, we learned from Gyro4All. The way to them through the manager comes from the game's code.</remarks>
sealed class TombRaiderCamera(Func<GameMemory?> find) : GameCamera
{
    public const int Game = 203160;
    public const string Program = "TombRaider.exe";

    internal const uint Owners = 0xBC20;
    internal const uint OwnerLength = 0xCF0;
    internal const uint OwnerCount = Owners + 0x794A4;
    internal const uint FirstList = 0xBD0;
    internal const uint ListLength = 0x10;
    internal const uint EntryLength = 0x1C0;
    internal const uint CameraInEntry = 0x1C;

    const int MostOwners = 150;
    const int Lists = 5;
    const int MostEntries = 16;
    const float SteepestLook = 1.4f; // NOTE: 80 degrees; the game itself stops earlier in most places

    static readonly TimeSpan beforeTryingAgain = TimeSpan.FromSeconds(2);

    /// <summary>mov eax,[manager]; test eax,eax; jne ...; push 0x85220, which is the manager's size. The game makes it where it is first needed.</summary>
    static readonly byte?[] usesManager = [0xA1, null, null, null, null, 0x85, 0xC0, 0x75, null, 0x68, 0x20, 0x52, 0x08, 0x00];

    readonly HashSet<uint> cameras = [];
    Inside? inside;
    long lastTry;

    internal readonly record struct Kind(string Name, uint Functions, uint Yaw, uint Pitch);

    sealed record Inside(GameMemory Memory, uint Manager, Kind[] Kinds);

    [StructLayout(LayoutKind.Sequential)]
    readonly record struct List(uint Count, uint Room, uint Entries, uint Id);

    public override bool Turn(float right, float up)
    {
        var turned = false;
        foreach (var (memory, camera, kind) in Cameras())
        {
            if (!memory.TryRead(camera + kind.Yaw, out float yaw) || !memory.TryRead(camera + kind.Pitch, out float pitch))
                continue;
            if (!float.IsFinite(yaw) || !float.IsFinite(pitch))
                continue;
            // NOTE: in radians, smaller to the right and larger down. The game keeps the yaw between 0 and 2 pi itself; doing it here makes the view swing round.
            var down = -float.DegreesToRadians(up);
            var newPitch = down > 0 ? Math.Max(pitch, Math.Min(pitch + down, SteepestLook)) : Math.Min(pitch, Math.Max(pitch + down, -SteepestLook));
            if (right != 0)
                turned |= memory.TryWrite(camera + kind.Yaw, yaw - float.DegreesToRadians(right));
            if (newPitch != pitch)
                turned |= memory.TryWrite(camera + kind.Pitch, newPitch);
        }
        return turned;
    }

    public override IEnumerable<string> Describe()
    {
        foreach (var (memory, camera, kind) in Cameras())
            if (memory.TryRead(camera + kind.Yaw, out float yaw) && memory.TryRead(camera + kind.Pitch, out float pitch))
                yield return FormattableString.Invariant(
                    $"{kind.Name} {camera:x8}: yaw {float.RadiansToDegrees(yaw):0.00}, pitch {float.RadiansToDegrees(pitch):0.00}"
                );
    }

    /// <summary>The cameras in use. The game makes new ones all the time, one for each time Lara aims.</summary>
    IEnumerable<(GameMemory Memory, uint Camera, Kind Kind)> Cameras()
    {
        if (Look() is not var (memory, managerAt, kinds))
            yield break;
        if (!memory.TryRead(managerAt, out uint manager))
        {
            inside = null; // NOTE: the game has ended
            yield break;
        }
        if (manager == 0 || !memory.TryRead(manager + OwnerCount, out uint owners))
            yield break;
        cameras.Clear();
        for (var owner = 0u; owner < Math.Min(owners, MostOwners); owner++)
        {
            var lists = new List[Lists];
            if (!memory.TryRead(manager + Owners + owner * OwnerLength + FirstList, MemoryMarshal.AsBytes(lists.AsSpan())))
                continue;
            foreach (var list in lists)
            {
                if (list.Count is 0 or > MostEntries || list.Entries == 0)
                    continue;
                for (var entry = 0u; entry < list.Count; entry++)
                {
                    if (!memory.TryRead(list.Entries + entry * EntryLength + CameraInEntry, out uint camera) || camera == 0)
                        continue;
                    if (memory.TryRead(camera, out uint functions) && Array.Find(kinds, k => k.Functions == functions) is { Functions: not 0 } kind)
                        if (cameras.Add(camera))
                            yield return (memory, camera, kind);
                }
            }
        }
    }

    Inside? Look()
    {
        if (inside is not null || (lastTry != 0 && Stopwatch.GetElapsedTime(lastTry) < beforeTryingAgain))
            return inside;
        lastTry = Stopwatch.GetTimestamp();
        if (find() is not { } memory || ProgramImage.Read(memory) is not { } image)
            return null;
        if (
            image.IndexOf(usesManager) is not { } use
            || image.FunctionsOf("ExplorationCameraController") is not { } follows
            || image.FunctionsOf("AimCameraController") is not { } aims
        )
        {
            Log.Say("Tomb Raider: this version of the game keeps its camera elsewhere");
            return null;
        }
        inside = new(memory, image.ReadAt(use + 1), [new("following", follows, 0xD38, 0xD50), new("aiming", aims, 0x7F8, 0x810)]);
        Log.Say($"Tomb Raider: found the camera, manager at {inside.Manager:x8}, classes {follows:x8} and {aims:x8}");
        return inside;
    }
}
