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

    static readonly TimeSpan beforeTryingAgain = TimeSpan.FromSeconds(2);
    static readonly TimeSpan longestWait = TimeSpan.FromMinutes(1);

    /// <summary>mov eax,[manager]; test eax,eax; jne ...; push 0x85220, which is the manager's size. The game makes it where it is first needed.</summary>
    static readonly byte?[] usesManager = [0xA1, null, null, null, null, 0x85, 0xC0, 0x75, null, 0x68, 0x20, 0x52, 0x08, 0x00];

    readonly HashSet<uint> cameras = [];
    Inside? inside;
    CameraHook? hook;
    bool refused;
    long lastTry;
    TimeSpan wait = beforeTryingAgain;

    sealed record Inside(GameMemory Memory, uint Manager, CameraHook.Kind[] Kinds, uint Code, uint Data);

    [StructLayout(LayoutKind.Sequential)]
    readonly record struct List(uint Count, uint Room, uint Entries, uint Id);

    /// <summary>The first turn puts our code into the game. It stays until the game ends and does nothing by itself.</summary>
    public override bool Turn(float right, float up)
    {
        if (Look() is not { } game)
            return false;
        if (hook is null && !refused)
        {
            hook = CameraHook.PutInto(game.Memory, game.Code, game.Data, game.Kinds[0], game.Kinds[1]);
            refused = hook is null;
            Log.Say(refused ? "Tomb Raider: cannot change the camera" : "Tomb Raider: the gyro is in the camera");
        }
        if (refused)
        {
            if (!game.Memory.TryRead(game.Memory.Start, out uint _))
                (inside, refused) = (null, false); // NOTE: the game has ended, and the next start may be another version
            return false;
        }
        // NOTE: the yaw gets smaller to the right, the pitch larger down. The game keeps the yaw between 0 and 2 pi itself; doing it here makes the view swing round.
        if (hook?.Add(-double.DegreesToRadians(right), -double.DegreesToRadians(up), Environment.TickCount64) == true)
            return true;
        (inside, hook) = (null, null); // NOTE: the game has ended
        return false;
    }

    public override View Watch()
    {
        var kinds = hook?.KindsInUse() ?? 0;
        Turn(0, 0); // NOTE: tells the time, so that the next answer is about the cameras from now on
        return (kinds & 2) != 0 ? View.Aiming
            : (kinds & 1) != 0 ? View.Walking
            : View.Nothing;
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
    IEnumerable<(GameMemory Memory, uint Camera, CameraHook.Kind Kind)> Cameras()
    {
        if (Look() is not var (memory, managerAt, kinds, _, _))
            yield break;
        if (!memory.TryRead(managerAt, out uint manager))
        {
            (inside, hook) = (null, null); // NOTE: the game has ended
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
        if (inside is not null || (lastTry != 0 && Stopwatch.GetElapsedTime(lastTry) < wait))
            return inside;
        lastTry = Stopwatch.GetTimestamp();
        if (find() is not { } memory || ProgramImage.Read(memory) is not { } image)
        {
            wait = beforeTryingAgain;
            return null;
        }
        if (
            image.IndexOf(usesManager) is not { } use
            || image.FunctionsOf("ExplorationCameraController") is not { } follows
            || image.FunctionsOf("AimCameraController") is not { } aims
            || image.RoomBehind(".text", CameraHook.CodeLength) is not { } code
            || image.RoomBehind(".data", CameraHook.DataLength) is not { } data
        )
        {
            // NOTE: a game that has just started may not be all there yet. Looking takes long, so we ask less and less often.
            if (wait == beforeTryingAgain)
                Log.Say("Tomb Raider: no camera where this version of the game should have it");
            wait = wait * 2 < longestWait ? wait * 2 : longestWait;
            return null;
        }
        wait = beforeTryingAgain;
        inside = new(memory, image.ReadAt(use + 1), [new("following", follows, 0xD38, 0xD50), new("aiming", aims, 0x7F8, 0x810)], code, data);
        Log.Say($"Tomb Raider: found the camera, manager at {inside.Manager:x8}, classes {follows:x8} and {aims:x8}, room at {code:x8} and {data:x8}");
        return inside;
    }
}
