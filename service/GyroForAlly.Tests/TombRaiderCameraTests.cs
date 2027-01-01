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
        camera.Watch();
        Assert.Equal(View.Nothing, camera.Watch());
        game.Update(0);
        Assert.Equal(View.Walking, camera.Watch());
        game.Update(0);
        game.Update(1);
        Assert.Equal(View.Aiming, camera.Watch());
        for (var i = 0; i < 4; i++)
        {
            Thread.Sleep(50);
            camera.Watch();
        }
        Assert.Equal(View.Nothing, camera.Watch()); // NOTE: the game is in its menu
        Assert.Equal(0, game.Update(0).Yaw);
    }

    [WithTinyGame]
    public void KnowsWhereTheAimWillBe()
    {
        using var game = new TinyGame();
        var camera = game.Camera();
        game.Stand(new(1000, 2000, 150), sight: MathF.PI / 2, thing: 3);
        game.Look(0, MathF.PI, 0); // NOTE: along the second axis, so that the first is to the right
        for (var i = 0; i < 4; i++)
        {
            camera.Watch();
            game.Update(0);
        }
        Assert.Equal(View.Walking, camera.Watch());

        var (times, world, mask, ignored, from, to) = game.Asked();
        Assert.InRange(times, 2u, 4u);
        Assert.Equal((0x500777u, 0x2C18C7u, 0x600000u + 3 * 0xD0), (world, mask, ignored));
        Assert.True(Vector3.Distance(new(1036, 2060, 170), from) < 0.01f, $"{from}");
        Assert.True(Vector3.Distance(new(1036, 12060, 170), to) < 0.01f, $"{to}");
        // NOTE: 2560 cm away, where the screen is twice as high as it is far
        Assert.Equal(36 / 5120f, camera.AimPlace.X, 1e-5f);
        Assert.Equal(20 / 5120f, camera.AimPlace.Y, 1e-5f);

        game.Update(1);
        Assert.Equal(View.Aiming, camera.Watch());
        Assert.Equal(default, camera.AimPlace);
        Assert.Equal((MathF.PI, 0f), (game.Update(0).Yaw, game.Update(0).Pitch));
    }

    [WithTinyGame]
    public void DoesNotAskWithoutAWorld()
    {
        using var game = new TinyGame();
        var camera = game.Camera();
        game.Stand(default, sight: 1, thing: 0);
        game.Put(0x403004, [0, 0, 0, 0]);
        for (var i = 0; i < 4; i++)
        {
            camera.Watch();
            game.Update(0);
        }
        Assert.Equal(0u, game.Asked().Times);
        Assert.Equal(default, camera.AimPlace);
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
