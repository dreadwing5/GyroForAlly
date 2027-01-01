using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using GyroForAlly.Aiming;
using GyroForAlly.Cameras;

namespace GyroForAlly.Tests;

public sealed class TombRaiderCameraTests
{
    const float Near = 0.0001f;

    static readonly float ten = float.DegreesToRadians(10);

    [WithTinyGame]
    public void AddsTheTurnWhenTheGameUpdatesTheCamera()
    {
        using var game = new TinyGame();
        var camera = game.Camera();
        foreach (var number in new byte[] { 0, 1 })
        {
            game.Look(number, 1f, 0.1f);
            Assert.True(camera.Turn(0, 0));
            game.Update(number);

            Assert.True(camera.Turn(10, 5));
            var (yaw, pitch, _) = game.Update(number);
            Assert.Equal(1 - ten, yaw, Near);
            Assert.Equal(0.1f - ten / 2, pitch, Near);

            (yaw, pitch, _) = game.Update(number); // NOTE: nothing new, so nothing more
            Assert.Equal(1 - ten, yaw, Near);
            Assert.Equal(0.1f - ten / 2, pitch, Near);
        }
    }

    [WithTinyGame]
    public void EveryCameraGetsTheWholeTurn()
    {
        using var game = new TinyGame();
        var camera = game.Camera();
        camera.Turn(0, 0);
        Assert.All<byte>([0, 1, 2, 3], number => game.Update(number));
        for (var i = 0; i < 5; i++)
            camera.Turn(2, 0);
        Assert.All<byte>([0, 1, 2, 3], number => Assert.Equal(-ten, game.Update(number).Yaw, Near));
        Assert.Equal(9, game.Update(0).Calls);
    }

    [WithTinyGame]
    public void ForgetsWhatTheHandsDidInAMenu()
    {
        using var game = new TinyGame();
        var camera = game.Camera();
        camera.Turn(10, 0);
        Assert.Equal(0, game.Update(0).Yaw); // NOTE: the first time, too
        camera.Turn(10, 0);
        Assert.Equal(-ten, game.Update(0).Yaw, Near);

        Thread.Sleep(150);
        camera.Turn(90, 0);
        Assert.Equal(-ten, game.Update(0).Yaw, Near);
        camera.Turn(10, 0);
        Assert.Equal(-2 * ten, game.Update(0).Yaw, Near);
    }

    [WithTinyGame]
    public void KnowsWalkingFromAiming()
    {
        using var game = new TinyGame();
        var camera = game.Camera();
        camera.Watch(keepsTarget: true);
        Assert.Equal(View.Nothing, camera.Watch(keepsTarget: true));
        game.Update(0);
        Assert.Equal(View.Walking, camera.Watch(keepsTarget: true));
        game.Update(0);
        game.Update(1);
        Assert.Equal(View.Aiming, camera.Watch(keepsTarget: true));
        for (var i = 0; i < 4; i++)
        {
            Thread.Sleep(50);
            camera.Watch(keepsTarget: true);
        }
        Assert.Equal(View.Nothing, camera.Watch(keepsTarget: true)); // NOTE: the game is in its menu
        Assert.Equal(0, game.Update(0).Yaw);
    }

    [WithTinyGame]
    public void TheNewCameraCountsWhileThePictureGoesOver()
    {
        using var game = new TinyGame();
        var camera = game.Camera();
        camera.Turn(0, 0);
        Assert.Equal(View.Walking, See(0));
        Assert.Equal(View.Aiming, See(0, 1));
        Assert.Equal(View.Aiming, See(0, 1));
        for (var i = 0; i < 5; i++)
            Assert.Equal(View.Aiming, See(1));
        Assert.Equal(View.Walking, See(0, 1));
        Assert.Equal(View.Walking, See(0, 1));
        for (var i = 0; i < 5; i++)
            Assert.Equal(View.Walking, See(0));
        Assert.Equal(View.Aiming, See(0, 3));

        View See(params byte[] cameras)
        {
            Thread.Sleep(30);
            camera.Turn(0, 0);
            Assert.All(cameras, number => game.Update(number));
            return camera.Watch(keepsTarget: true);
        }
    }

