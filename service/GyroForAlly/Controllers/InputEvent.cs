using System.Buffers.Binary;

namespace GyroForAlly.Controllers;

/// <summary>One event as the kernel writes it.</summary>
readonly ref struct InputEvent(ReadOnlySpan<byte> data)
{
    public const int Length = 24;
    public const ushort Sync = 0;
    public const ushort Key = 1;

    readonly ReadOnlySpan<byte> data = data;

    public ushort Kind => BinaryPrimitives.ReadUInt16LittleEndian(data[16..]);
    public ushort Code => BinaryPrimitives.ReadUInt16LittleEndian(data[18..]);
    public int Value => BinaryPrimitives.ReadInt32LittleEndian(data[20..]);
}
