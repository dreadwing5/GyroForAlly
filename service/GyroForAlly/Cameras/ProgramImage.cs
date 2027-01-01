using System.Buffers.Binary;
using System.Text;

namespace GyroForAlly.Cameras;

/// <summary>A copy of a 32-bit game's own program as it lies in memory, to find things in it by name instead of by address, which every version of a game has elsewhere.</summary>
sealed class ProgramImage
{
    readonly uint start;
    readonly byte[] bytes;

    ProgramImage(uint start, byte[] bytes) => (this.start, this.bytes) = (start, bytes);

    /// <summary>Null when it cannot be read.</summary>
    public static ProgramImage? Read(GameMemory memory)
    {
        const int Page = 0x1000;
        var header = new byte[Page];
        if (!memory.TryRead(memory.Start, header))
            return null;
        var at = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(0x3C));
        if (at is <= 0 or > Page - 0x60)
            return null;
        var bytes = new byte[BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(at + 0x50))];
        for (var i = 0; i < bytes.Length; i += Page)
            memory.TryRead(memory.Start + (uint)i, bytes.AsSpan(i, Math.Min(Page, bytes.Length - i))); // NOTE: a page that is not there stays 0
        return new(memory.Start, bytes);
    }

    /// <summary>
    /// The list of functions that every object of this class starts with, so that it tells what an object is. Microsoft's compiler puts the name of the class into the program, a description that points to the name, and in front of the list a pointer to the description.
    /// </summary>
    public uint? FunctionsOf(string className)
    {
        var name = Encoding.ASCII.GetBytes($".?AV{className}@@\0");
        if (IndexOf(name) is not { } nameAt)
            return null;
        var type = start + (uint)nameAt - 8;
        foreach (var reference in PointersTo(type))
        {
            var description = reference - 12;
            if (description < 0 || ReadAt(description) != 0 || ReadAt(description + 4) != 0)
                continue;
            foreach (var before in PointersTo(start + (uint)description))
                return start + (uint)before + 4;
        }
        return null;
    }

    /// <summary>Where these bytes are, null for any. Null when they are not there.</summary>
    public int? IndexOf(ReadOnlySpan<byte?> wanted)
    {
        for (var i = 0; i <= bytes.Length - wanted.Length; i++)
        {
            var same = true;
            for (var k = 0; same && k < wanted.Length; k++)
                same = wanted[k] is not { } value || bytes[i + k] == value;
            if (same)
                return i;
        }
        return null;
    }

    /// <summary>The unused end of a section. Memory comes in whole pages, so behind the last byte of a section there is room that belongs to nothing. Null when it is too short.</summary>
    public uint? RoomBehind(string section, int length)
    {
        const int Page = 0x1000;
        const int Row = 16;
        var header = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0x3C));
        var sections = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(header + 6));
        var first = header + 24 + BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(header + 20));
        var name = Encoding.ASCII.GetBytes(section.PadRight(8, '\0'));
        for (var at = first; at < first + sections * 40; at += 40)
        {
            if (!bytes.AsSpan(at, 8).SequenceEqual(name))
                continue;
            var end = (int)(ReadAt(at + 12) + ReadAt(at + 8) + Row - 1) / Row * Row;
            var pageEnd = (end + Page - 1) / Page * Page;
            return end + length <= Math.Min(pageEnd, bytes.Length) ? start + (uint)end : null;
        }
        return null;
    }

    public ReadOnlySpan<byte> At(uint address, int length) => bytes.AsSpan((int)(address - start), length);

    /// <summary>The function that the call at this place calls.</summary>
    public uint Target(int call) => unchecked(start + (uint)call + 5 + ReadAt(call + 1));

    public uint ReadAt(int index) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(index));

    int? IndexOf(ReadOnlySpan<byte> wanted) => bytes.AsSpan().IndexOf(wanted) is >= 0 and var index ? index : null;

    IEnumerable<int> PointersTo(uint address)
    {
        for (var i = 0; i <= bytes.Length - 4; i += 4)
            if (ReadAt(i) == address)
                yield return i;
    }
}
