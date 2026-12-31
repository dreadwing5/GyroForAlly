using System.Buffers.Binary;
using System.Globalization;

namespace GyroForAlly.Cameras;

/// <summary>The memory of a game that runs in Proton. Linux allows this for programs of the same user.</summary>
sealed class ProcessMemory(int process, uint start) : GameMemory
{
    const int LongestShownName = 15;
    const int HeaderLength = 0x400;
    const ushort IsLibrary = 0x2000;

    public override uint Start => start;

    public override bool TryRead(uint address, Span<byte> answer) => Linux.TryReadMemory(process, address, answer);

    public override bool TryWrite(uint address, ReadOnlySpan<byte> data) => Linux.TryWriteMemory(process, address, data);

    public override bool TryWriteCode(uint address, ReadOnlySpan<byte> data) => Linux.TryWriteCode(process, address, data);

    /// <summary>Null when the game does not run, or has not got far enough yet.</summary>
    public static ProcessMemory? Find(string program)
    {
        var name = program[..Math.Min(program.Length, LongestShownName)];
        foreach (var folder in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(folder), CultureInfo.InvariantCulture, out var process))
                continue;
            try
            {
                if (File.ReadAllText($"{folder}/comm").TrimEnd() == name && FindStart(process) is { } start)
                    return new(process, start);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // NOTE: that program has just ended, or belongs to somebody else.
            }
        }
        return null;
    }

    /// <summary>Wine loads the game and its libraries in the same way. The game is the one that is not a library.</summary>
    static uint? FindStart(int process)
    {
        Span<byte> header = stackalloc byte[HeaderLength];
        foreach (var line in File.ReadLines($"/proc/{process}/maps"))
        {
            if (!uint.TryParse(line[..line.IndexOf('-')], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var start))
                break; // NOTE: they are in order, and a 32-bit program ends at 4 GB
            if (Linux.TryReadMemory(process, start, header) && IsProgram(header))
                return start;
        }
        return null;
    }

    static bool IsProgram(ReadOnlySpan<byte> header)
    {
        if (!header.StartsWith("MZ"u8))
            return false;
        var at = BinaryPrimitives.ReadInt32LittleEndian(header[0x3C..]);
        return at is > 0 and < HeaderLength - 0x18
            && header[at..].StartsWith("PE\0\0"u8)
            && (BinaryPrimitives.ReadUInt16LittleEndian(header[(at + 0x16)..]) & IsLibrary) == 0;
    }
}
