using System.Runtime.InteropServices;
using GyroForAlly.Cameras;

namespace GyroForAlly.Tests;

public sealed class TombRaiderMouseTests
{
    const string Up = "80 3d d0 22 f0 00 00 f3 0f 10 8f b0 00 00 00 f3 0f 59 c8 f3 0f 11 4d fc f3 0f 11 4d 08 74 2c 8b 0d 14 fa 47 01 6a 11 e8 aa 07 c3 ff";
    const string Sideways =
        "80 3d d0 22 f0 00 00 f3 0f 10 8f b0 00 00 00 f3 0f 59 c8 f3 0f 11 4d fc f3 0f 11 4d 08 74 2c 8b 0d 14 fa 47 01 6a 10 e8 86 fe c2 ff";
    const string Pictures = "80 3d d0 22 f0 00 00 75 18 84 f6 75 14 c6 05 d0 22 f0 00 01";

    [Fact]
    public void ChangesThreeBytesAndPutsThemBack()
    {
        var game = new Program(Up, Sideways, Pictures);
        var before = game.Copy();
        var mouse = new TombRaiderMouse(game);

        Assert.True(mouse.Set(true));
        Assert.Equal([(0x101E, 0x00), (0x111E, 0x00), (0x120B, 0xEB)], Differences(before, game.Copy()));
        Assert.All(mouse.Describe(), line => Assert.EndsWith(" on", line));

        Assert.True(new TombRaiderMouse(game).Set(false)); // NOTE: after a restart of the service, too
        Assert.Empty(Differences(before, game.Copy()));
    }

    [Theory]
    [InlineData(Up, Sideways)]
    [InlineData(Up, Sideways, Pictures, Pictures)]
    [InlineData(Up, Sideways, "80 3d d0 22 f0 00 00 75 18 84 f6 90 14 c6 05 d0 22 f0 00 01")]
    public void ChangesNothingInAnotherVersion(params string[] code)
    {
        var game = new Program(code);
        var before = game.Copy();
        Assert.False(new TombRaiderMouse(game).Set(true));
        Assert.Empty(Differences(before, game.Copy()));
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
        Assert.Equal((byte)'C', Marshal.ReadByte(address));
        Assert.Equal("code", File.ReadAllText(path));
        Assert.False(Linux.TryWriteCode(Environment.ProcessId, 16, "C"u8));
        File.Delete(path);
    }

    [DllImport("libc")]
    static extern nint mmap(nint address, nuint length, int allowed, int kind, int file, long from);

    static (int, int)[] Differences(byte[] before, byte[] after) =>
        [.. Enumerable.Range(0, before.Length).Where(i => before[i] != after[i]).Select(i => (i, (int)after[i]))];

    /// <summary>A program with pieces of the game's real code in it.</summary>
    sealed class Program : GameMemory
    {
        readonly byte[] bytes = new byte[0x3000];

        public override uint Start => 0x400000;

        public Program(params string[] code)
        {
            "MZ"u8.CopyTo(bytes);
            BitConverter.TryWriteBytes(bytes.AsSpan(0x3C), 0x100);
            BitConverter.TryWriteBytes(bytes.AsSpan(0x150), bytes.Length);
            for (var i = 0; i < code.Length; i++)
                Convert.FromHexString(code[i].Replace(" ", "")).CopyTo(bytes, 0x1000 + i * 0x100);
        }

        public byte[] Copy() => [.. bytes];

        public override bool TryRead(uint address, Span<byte> answer) => bytes.AsSpan((int)(address - Start), answer.Length).TryCopyTo(answer);

        public override bool TryWrite(uint address, ReadOnlySpan<byte> data) => false;

        public override bool TryWriteCode(uint address, byte value)
        {
            bytes[address - Start] = value;
            return true;
        }
    }
}