    [WithTinyGame]
    public void KnowsTheZoom()
    {
        using var game = new TinyGame();
        var camera = game.Camera();
        camera.Turn(0, 0);
        game.Update(0);
        camera.Watch(keepsTarget: false);
        Assert.Equal(1, camera.Zoom);
        foreach (var (degrees, expected) in new[] { (55f, 1f), (35, 0.606f), (29.17f, 0.5f), (80, 1), (0, 1) })
        {
            game.Zoom(1, degrees);
            game.Update(1);
            camera.Watch(keepsTarget: false);
            Assert.Equal(expected, camera.Zoom, 0.001f);
        }
    }

    [WithTinyGame]
    public void AsksHowFarTheTargetIs()
    {
        using var game = new TinyGame();
        var scene = new Scene(game, yaw: MathF.PI, pitch: 0, distance: 2500); // NOTE: along the second axis, so that the first is to the right
        scene.Walk(4);
        var (times, world, mask, ignored, from, to) = game.Asked();
        Assert.InRange(times, 2u, 4u);
        Assert.Equal((0x500777u, 0x2C18C7u, 0x600000u + Scene.Lara * 0xD0), (world, mask, ignored));
        Assert.True(Vector3.Distance(Scene.LaraPlace + new Vector3(18, 0, 121), from) < 0.1f, $"{from}");
        Assert.True(Vector3.Distance(Scene.LaraPlace + new Vector3(18, 10000, 121), to) < 0.1f, $"{to}");
    }

    [WithTinyGame]
    public void TheTargetStaysWhereItIsWhenLaraAims()
    {
        foreach (var distance in new[] { 200f, 500, 2000, 10000 })
        foreach (var (yaw, pitch) in new[] { (0.5f, 0f), (4f, 0.3f), (6.2f, -0.6f) })
        {
            using var game = new TinyGame();
            var scene = new Scene(game, yaw, pitch, distance);
            scene.Walk(6);
            var target = scene.Target(0);
            scene.Aim(1, updates: 2);
            Assert.True(scene.Miss(1, target) < 0.5f, $"{distance} cm away, {yaw} {pitch}: {scene.Miss(1, target)} cm beside");

            // And back, after Lara has aimed at something else.
            scene.Camera.Turn(20, 3);
            scene.Aim(1, updates: 6, wait: 30);
            target = scene.Target(1);
            scene.Walk(2);
            Assert.True(scene.Miss(0, target) < 0.5f, $"{distance} cm away, {yaw} {pitch}: {scene.Miss(0, target)} cm beside on the way back");
        }
    }

    [WithTinyGame]
    public void AimingAgainAndAgainDoesNotMoveTheView()
    {
        using var game = new TinyGame();
        var scene = new Scene(game, yaw: 2, pitch: 0.1f, distance: 400);
        scene.Walk(6);
        var (yaw, pitch) = scene.Direction(0);
        for (var i = 0; i < 5; i++)
        {
            scene.Aim((byte)(i % 2 * 2 + 1), updates: 6, wait: 30);
            scene.Walk(6, wait: 30);
        }
        Assert.Equal(yaw, scene.Direction(0).Yaw, 0.002f);
        Assert.Equal(pitch, scene.Direction(0).Pitch, 0.002f);
    }

    [WithTinyGame]
    public void LearnsHowHighTheAimingCameraIs()
    {
        using var game = new TinyGame();
        var scene = new Scene(game, yaw: 1, pitch: 0, distance: 500) { AimingHeight = 130 };
        foreach (byte camera in new byte[] { 1, 3 })
        {
            scene.Walk(6, wait: 30);
            var target = scene.Target(0);
            scene.Aim(camera, updates: 2);
            Assert.InRange(scene.Miss(camera, target), camera == 1 ? 10 : 0, camera == 1 ? 20 : 0.5f);
            scene.Aim(camera, updates: 6, wait: 30);
        }
    }

    [WithTinyGame]
    public void LeavesTheAimAloneWhenItShould()
    {
        foreach (var why in new[] { "switched off", "nobody watches", "a menu between", "no world" })
        {
            using var game = new TinyGame();
            var scene = new Scene(game, yaw: 1, pitch: 0, distance: 300) { KeepsTarget = why != "switched off" };
            if (why == "no world")
                game.Put(0x403004, [0, 0, 0, 0]);
            scene.Walk(6);
            if (why == "nobody watches")
                scene.Camera.Rest();
            if (why == "a menu between")
                for (var i = 0; i < 4; i++)
                {
                    Thread.Sleep(50);
                    scene.Camera.Watch(keepsTarget: true);
                }
            var (yaw, pitch) = scene.Direction(0);
            game.Look(1, yaw, pitch);
            game.Update(1);
            scene.Camera.Turn(0, 0);
            game.Update(1);
            Assert.Equal((yaw, pitch), scene.Direction(1));
        }
    }

