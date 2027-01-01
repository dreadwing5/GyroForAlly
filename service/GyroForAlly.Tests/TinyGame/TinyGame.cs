using System.Buffers.Binary;
using System.Diagnostics;
using System.Numerics;
using System.Text;
using GyroForAlly.Cameras;

namespace GyroForAlly.Tests;

/// <summary>A running 32-bit program with as much of Tomb Raider in its memory as the camera needs. Cameras 0 and 2 follow Lara, 1 and 3 aim.</summary>
sealed class TinyGame : IDisposable
{
    const uint Start = 0x400000;
    const uint Follows = 0x402204;
    const uint Aims = 0x402244;
    const uint Cameras = 0x50C000;

    static readonly Lazy<string?> program = new(Compile);

    readonly Process process;

    public ProcessMemory Memory { get; }

    public static bool CanRun => program.Value is not null;

    public TinyGame()
    {
        process = Process.Start(new ProcessStartInfo(program.Value!) { RedirectStandardInput = true, RedirectStandardOutput = true })!;
        var update = BinaryPrimitives.ReadUInt32LittleEndian(Read(4)); // NOTE: it answers once its memory is there
        var ray = BinaryPrimitives.ReadUInt32LittleEndian(Read(4));
        Memory = new(process.Id, Start);

        Put(Start, "MZ"u8);
        Put(Start + 0x3C, 0x100);
        Put(Start + 0x100, "PE\0\0"u8);
        Put(Start + 0x106, [2, 0]);
        Put(Start + 0x114, [0xE0, 0]);
        Put(Start + 0x150, 0x4000);
        Section(0, ".text", at: 0x1000, length: 0x123);
        Section(1, ".data", at: 0x3000, length: 0x20);
        Put(0x401003, [0xA1, 0, 0x30, 0x40, 0, 0x85, 0xC0, 0x75, 0x21, 0x68, 0x20, 0x52, 0x08, 0x00]);
        Put(0x401020, [0x8B, 0x0D, 0x04, 0x30, 0x40, 0, 0x50, 0x0F, 0x14, 0xD0, 0x8D, 0x85, 0x70, 0xFF, 0xFF, 0xFF, 0xF3, 0x0F, 0x10, 0x46, 0x44]);
        Put(0x401040, [0x8B, 0x49, 0x10, 0xE8, 0, 0, 0, 0, 0x83, 0x7D, 0x94, 0x00, 0x8B, 0xCE, 0x6A, 0x01, 0x6A, 0x00]);
        Put(0x401044, unchecked(ray - 0x401048));
        Put(0x401060, [0x69, 0xB7, 0xC8, 1, 0, 0, 0xD0, 0, 0, 0, 0xF3, 0x0F, 0x10, 0x97, 0xD0, 0x0D, 0, 0, 0x81, 0xC6, 0, 0, 0x60, 0]);
        Put(0x403004, 0x500000); // NOTE: the world, and things from 600000 on
        Put(0x500010, 0x500777);
        Class("ExplorationCameraController", name: 0x402008, description: 0x402100, Follows, update);
        Class("AimCameraController", name: 0x402048, description: 0x402140, Aims, update);
        for (var i = 0u; i < 4; i++)
            Put(Cameras + i * 0x1000, i % 2 == 0 ? Follows : Aims);
    }

    public TombRaiderCamera Camera() => new(() => Memory);

    /// <summary>What the service has written so far: how far the hands turned to the side.</summary>
    public int Total => Memory.TryRead(0x403024, out int total) ? total : 0;

    /// <summary>The game updates this camera once.</summary>
    public (float Yaw, float Pitch, int Calls) Update(byte camera)
    {
        process.StandardInput.BaseStream.Write([camera]);
        process.StandardInput.BaseStream.Flush();
        var answer = Read(16);
        Assert.Equal(1, BitConverter.ToInt32(answer, 12)); // NOTE: the game's own function got what the game gave it
        return (BitConverter.ToSingle(answer, 0), BitConverter.ToSingle(answer, 4), BitConverter.ToInt32(answer, 8));
    }

