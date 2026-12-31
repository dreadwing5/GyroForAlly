using System.Buffers.Binary;
using System.Text;
using GyroForAlly.Aiming;
using GyroForAlly.Cameras;

namespace GyroForAlly.Tests;

public sealed class TombRaiderCameraTests
{
    const float Near = 0.001f;

    readonly FakeGame game = new();

    TombRaiderCamera Camera => new(() => game);

    [Fact]
    public void TurnsTheCameraThatFollowsLara()
    {
        var camera = game.Add(owner: 0, list: 0, FakeGame.Follows);
        game.Set(camera + 0xD38, 1f);
        game.Set(camera + 0xD50, 0.1f);

        Assert.True(Camera.Turn(10, 5));

        Assert.Equal(1 - float.DegreesToRadians(10), game.Get(camera + 0xD38), Near);
        Assert.Equal(0.1f - float.DegreesToRadians(5), game.Get(camera + 0xD50), Near);
    }

    [Fact]
    public void FindsTheNewCameraEachTimeLaraAims()
    {
        var camera = Camera;
        Assert.False(camera.Turn(10, 0));

        var aims = game.Add(owner: 3, list: 4, FakeGame.Aims);
        Assert.True(camera.Turn(10, 0));
        Assert.Equal(-float.DegreesToRadians(10), game.Get(aims + 0x7F8), Near);
    }

    [Fact]
    public void LeavesAllOtherCamerasAlone()
    {
        var other = game.Add(owner: 0, list: 1, functions: 0x401234);
        Assert.False(Camera.Turn(10, 10));
        Assert.Equal(0, game.Get(other + 0xD38));
        Assert.Equal(0, game.Get(other + 0x7F8));
    }

    [Theory]
    [InlineData(1.3f, -30, 1.4f)]
    [InlineData(-1.3f, 30, -1.4f)]
    [InlineData(1.5f, -30, 1.5f)] // NOTE: the game went further by itself, so it is not pulled back
    [InlineData(1.5f, 10, 1.3255f)]
    public void DoesNotTipOver(float pitch, float up, float expected)
    {
        var camera = game.Add(owner: 0, list: 0, FakeGame.Follows);
        game.Set(camera + 0xD50, pitch);
        Camera.Turn(0, up);
        Assert.Equal(expected, game.Get(camera + 0xD50), Near);
    }

    [Fact]
    public void SaysNoWhenTheGameIsUnknownOrGone()
    {
        Assert.False(new TombRaiderCamera(() => null).Turn(10, 0));

        game.Add(owner: 0, list: 0, FakeGame.Follows);
        var camera = Camera;
        Assert.True(camera.Turn(10, 0));
        game.HasEnded = true;
        Assert.False(camera.Turn(10, 0));
    }

    [Fact]
    public void TheHandsTurnTheCameraWithoutAMouse()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        File.WriteAllText(Path.Combine(folder, "203160.ini"), "[Gyro]\nSensitivity=2\n[Button]\nMode=Always\n[Output]\nCamera=Game");
        var follows = game.Add(owner: 0, list: 0, FakeGame.Follows);
        using var aimer = new Aimer(() => 203160, new(folder), () => throw new InvalidOperationException("no mouse wanted"), _ => Camera);

        const int Resting = 750;
        for (var i = 0; i < Resting + 250; i++)
        {
            var speed = i < Resting ? 0 : 30 * Math.PI / 2 * Math.Sin(Math.PI * (i - Resting) / 250);
            // NOTE: the sensors tremble, or a turn could pass for rest.
            Axes turning = new(i % 2 * 0.05, i % 3 * 0.03 - speed, 0);
            Assert.True(aimer.TryTake("test", default, new((ulong)i * 4000, new(0, 1, 0), turning)));
        }

        Assert.InRange(float.RadiansToDegrees(game.Get(follows + 0xD38)), -61, -55); // NOTE: 30 degrees of the hands, twice. Tightening and smoothing take a little at both ends
        Directory.Delete(folder, recursive: true);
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

        public override bool TryWriteCode(uint address, byte value) => TryWrite(address, [value]);

        void AddClass(string className, uint name, uint description, uint functions)
        {
            Encoding.ASCII.GetBytes($".?AV{className}@@").CopyTo(bytes, name);
            Put(description + 12, name - 8);
            Put(functions - 4, description);
        }

        void Put(uint address, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan((int)address), value);
    }
}