    /// <summary>Lara with a camera that follows her and two that aim. Each circles around her at its own distance, as in the game, and starts out looking the way the last one did.</summary>
    sealed class Scene
    {
        public const uint Lara = 3;
        public static readonly Vector3 LaraPlace = new(1000, 2000, 50);

        readonly TinyGame game;
        readonly float distance;
        byte last;

        public TombRaiderCamera Camera { get; }
        public float AimingHeight { get; init; } = 146;
        public bool KeepsTarget { get; init; } = true;

        public Scene(TinyGame game, float yaw, float pitch, float distance)
        {
            (this.game, this.distance) = (game, distance);
            Camera = game.Camera();
            game.Place(Lara, LaraPlace);
            game.Show(distance / 10000);
            game.Look(0, yaw, pitch);
            Camera.Turn(0, 0);
        }

        public void Walk(int updates, int wait = 0) => Run(0, updates, wait);

        public void Aim(byte camera, int updates, int wait = 0) => Run(camera, updates, wait);

        void Run(byte camera, int updates, int wait)
        {
            if (camera != last)
                game.Look(camera, game.Direction(last).Yaw, game.Direction(last).Pitch);
            last = camera;
            for (var i = 0; i < updates; i++)
            {
                Thread.Sleep(wait);
                game.Stand(camera, PlaceOf(camera), Lara);
                game.Update(camera);
                if (updates > 2)
                    Camera.Watch(KeepsTarget);
            }
        }

        public (float Yaw, float Pitch) Direction(byte camera) => game.Direction(camera);

        /// <summary>What is in the middle of the screen.</summary>
        public Vector3 Target(byte camera) => Beside(camera) + Forward(camera) * distance;

        /// <summary>How far the camera looks past this point.</summary>
        public float Miss(byte camera, Vector3 target) => Vector3.Cross(target - PlaceOf(camera), Forward(camera)).Length();

        Vector3 Forward(byte camera)
        {
            var (yaw, pitch) = game.Direction(camera);
            return new(MathF.Sin(yaw) * MathF.Cos(pitch), -MathF.Cos(yaw) * MathF.Cos(pitch), -MathF.Sin(pitch));
        }

        Vector3 Beside(byte camera)
        {
            var yaw = game.Direction(camera).Yaw;
            var (right, height) = camera % 2 == 0 ? (18, 121) : (53, AimingHeight);
            return LaraPlace + new Vector3(-MathF.Cos(yaw) * right, -MathF.Sin(yaw) * right, height);
        }

        Vector3 PlaceOf(byte camera) => Beside(camera) - Forward(camera) * (camera % 2 == 0 ? 160 : 100);
    }

    [WithTinyGame]
    public void TakesTheGameBackFromAVersionWithItsFunctionsElsewhere()
    {
        using var game = new TinyGame();
        game.Camera().Turn(0, 0);
        game.Put(0x402244 + 16, [0x40, 0x12, 0x40, 0]); // NOTE: into our code, but not where a function of this version starts
        game.Put(0x401130 + 0x1F0, [0xCC]);
        game.Camera().Turn(0, 0);
        Assert.Equal(1, game.Update(1).Calls);
    }

    [WithTinyGame]
    public void DoesNotTipOver()
    {
        using var game = new TinyGame();
        var camera = game.Camera();
        camera.Turn(0, 0);
        game.Look(0, 0, 1.3f);
        game.Update(0);
        camera.Turn(0, -10);
        Assert.Equal(1.3f, game.Update(0).Pitch, Near);
        camera.Turn(0, 10);
        Assert.Equal(1.3f - ten, game.Update(0).Pitch, Near);

        game.Look(0, 0, -1.6f); // NOTE: the game itself may look steeper, and then the hands bring it back
        camera.Turn(0, 5);
        Assert.Equal(-1.6f, game.Update(0).Pitch, Near);
        camera.Turn(0, -5);
        Assert.Equal(-1.6f + ten / 2, game.Update(0).Pitch, Near);
    }

