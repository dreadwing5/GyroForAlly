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
    public int? IndexOf(ReadOnlySpan<byte?> wanted, int from = 0)
    {
        for (var i = from; i <= bytes.Length - wanted.Length; i++)
        {
            var same = true;
            for (var k = 0; same && k < wanted.Length; k++)
                same = wanted[k] is not { } value || bytes[i + k] == value;
            if (same)
                return i;
        }
        return null;
    }

    /// <summary>The address of the only place with these bytes. Null when there is none, or more than one.</summary>
    public uint? AddressOfOnly(ReadOnlySpan<byte?> wanted)
    {
        if (IndexOf(wanted) is not { } index || IndexOf(wanted, index + 1) is not null)
            return null;
        return start + (uint)index;
    }

    public uint ReadAt(int index) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(index));

    int? IndexOf(ReadOnlySpan<byte> wanted) => bytes.AsSpan().IndexOf(wanted) is >= 0 and var index ? index : null;

    IEnumerable<int> PointersTo(uint address)
    {
        for (var i = 0; i <= bytes.Length - 4; i += 4)
            if (ReadAt(i) == address)
                yield return i;
    }
}
