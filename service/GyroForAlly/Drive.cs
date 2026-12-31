using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;

namespace GyroForAlly;

/// <summary>Does what it reads line by line, and says "ok" after each. For tests that look at the game in between.</summary>
sealed class Drive(FakeController controller, CancellationToken stop)
{
    public const string Words = "turn <right> <up> <seconds> | mouse <right> <down> <seconds> | wait <seconds> | hold | release";

    static readonly TimeSpan step = TimeSpan.FromMilliseconds(20);

    readonly BlockingCollection<string> lines = [];
    VirtualMouse? mouse;
    bool holdTrigger;

    public void Run(TextReader input)
    {
        new Thread(() => ReadLines(input)) { IsBackground = true }.Start();
        try
        {
            while (!lines.IsCompleted && !stop.IsCancellationRequested)
            {
                if (!lines.TryTake(out var line))
                {
                    controller.Rest(step, holdTrigger);
                    continue;
                }
                Do(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
                Console.WriteLine("ok");
            }
        }
        finally
        {
            mouse?.Dispose();
        }
    }

    void ReadLines(TextReader input)
    {
        while (input.ReadLine() is { } line)
            if (line.Trim().Length > 0)
                lines.Add(line);
        lines.CompleteAdding();
    }

    void Do(string[] words)
    {
        switch (words)
        {
            case ["turn", var right, var up, var seconds]:
                controller.Turn(Number(right), Number(up), Time(seconds), holdTrigger);
                break;
            case ["mouse", var right, var down, var seconds]:
                Move((int)Number(right), (int)Number(down), Time(seconds));
                break;
            case ["wait", var seconds]:
                controller.Rest(Time(seconds), holdTrigger);
                break;
            case ["hold"]:
                holdTrigger = true;
                break;
            case ["release"]:
                holdTrigger = false;
                break;
            default:
                throw new FormatException($"unknown: {string.Join(' ', words)}. Known: {Words}");
        }
    }

    void Move(int right, int down, TimeSpan time)
    {
        if (mouse is null)
        {
            mouse = new();
            VirtualMouse.WaitUntilNoticed();
        }
        var (doneRight, doneDown) = (0, 0);
        for (var start = Stopwatch.GetTimestamp(); (doneRight, doneDown) != (right, down); Thread.Sleep(4))
        {
            stop.ThrowIfCancellationRequested();
            var share = Math.Min(1, Stopwatch.GetElapsedTime(start) / time);
            var (nextRight, nextDown) = ((int)(right * share), (int)(down * share));
            mouse.Move(nextRight - doneRight, nextDown - doneDown);
            (doneRight, doneDown) = (nextRight, nextDown);
        }
    }

    static double Number(string word) =>
        double.TryParse(word, CultureInfo.InvariantCulture, out var value) ? value : throw new FormatException($"not a number: {word}");

    static TimeSpan Time(string word) => TimeSpan.FromSeconds(Number(word));
}