    [WithTinyGame]
    public void GoesOnWhenTheServiceStartsAgain()
    {
        using var game = new TinyGame();
        game.Camera().Turn(10, 0);
        game.Update(0);
        var again = game.Camera();
        again.Turn(10, 0);
        Assert.Equal(-ten, game.Update(0).Yaw, Near);
    }

    [WithTinyGame]
    public void ReplacesAnOlderVersionOfItself()
    {
        using var game = new TinyGame();
        game.Camera().Turn(0, 0);
        game.Put(0x401130 + 0x1F0, [0xCC]);
        var camera = game.Camera();
        camera.Turn(0, 0);
        game.Update(0);
        camera.Turn(10, 0);
        Assert.Equal(-ten, game.Update(0).Yaw, Near);
    }

    [WithTinyGame]
    public void ChangesNothingWhenTheRoomIsTaken()
    {
        using var game = new TinyGame();
        game.Put(0x401150, [1]);
        var camera = game.Camera();
        Assert.False(camera.Turn(10, 0));
        Assert.False(camera.Turn(10, 0));
        Assert.Equal(0, game.Update(0).Yaw);
    }

    [WithTinyGame]
    public void SaysNoWhenTheGameIsGone()
    {
        var game = new TinyGame();
        var camera = game.Camera();
        Assert.True(camera.Turn(10, 0));
        game.Dispose();
        Assert.False(camera.Turn(10, 0));
        Assert.False(new TombRaiderCamera(() => null).Turn(10, 0));
    }

