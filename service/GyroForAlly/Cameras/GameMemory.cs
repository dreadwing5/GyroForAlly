using System.Runtime.InteropServices;

namespace GyroForAlly.Cameras;

/// <summary>The memory of a 32-bit game.</summary>
abstract class GameMemory
{
    /// <summary>Where the game's own program starts.</summary>
    public abstract uint Start { get; }

    /// <summary>False when nothing is there, or the game is gone.</summary>
    public abstract bool TryRead(uint address, Span<byte> answer);

    public abstract bool TryWrite(uint address, ReadOnlySpan<byte> data);

    /// <summary>For the game's own code and constants, which <see cref="TryWrite(uint, ReadOnlySpan{byte})"/> cannot change.</summary>
    public abstract bool TryWriteCode(uint address, ReadOnlySpan<byte> data);

    public bool TryRead<T>(uint address, out T value)
        where T : unmanaged
    {
        value = default;
        return TryRead(address, MemoryMarshal.AsBytes(new Span<T>(ref value)));
    }

    public bool TryWrite<T>(uint address, T value)
        where T : unmanaged => TryWrite(address, MemoryMarshal.AsBytes(new ReadOnlySpan<T>(in value)));
}
