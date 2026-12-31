using System.Buffers.Binary;
using System.Diagnostics;
using GyroForAlly.Controllers;

namespace GyroForAlly;

/// <summary>
/// Writes down what the controller sends while somebody plays, and changes nothing. Each entry is the time in microseconds, 8 bytes, and a report of 64.
/// </summary>
static class Recorder
{
    public const int ReportLength = 64;
    public const int EntryLength = sizeof(ulong) + ReportLength;

    const int LongestWaitMs = 500;

    public static int Run(string path, CancellationToken stop)
    {
        var known = new Dictionary<string, Controller>();
        var found = new Finder().FindNew(known).ToList();
        var controller = found.OfType<DeckController>().FirstOrDefault();
        foreach (var other in found)
            other.Close();
        if (controller is null)
        {
            Log.Say("no controller to record");
            return 1;
        }

        var handle = Linux.OpenToRead(controller.Device);
        using var file = File.Create(path);
        Span<byte> entry = stackalloc byte[EntryLength];
        Linux.Watch[] watches = [new() { Handle = handle, Wanted = Linux.Readable }];
        var count = 0;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                Linux.Wait(watches, LongestWaitMs);
                while (Linux.Read(handle, entry[sizeof(ulong)..]) == ReportLength)
                {
                    BinaryPrimitives.WriteUInt64LittleEndian(entry, (ulong)Stopwatch.GetElapsedTime(0).TotalMicroseconds);
                    file.Write(entry);
                    count++;
                }
            }
        }
        finally
        {
            Linux.Close(handle);
            Log.Say($"{count} reports in {path}");
        }
        return 0;
    }
}
