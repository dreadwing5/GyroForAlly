using System.Diagnostics;
using System.Globalization;

namespace GyroForAlly.Aiming;

/// <summary>
/// Follows which game gets the input in Gaming Mode. While Steam's own menu is open there is none, so the gyro rests. On the desktop there is no answer.
/// </summary>
sealed class GameInFront : IDisposable
{
    const string Property = "GAMESCOPE_FOCUSED_APP";
    const int Steam = 769;

    static readonly TimeSpan beforeTryingAgain = TimeSpan.FromSeconds(5);

    readonly ManualResetEventSlim ended = new();
    readonly Lock guard = new();
    Process? xprop;
    volatile int number;
    bool isFollowing;

    /// <summary>The game's number in Steam, 0 if there is none. Starts to look when it is asked for the first time.</summary>
    public int Number
    {
        get
        {
            if (!isFollowing)
            {
                isFollowing = true;
                new Thread(Follow) { IsBackground = true }.Start();
            }
            return number;
        }
    }

    internal static int Read(string line) =>
        line.StartsWith(Property + "(", StringComparison.Ordinal)
        && int.TryParse(line[(line.IndexOf('=') + 1)..].Split(',')[0], CultureInfo.InvariantCulture, out var value)
        && value != Steam
            ? value
            : 0;

    void Follow()
    {
        var hasComplained = false;
        do
        {
            try
            {
                if (Start() is not { } process)
                    return;
                while (process.StandardOutput.ReadLine() is { } line)
                    number = Read(line);
                process.WaitForExit();
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException)
            {
                if (!hasComplained)
                    Log.Say($"cannot see which game is in front: {e.Message}");
                hasComplained = true;
            }
            number = 0;
        } while (!ended.Wait(beforeTryingAgain));
    }

    Process? Start()
    {
        var start = new ProcessStartInfo("xprop", ["-root", "-spy", Property]) { RedirectStandardOutput = true, RedirectStandardError = true };
        start.Environment.TryAdd("DISPLAY", ":0");
        lock (guard)
        {
            if (ended.IsSet)
                return null;
            xprop?.Dispose();
            xprop = Process.Start(start)!;
            xprop.BeginErrorReadLine(); // NOTE: thrown away; on the desktop it only says that there is no display
            return xprop;
        }
    }

    public void Dispose()
    {
        lock (guard)
        {
            ended.Set();
            if (xprop is { HasExited: false })
                xprop.Kill();
        }
    }
}