    [WithTinyGame]
    public void TheHandsTurnTheCamera()
    {
        using var game = new TinyGame();
        var folder = Directory.CreateTempSubdirectory().FullName;
        File.WriteAllText(Path.Combine(folder, "203160.ini"), "[Gyro]\nSensitivity=2\n[Button]\nMode=Always");
        var camera = game.Camera();
        var aimer = new Aimer(() => 203160, new(folder), _ => camera);

        const int Resting = 750;
        var yaw = 0f;
        for (var i = 0; i < Resting + 250; i++)
        {
            var speed = i < Resting ? 0 : 30 * Math.PI / 2 * Math.Sin(Math.PI * (i - Resting) / 250);
            // NOTE: the sensors tremble, or a turn could pass for rest.
            Axes turning = new(i % 2 * 0.05, i % 3 * 0.03 - speed, 0);
            aimer.Take("test", default, new((ulong)i * 4000, new(0, 1, 0), turning));
            if (i % 4 == 0)
                yaw = game.Update(0).Yaw;
        }

        Assert.InRange(float.RadiansToDegrees(yaw), -61, -55); // NOTE: 30 degrees of the hands, twice. Tightening and smoothing take a little at both ends
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public void ShowsTheCamerasInUse()
    {
        var game = new FakeGame();
        var camera = new TombRaiderCamera(() => game);
        Assert.Empty(camera.Describe());

        game.Add(owner: 0, list: 1, functions: 0x401234);
        var follows = game.Add(owner: 0, list: 0, FakeGame.Follows);
        var aims = game.Add(owner: 3, list: 4, FakeGame.Aims);
        game.Set(follows + 0xD38, 1f);
        game.Set(aims + 0x810, -1f);
        Assert.Equal([$"following {follows:x8}: yaw 57.30, pitch 0.00", $"aiming {aims:x8}: yaw 0.00, pitch -57.30"], camera.Describe());

        game.HasEnded = true;
        Assert.Empty(camera.Describe());
    }

    [Fact]
    public void ReadsAndWritesTheMemoryOfAProgram()
    {
        var number = GC.AllocateArray<int>(1, pinned: true);
        number[0] = 5;
        var address = (nuint)System.Runtime.InteropServices.Marshal.UnsafeAddrOfPinnedArrayElement(number, 0);
        var bytes = new byte[4];
        Assert.True(Linux.TryReadMemory(Environment.ProcessId, address, bytes));
        Assert.Equal(5, BinaryPrimitives.ReadInt32LittleEndian(bytes));
        bytes[0] = 7;
        Assert.True(Linux.TryWriteMemory(Environment.ProcessId, address, bytes));
        Assert.Equal(7, Volatile.Read(ref number[0]));
        Assert.False(Linux.TryReadMemory(Environment.ProcessId, 16, bytes));
    }

    [Fact]
    public void ChangesCodeInMemoryButNotInItsFile()
    {
        const int ReadAndRun = 5;
        const int Private = 2; // NOTE: as Wine loads a game
        var path = Path.GetTempFileName();
        File.WriteAllText(path, "code");
        using var file = File.OpenHandle(path);
        var address = mmap(0, 4096, ReadAndRun, Private, (int)file.DangerousGetHandle(), 0);

        Assert.False(Linux.TryWriteMemory(Environment.ProcessId, (nuint)address, "C"u8));
        Assert.True(Linux.TryWriteCode(Environment.ProcessId, (nuint)address, "C"u8));
        Assert.Equal((byte)'C', System.Runtime.InteropServices.Marshal.ReadByte(address));
        Assert.Equal("code", File.ReadAllText(path));
        Assert.False(Linux.TryWriteCode(Environment.ProcessId, 16, "C"u8));
        File.Delete(path);
    }

    [System.Runtime.InteropServices.DllImport("libc")]
    static extern nint mmap(nint address, nuint length, int allowed, int kind, int file, long from);

    /// <summary>As much of the game as the camera needs: a program with two classes in it, the manager and its lists.</summary>
    sealed class FakeGame : GameMemory
    {
        public const uint Follows = 0x403004;
        public const uint Aims = 0x403024;

        const uint Manager = 0x1000000;
        const uint FreeSpace = 0x2000000;
        const uint ManagerPointer = 0x404000;

        readonly byte[] bytes = new byte[0x2100000];
        uint free = FreeSpace;

        public bool HasEnded { get; set; }
        public override uint Start => 0x400000;

        public FakeGame()
        {
            "MZ"u8.CopyTo(bytes.AsSpan((int)Start));
            Put(Start + 0x3C, 0x100);
            Put(Start + 0x100 + 0x50, 0x6000);
            Put(Start + 0x106, 2);
            AddSection(".text", number: 0, at: 0x1000);
            AddSection(".data", number: 1, at: 0x4000);
            byte[] code = [0xA1, 0, 0, 0, 0, 0x85, 0xC0, 0x75, 0x21, 0x68, 0x20, 0x52, 0x08, 0x00];
            code.CopyTo(bytes, 0x401003);
            Put(0x401004, ManagerPointer);
            AddClass("ExplorationCameraController", name: 0x402008, description: 0x402100, Follows);
            AddClass("AimCameraController", name: 0x402048, description: 0x402140, Aims);
            Put(ManagerPointer, Manager);
            Put(Manager + TombRaiderCamera.OwnerCount, 5);
        }

        public uint Add(uint owner, uint list, uint functions)
        {
            var (entries, camera) = (free, free + 0x2000);
            free += 0x4000;
            var at = Manager + TombRaiderCamera.Owners + owner * TombRaiderCamera.OwnerLength + TombRaiderCamera.FirstList + list * TombRaiderCamera.ListLength;
            Put(at, 2);
            Put(at + 8, entries);
            Put(entries + TombRaiderCamera.EntryLength + TombRaiderCamera.CameraInEntry, camera);
            Put(camera, functions);
            return camera;
        }

        public void Set(uint address, float value) => TryWrite(address, value);

        public float Get(uint address) => TryRead(address, out float value) ? value : float.NaN;

        public override bool TryRead(uint address, Span<byte> answer)
        {
            if (HasEnded || address < Start || address + answer.Length > bytes.Length)
                return false;
            bytes.AsSpan((int)address, answer.Length).CopyTo(answer);
            return true;
        }

        public override bool TryWrite(uint address, ReadOnlySpan<byte> data)
        {
            data.CopyTo(bytes.AsSpan((int)address));
            return true;
        }

        public override bool TryWriteCode(uint address, ReadOnlySpan<byte> data) => TryWrite(address, data);

        void AddSection(string name, uint number, uint at)
        {
            var entry = Start + 0x100 + 24 + number * 40;
            Encoding.ASCII.GetBytes(name).CopyTo(bytes, entry);
            Put(entry + 8, 0x100);
            Put(entry + 12, at);
        }

        void AddClass(string className, uint name, uint description, uint functions)
        {
            Encoding.ASCII.GetBytes($".?AV{className}@@").CopyTo(bytes, name);
            Put(description + 12, name - 8);
            Put(functions - 4, description);
        }

        void Put(uint address, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan((int)address), value);
    }
}
