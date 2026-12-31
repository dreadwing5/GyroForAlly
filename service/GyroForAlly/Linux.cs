using System.Runtime.InteropServices;

namespace GyroForAlly;

/// <summary>The few system calls that .NET has no own way for.</summary>
static unsafe partial class Linux
{
    public const short Readable = 1;

    const int WriteOnly = 1;
    const int NonBlocking = 0x800;
    const int CloseOnExec = 0x80000;
    const int NotPermitted = 1;
    const int Terminate = 15;
    const int Interrupted = 4;
    const int TryAgain = 11;
    const int NoAccess = 13;

    [StructLayout(LayoutKind.Sequential)]
    public struct Watch
    {
        public int Handle;
        public short Wanted;
        public short Happened;
    }

    public static int OpenToRead(string path) => Open(path, NonBlocking);

    public static int OpenToWrite(string path) => Open(path, WriteOnly);

    /// <summary>How many bytes were read, 0 if nothing is waiting. Throws when the device is gone.</summary>
    public static int Read(int handle, Span<byte> buffer)
    {
        fixed (byte* start = buffer)
        {
            var count = read(handle, start, (nuint)buffer.Length);
            if (count >= 0)
                return (int)count;
        }
        return Marshal.GetLastPInvokeError() is TryAgain or Interrupted ? 0 : throw Error("read");
    }

    public static void Write(int handle, ReadOnlySpan<byte> data)
    {
        fixed (byte* start = data)
            if (write(handle, start, (nuint)data.Length) != data.Length)
                throw Error("write");
    }

    /// <summary>False when the other program does not have that memory, or is gone.</summary>
    public static bool TryReadMemory(int process, nuint address, Span<byte> answer)
    {
        fixed (byte* start = answer)
        {
            var (here, there) = (new Piece(start, answer.Length), new Piece((byte*)address, answer.Length));
            return process_vm_readv(process, &here, 1, &there, 1, 0) == answer.Length;
        }
    }

    /// <summary>False when the other program does not have that memory, or is gone.</summary>
    public static bool TryWriteMemory(int process, nuint address, ReadOnlySpan<byte> data)
    {
        fixed (byte* start = data)
        {
            var (here, there) = (new Piece(start, data.Length), new Piece((byte*)address, data.Length));
            return process_vm_writev(process, &here, 1, &there, 1, 0) == data.Length;
        }
    }

    /// <summary>Changes a program's own code, which no other way of writing may touch. Its file stays as it is: Linux gives that program a copy of the page.</summary>
    public static bool TryWriteCode(int process, nuint address, ReadOnlySpan<byte> data)
    {
        try
        {
            using var memory = File.OpenHandle($"/proc/{process}/mem", FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            RandomAccess.Write(memory, data, (long)address);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Asks a program to stop.</summary>
    public static void End(int process) => _ = kill(process, Terminate);

    public static void Close(int handle) => _ = close(handle);

    /// <summary>Asks a device for data. The request number must match the length of the answer.</summary>
    public static void Ask(int handle, uint request, Span<byte> answer)
    {
        fixed (byte* start = answer)
            if (ioctl(handle, request, start) < 0)
                throw Error("ioctl");
    }

    /// <summary>Gives a device a number.</summary>
    public static void Tell(int handle, uint request, int value)
    {
        if (ioctl(handle, request, (byte*)value) < 0)
            throw Error("ioctl");
    }

    public static void Wait(Span<Watch> watches, int milliseconds)
    {
        fixed (Watch* start = watches)
        {
            if (poll(start, (nuint)watches.Length, milliseconds) >= 0)
                return;
        }
        if (Marshal.GetLastPInvokeError() != Interrupted)
            throw Error("poll");
        foreach (ref var watch in watches)
            watch.Happened = 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    readonly struct Piece(byte* start, int length)
    {
        readonly byte* start = start;
        readonly nuint length = (nuint)length;
    }

    static int Open(string path, int flags)
    {
        var handle = open(path, flags | CloseOnExec);
        if (handle >= 0)
            return handle;
        throw Marshal.GetLastPInvokeError() is NoAccess or NotPermitted ? new UnauthorizedAccessException($"no permission for {path}") : Error($"open {path}");
    }

    static IOException Error(string what) => new($"{what}: {Marshal.GetLastPInvokeErrorMessage()}");

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int open(string path, int flags);

    [LibraryImport("libc", SetLastError = true)]
    private static partial nint read(int handle, byte* buffer, nuint count);

    [LibraryImport("libc", SetLastError = true)]
    private static partial nint write(int handle, byte* buffer, nuint count);

    [LibraryImport("libc")]
    private static partial int kill(int process, int signal);

    [LibraryImport("libc")]
    private static partial int close(int handle);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int ioctl(int handle, nuint request, byte* data);

    [LibraryImport("libc")]
    private static partial nint process_vm_readv(int process, Piece* here, nuint hereCount, Piece* there, nuint thereCount, nuint flags);

    [LibraryImport("libc")]
    private static partial nint process_vm_writev(int process, Piece* here, nuint hereCount, Piece* there, nuint thereCount, nuint flags);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int poll(Watch* watches, nuint count, int milliseconds);
}
