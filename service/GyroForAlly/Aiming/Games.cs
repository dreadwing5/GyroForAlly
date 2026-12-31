using System.Diagnostics;

namespace GyroForAlly.Aiming;

/// <summary>The settings files, one for each game, named after its number in Steam: 203160.ini. Saved changes count at once.</summary>
sealed class Games(string folder)
{
    static readonly TimeSpan betweenLooks = TimeSpan.FromSeconds(0.5);

    int game;
    long lastLook;
    DateTime lastChange;
    GameSettings? settings;

    /// <summary>~/.config/gyro-for-ally/games</summary>
    public static string UsualFolder =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "gyro-for-ally",
            "games"
        );

    /// <summary>Null when the gyro has nothing to do in this game.</summary>
    public GameSettings? For(int wanted)
    {
        if (wanted != game)
            (game, lastLook, lastChange, settings) = (wanted, 0, default, null);
        if (game != 0 && (lastLook == 0 || Stopwatch.GetElapsedTime(lastLook) >= betweenLooks))
            Look();
        return settings is { Enabled: true } ? settings : null;
    }

    void Look()
    {
        lastLook = Stopwatch.GetTimestamp();
        var path = Path.Combine(folder, $"{game}.ini");
        try
        {
            if (!File.Exists(path))
            {
                (lastChange, settings) = (default, null);
                return;
            }
            var change = File.GetLastWriteTimeUtc(path);
            if (change == lastChange)
                return;
            lastChange = change;
            settings = GameSettings.Parse(File.ReadAllText(path));
            Log.Say($"game {game}: {settings}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
        {
            // NOTE: what counted before goes on, so that a typing mistake does not switch the gyro off in a fight.
            Log.Say($"{path}: {e.Message}");
        }
    }
}
