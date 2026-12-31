namespace GyroForAlly.Aiming;

/// <summary>Moves the mouse for the game in front, if there are settings for it.</summary>
sealed class Aimer(Func<int> gameInFront, Games games, Func<VirtualMouse> createMouse) : IDisposable
{
    readonly Dictionary<string, Motion> motions = [];
    Aim aim = new();
    string? lastDevice;
    int lastGame;
    int failedGame;
    VirtualMouse? mouse;

    /// <summary>
    /// Takes in a reading. False when the game is not ours. If it is, nobody else may get the motion, or a mod in the game would turn the camera a second time.
    /// </summary>
    public bool TryTake(string device, Pad pad, in Sample sample)
    {
        if (!motions.TryGetValue(device, out var motion))
            motions[device] = motion = new();
        // NOTE: in every game, so that the bias is known before it is needed.
        var seconds = motion.Take(sample);

        var game = gameInFront();
        if (game != lastGame || device != lastDevice)
            (aim, lastGame, lastDevice) = (new(), game, device);
        if (games.For(game) is not { } settings || !HasMouse())
            return false;
        if (seconds > 0)
        {
            var (right, down) = aim.Take(motion, pad, seconds, settings);
            mouse!.Move(right, down);
        }
        return true;
    }

    bool HasMouse()
    {
        if (mouse is not null)
            return true;
        if (failedGame == lastGame)
            return false;
        try
        {
            mouse = createMouse();
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Say($"no mouse, so no gyro in game {lastGame}: {e.Message}");
            failedGame = lastGame;
            return false;
        }
    }

    public void Dispose() => mouse?.Dispose();
}
