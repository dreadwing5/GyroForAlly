using GyroForAlly.Cameras;

namespace GyroForAlly.Aiming;

/// <summary>Turns the camera of the game in front, if there are settings for it.</summary>
sealed class Aimer(Func<int> gameInFront, Games games, Func<VirtualMouse> createMouse, Func<int, GameCamera?>? cameraFor = null) : IDisposable
{
    readonly Func<int, GameCamera?> cameraFor = cameraFor ?? GameCamera.For;
    readonly Dictionary<string, Motion> motions = [];
    Aim aim = new();
    string? lastDevice;
    int lastGame;
    int failedGame;
    GameCamera? camera;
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
        if (game != lastGame)
            camera = cameraFor(game);
        if (game != lastGame || device != lastDevice)
            (aim, lastGame, lastDevice) = (new(), game, device);
        if (games.For(game) is not { } settings)
            return false;
        if (settings.Camera == CameraWay.Game && camera is not null)
        {
            // NOTE: no mouse as a way out. The two have different speeds, and changing between them in a fight is worse than a pause.
            if (seconds > 0 && aim.Turn(motion, pad, seconds, settings) is { } turn)
                camera.Turn(turn.X, turn.Y);
            return true;
        }
        if (!HasMouse())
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
