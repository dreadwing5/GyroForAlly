using System.Diagnostics;
using System.Numerics;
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

    // While Lara walks: the camera's place, in centimetres with up as the third, and how much it sees from top to bottom, in radians.
    internal const uint Place = 0x970;
    internal const uint Sight = 0x558;

    /// <summary>What stops a shot.</summary>
    internal const uint ShotMask = 0x2C18C7;
    const float FarthestAim = 10000;
    const float NearestAim = 150; // NOTE: nearer, the crosshair would leave the middle of the screen

    /// <summary>When Lara aims, the camera looks the same way but goes this far to the right, up and forward. Measured in 7 aims.</summary>
    static readonly Vector3 whenAiming = new(36, 20, 60);

    static readonly TimeSpan beforeTryingAgain = TimeSpan.FromSeconds(2);
    static readonly TimeSpan longestWait = TimeSpan.FromMinutes(1);

    /// <summary>mov eax,[manager]; test eax,eax; jne ...; push 0x85220, which is the manager's size. The game makes it where it is first needed.</summary>
    static readonly byte?[] usesManager = [0xA1, null, null, null, null, 0x85, 0xC0, 0x75, null, 0x68, 0x20, 0x52, 0x08, 0x00];

    /// <summary>In AGPhysicsLineProbeNode: mov ecx,[world]; push eax; unpcklps ...; lea eax,[ebp-90]; movss xmm0,[esi+44]</summary>
    static readonly byte?[] usesWorld =
    [
        0x8B,
        0x0D,
        null,
        null,
        null,
        null,
        0x50,
        0x0F,
        0x14,
        0xD0,
        0x8D,
        0x85,
        0x70,
        0xFF,
        0xFF,
        0xFF,
        0xF3,
        0x0F,
        0x10,
        0x46,
        0x44,
    ];

    /// <summary>There, too: mov ecx,[ecx+10]; call ray; cmp [ebp-6C],0; mov ecx,esi; push 1; push 0</summary>
    static readonly byte?[] usesRay = [0x8B, 0x49, 0x10, 0xE8, null, null, null, null, 0x83, 0x7D, 0x94, 0x00, 0x8B, 0xCE, 0x6A, 0x01, 0x6A, 0x00];

    /// <summary>In the walking camera's update: imul esi,[edi+1C8],D0; movss xmm2,[edi+DD0]; add esi,things</summary>
    static readonly byte?[] usesThings =
    [
        0x69,
        0xB7,
        0xC8,
        0x01,
        0x00,
        0x00,
        0xD0,
        0x00,
        0x00,
        0x00,
        0xF3,
        0x0F,
        0x10,
        0x97,
        0xD0,
        0x0D,
        0x00,
        0x00,
        0x81,
        0xC6,
    ];

    readonly HashSet<uint> cameras = [];
    Inside? inside;
    CameraHook? hook;
    bool refused;
    long lastTry;
    TimeSpan wait = beforeTryingAgain;
    Vector2 aimPlace;

    sealed record Inside(GameMemory Memory, uint Manager, CameraHook.Kind[] Kinds, CameraHook.Ray? Ray, uint Code, uint Data);

    [StructLayout(LayoutKind.Sequential)]
    readonly record struct List(uint Count, uint Room, uint Entries, uint Id);

    /// <summary>The first turn puts our code into the game. It stays until the game ends and does nothing by itself.</summary>
    public override bool Turn(float right, float up)
    {
        if (Look() is not { } game)
            return false;
        if (hook is null && !refused)
        {
            hook = CameraHook.PutInto(game.Memory, game.Code, game.Data, game.Kinds[0], game.Kinds[1], game.Ray);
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
        var walking = 0u;
        var kinds = hook?.KindsInUse(out walking) ?? 0;
        aimPlace = kinds == 1 ? FindAimPlace(walking) : default;
        Turn(0, 0); // NOTE: tells the time, so that the next answer is about the cameras from now on
        return (kinds & 2) != 0 ? View.Aiming
            : (kinds & 1) != 0 ? View.Walking
            : View.Nothing;
    }

    public override Vector2 AimPlace => aimPlace;

    /// <summary>The line of sight moves a little aside when Lara aims, which matters more the nearer the target is. So the game has to tell how far it is, and its last answer serves until the next.</summary>
    Vector2 FindAimPlace(uint camera)
    {
        if (
            inside is not { Ray: not null, Memory: var memory, Kinds: var kinds }
            || !memory.TryRead(camera + Place, out Vector3 place)
            || !memory.TryRead(camera + kinds[0].Yaw, out float yaw)
            || !memory.TryRead(camera + kinds[0].Pitch, out float pitch)
            || !memory.TryRead(camera + Sight, out float sight)
            || !(sight is > 0.2f and < 2.5f)
        )
            return default;
        var (sin, cos) = MathF.SinCos(yaw);
        var (down, level) = MathF.SinCos(pitch);
        var forward = new Vector3(sin * level, -cos * level, -down);
        var right = new Vector3(-cos, -sin, 0);
        var from = place + right * whenAiming.X + Vector3.Cross(right, forward) * whenAiming.Y + forward * whenAiming.Z;
        var hit = hook?.Hit();
        hook?.Ask(from, from + forward * FarthestAim);
        if (hit is not { } part)
            return aimPlace;
        var distance = MathF.Max(whenAiming.Z + part * FarthestAim, NearestAim);
        return new Vector2(whenAiming.X, whenAiming.Y) / (distance * 2 * MathF.Tan(sight / 2));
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
        if (Look() is not var (memory, managerAt, kinds, _, _, _))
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
        inside = new(memory, image.ReadAt(use + 1), [new("following", follows, 0xD38, 0xD50), new("aiming", aims, 0x7F8, 0x810)], RayIn(image), code, data);
        Log.Say(
            $"Tomb Raider: found the camera, manager at {inside.Manager:x8}, classes {follows:x8} and {aims:x8}, room at {code:x8} and {data:x8}, line of sight {(inside.Ray is { } ray ? $"{ray.Function:x8}" : "unknown")}"
        );
        return inside;
    }

    /// <summary>Null when this version of the game has it elsewhere, and then the crosshair stays in the middle.</summary>
    static CameraHook.Ray? RayIn(ProgramImage image) =>
        image.IndexOf(usesWorld) is { } world && image.IndexOf(usesRay) is { } ray && image.IndexOf(usesThings) is { } things
            ? new(image.Target(ray + 3), image.ReadAt(world + 2), image.ReadAt(things + usesThings.Length), ShotMask)
            : null;
}
