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

    // While Lara walks, then while she aims: the camera's place, in centimetres with up as the third.
    internal const uint WalkingPlace = 0x970;
    internal const uint AimingPlace = 0x2A0;

    /// <summary>How much the aiming camera sees from top to bottom, in radians: 35 degrees without a scope.</summary>
    internal const uint AimingSight = 0x588;
    static readonly float usualSight = MathF.Tan(float.DegreesToRadians(55) / 2); // NOTE: while Lara walks

    /// <summary>What stops a shot.</summary>
    internal const uint ShotMask = 0x2C18C7;
    const float FarthestTarget = 10000;
    const float NearestTarget = 150; // NOTE: nearer, the view would swing round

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
    readonly Side walking = new(WalkingPlace, right: 18, height: 121);
    readonly Side aiming = new(AimingPlace, right: 53, height: 146);
    Side? asked;
    Side? lastAsked;
    (uint Walks, uint Aims) before;
    View newest;
    float zoom = 1;

    /// <summary>One of the two kinds of cameras. It circles around Lara and looks past her on the right, always at the same distance from her.</summary>
    sealed class Side(uint place, float right, float height)
    {
        public readonly uint Place = place;
        public readonly float Right = right;

        /// <summary>Above Lara's place, where the camera looks level. It differs by what she stands on, so this is how it was last.</summary>
        public float Height = height;

        /// <summary>From beside Lara to what is in the middle of the screen. Null before the first answer.</summary>
        public float? Distance;
    }

    /// <summary>What a camera shows now.</summary>
    /// <param name="Beside">Where its line of sight passes Lara.</param>
    readonly record struct Look(Vector3 Lara, Vector3 Beside, Vector3 Forward, float Yaw, float Pitch);

    sealed record Inside(GameMemory Memory, uint Manager, CameraHook.Kind[] Kinds, CameraHook.Ray? Ray, uint Code, uint Data);

    [StructLayout(LayoutKind.Sequential)]
    readonly record struct List(uint Count, uint Room, uint Entries, uint Id);

    /// <summary>The first turn puts our code into the game. It stays until the game ends and does nothing by itself.</summary>
    public override bool Turn(float right, float up)
    {
        if (Find() is not { } game)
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

    /// <summary>The game keeps a camera for walking and one for aiming, and lets the picture go over from one to the other. Both look past Lara on the right, the aiming one further out. So with the same direction the target would jump to the side, the more the nearer it is.</summary>
    public override View Watch(bool keepsTarget)
    {
        var (walks, aims) = hook?.InUse() ?? default;
        if (inside is { Ray: { } ray } game && hook is not null)
        {
            var walkingLook = See(game, ray, walking, 0, keepsTarget ? walks : 0);
            var aimingLook = See(game, ray, aiming, 1, keepsTarget ? aims : 0);
            Prepare(1, aiming, walking, walkingLook);
            Prepare(0, walking, aiming, walks == 0 ? aimingLook : null); // NOTE: this camera is used again and again, and must not turn twice when the game stutters
            AskNext(walkingLook, aimingLook);
        }
        Turn(0, 0); // NOTE: tells the time, so that the next answer is about the cameras from now on

        // NOTE: while the picture goes over from one camera to the other, the new one counts. Each aim has a new camera.
        if (walks != 0 && walks != before.Walks)
            newest = View.Walking;
        if (aims != 0 && aims != before.Aims)
            newest = View.Aiming;
        before = (walks, aims);
        var view = (walks, aims) switch
        {
            (0, 0) => View.Nothing,
            (_, 0) => View.Walking,
            (0, _) => View.Aiming,
            _ => newest,
        };
        zoom = 1;
        if (view == View.Aiming && inside?.Memory is { } memory && memory.TryRead(aims + AimingSight, out float sight) && sight is > 0.01f and < 3)
            zoom = MathF.Min(MathF.Tan(sight / 2) / usualSight, 1);
        return view;
    }

    public override float Zoom => zoom;

    public override void Rest()
    {
        hook?.Prepare(0, 0, 0);
        hook?.Prepare(1, 0, 0);
    }

    static Look? See(Inside game, CameraHook.Ray ray, Side side, int kind, uint camera)
    {
        var memory = game.Memory;
        if (
            camera == 0
            || !memory.TryRead(camera + side.Place, out Vector3 place)
            || !memory.TryRead(camera + game.Kinds[kind].Yaw, out float yaw)
            || !memory.TryRead(camera + game.Kinds[kind].Pitch, out float pitch)
            || !(MathF.Abs(pitch) < 1.5f)
            || !memory.TryRead(camera + CameraHook.Ray.Followed, out uint thing)
            || !memory.TryRead(ray.Things + thing * CameraHook.Ray.ThingLength, out Vector3 lara)
        )
        {
            side.Distance = null;
            return null;
        }
        var (sin, cos) = MathF.SinCos(yaw);
        var (down, level) = MathF.SinCos(pitch);
        var forward = new Vector3(sin * level, -cos * level, -down);
        var behind = ((lara.X - place.X) * sin - (lara.Y - place.Y) * cos) / level;
        var beside = place + forward * MathF.Max(behind, 0);
        side.Height = beside.Z - lara.Z;
        return new(lara, beside, forward, yaw, pitch);
    }

    /// <summary>When a camera of the other kind starts now, it looks the same way as this one. We turn it so that its line of sight goes to the same target.</summary>
    void Prepare(int kind, Side next, Side now, Look? look)
    {
        if (look is not { } seen || now.Distance is not { } distance)
        {
            hook?.Prepare(kind, 0, 0);
            return;
        }
        var target = seen.Beside + seen.Forward * distance - seen.Lara;
        var far = MathF.Max(new Vector2(target.X, target.Y).Length(), NearestTarget);
        var yaw = MathF.Atan2(target.X, -target.Y) + MathF.Asin(next.Right / far);
        var pitch = MathF.Atan2(next.Height - target.Z, MathF.Sqrt(far * far - next.Right * next.Right));
        hook?.Prepare(kind, MathF.IEEERemainder(yaw - seen.Yaw, MathF.Tau), pitch - seen.Pitch);
    }

    /// <summary>The game tells how far the target is, one camera at a time.</summary>
    void AskNext(Look? walkingLook, Look? aimingLook)
    {
        if (asked is not null)
        {
            if (hook?.Hit() is not { } part)
                return;
            if ((asked == walking ? walkingLook : aimingLook) is not null)
                asked.Distance = MathF.Max(part * FarthestTarget, NearestTarget);
            (lastAsked, asked) = (asked, null);
        }
        var next = walkingLook is null || (aimingLook is not null && lastAsked == walking) ? aiming : walking;
        if ((next == walking ? walkingLook : aimingLook) is { } look && hook?.Ask(look.Beside, look.Beside + look.Forward * FarthestTarget) == true)
            asked = next;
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
        if (Find() is not var (memory, managerAt, kinds, _, _, _))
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

    Inside? Find()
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

    /// <summary>Null when this version of the game has it elsewhere, and then the target jumps aside when Lara aims, as without us.</summary>
    static CameraHook.Ray? RayIn(ProgramImage image) =>
        image.IndexOf(usesWorld) is { } world && image.IndexOf(usesRay) is { } ray && image.IndexOf(usesThings) is { } things
            ? new(image.Target(ray + 3), image.ReadAt(world + 2), image.ReadAt(things + usesThings.Length), ShotMask)
            : null;
}
