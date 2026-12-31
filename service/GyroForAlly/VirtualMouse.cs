using System.Buffers.Binary;
using System.Text;
using GyroForAlly.Controllers;

namespace GyroForAlly;

/// <summary>A mouse that exists only in software. Every program sees it like a real one.</summary>
sealed class VirtualMouse : IDisposable
{
    const uint Create = 0x5501;
    const uint Destroy = 0x5502;
    const uint Setup = 0x405C5503;
    const uint AllowKind = 0x40045564;
    const uint AllowKey = 0x40045565;
    const uint AllowMovement = 0x40045566;
    const int LeftButton = 0x110;
    const int SetupLength = 92;
    const ushort VirtualBus = 6;
    const ushort MovementKind = 2;
    const ushort X = 0;
    const ushort Y = 1;

    /// <summary>How long the desktop or Gaming Mode takes to notice a new mouse.</summary>
    static readonly TimeSpan timeToBeNoticed = TimeSpan.FromSeconds(1.5);

    readonly int handle = Linux.OpenToWrite("/dev/uinput");

    /// <param name="vendor">Only for tests: it decides who may read the mouse.</param>
    public VirtualMouse(ushort vendor = 0)
    {
        Linux.Tell(handle, AllowKind, InputEvent.Key);
        Linux.Tell(handle, AllowKey, LeftButton); // NOTE: without a button it does not count as a mouse
        Linux.Tell(handle, AllowKind, MovementKind);
        Linux.Tell(handle, AllowMovement, X);
        Linux.Tell(handle, AllowMovement, Y);

        Span<byte> setup = stackalloc byte[SetupLength];
        setup.Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(setup, VirtualBus);
        BinaryPrimitives.WriteUInt16LittleEndian(setup[2..], vendor);
        Encoding.ASCII.GetBytes("GyroForAlly Mouse", setup[8..]);
        Linux.Ask(handle, Setup, setup);
        Linux.Tell(handle, Create, 0);
    }

    public static void WaitUntilNoticed() => Thread.Sleep(timeToBeNoticed);

    public void Move(int right, int down)
    {
        if (right == 0 && down == 0)
            return;
        Span<byte> events = stackalloc byte[3 * InputEvent.Length];
        events.Clear();
        Write(events, MovementKind, X, right);
        Write(events[InputEvent.Length..], MovementKind, Y, down);
        Write(events[(2 * InputEvent.Length)..], InputEvent.Sync, 0, 0);
        Linux.Write(handle, events);
    }

    public void Dispose()
    {
        Linux.Tell(handle, Destroy, 0);
        Linux.Close(handle);
    }

    static void Write(Span<byte> place, ushort kind, ushort code, int value)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(place[16..], kind);
        BinaryPrimitives.WriteUInt16LittleEndian(place[18..], code);
        BinaryPrimitives.WriteInt32LittleEndian(place[20..], value);
    }
}