    public void Look(byte camera, float yaw, float pitch)
    {
        var (yawAt, pitchAt) = camera % 2 == 0 ? (0xD38u, 0xD50u) : (0x7F8u, 0x810u);
        Memory.TryWrite(Cameras + camera * 0x1000u + yawAt, yaw);
        Memory.TryWrite(Cameras + camera * 0x1000u + pitchAt, pitch);
    }

    public (float Yaw, float Pitch) Direction(byte camera)
    {
        var (yawAt, pitchAt) = camera % 2 == 0 ? (0xD38u, 0xD50u) : (0x7F8u, 0x810u);
        Memory.TryRead(Cameras + camera * 0x1000u + yawAt, out float yaw);
        Memory.TryRead(Cameras + camera * 0x1000u + pitchAt, out float pitch);
        return (yaw, pitch);
    }

    /// <summary>What the line of sight was asked: how often, by whom, for what, without whom, from where and to where.</summary>
    public (uint Times, uint World, uint Mask, uint Ignored, Vector3 From, Vector3 To) Asked()
    {
        Memory.TryRead(0x500100, out (uint, uint, uint, uint) words);
        Memory.TryRead(0x500110, out Vector3 from);
        Memory.TryRead(0x50011C, out Vector3 to);
        return (words.Item1, words.Item2, words.Item3, words.Item4, from, to);
    }

    /// <summary>This camera stands here and follows the thing with this number.</summary>
    public void Stand(byte camera, Vector3 place, uint thing)
    {
        Memory.TryWrite(Cameras + camera * 0x1000u + (camera % 2 == 0 ? 0x970u : 0x2A0u), place);
        Memory.TryWrite(Cameras + camera * 0x1000u + 0x1C8, thing);
    }

    public void Zoom(byte camera, float degrees) => Memory.TryWrite(Cameras + camera * 0x1000u + 0x588, float.DegreesToRadians(degrees));

    public void Place(uint thing, Vector3 place) => Memory.TryWrite(0x600000 + thing * 0xD0, place);

    /// <summary>What the line of sight will find: something after this part of the way.</summary>
    public void Show(float part) => Memory.TryWrite(0x500200, part);

    public void Put(uint address, ReadOnlySpan<byte> data) => Assert.True(Memory.TryWriteCode(address, data));

    public void Dispose()
    {
        process.Kill();
        process.WaitForExit();
        process.Dispose();
    }

    void Put(uint address, uint value) => Put(address, BitConverter.GetBytes(value));

    void Section(uint number, string name, uint at, uint length)
    {
        var entry = Start + 0x100 + 24 + 0xE0 + number * 40;
        Put(entry, Encoding.ASCII.GetBytes(name));
        Put(entry + 8, length);
        Put(entry + 12, at);
    }

    void Class(string className, uint name, uint description, uint functions, uint update)
    {
        Put(name, Encoding.ASCII.GetBytes($".?AV{className}@@"));
        Put(description + 12, name - 8);
        Put(functions - 4, description);
        Put(functions + 16, update);
    }

    byte[] Read(int length)
    {
        var bytes = new byte[length];
        process.StandardOutput.BaseStream.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>Null without a compiler that can make 32-bit programs.</summary>
    static string? Compile()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "TinyGame", "game.c");
        var program = Path.Combine(AppContext.BaseDirectory, "TinyGame", "game");
        try
        {
            using var compiler = Process.Start(
                "gcc",
                $"-m32 -O2 -msse2 -ffreestanding -nostdlib -static -fno-pic -no-pie -fno-stack-protector -o \"{program}\" \"{source}\""
            );
            compiler.WaitForExit();
            return compiler.ExitCode == 0 ? program : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}

sealed class WithTinyGame : FactAttribute
{
    public WithTinyGame()
    {
        if (!TinyGame.CanRun)
            Skip = "needs gcc for 32-bit programs";
    }
}
