using GyroForAlly.Cameras;

namespace GyroForAlly.Aiming;

/// <summary>Turns the camera of the game in front, if we know that game and there are settings for it.</summary>
/// <param name="showCrosshair">Called with every change; null hides it.</param>
sealed class Aimer(Func<int> gameInFront, Games games, Func<int, GameCamera?>? cameraFor = null, Action<GameSettings?>? showCrosshair = null)
{
    const int SamplesBetweenLooks = 5; // NOTE: 0.02 to 0.04 s

    readonly Func<int, GameCamera?> cameraFor = cameraFor ?? GameCamera.For;
    readonly Dictionary<string, Motion> motions = [];
    Aim aim = new();
    string? lastDevice;
    int lastGame;
    int gameOfCamera;
    GameCamera? camera;
    Crosshair? shown;
    bool watches;
    View view;
    int samples;

    public void Take(string device, Pad pad, in Sample sample)
    {
        if (!motions.TryGetValue(device, out var motion))
            motions[device] = motion = new();
        // NOTE: in every game, so that the bias is known before it is needed.
        var seconds = motion.Take(sample);

        var game = gameInFront();
        if (game != lastGame || device != lastDevice)
            (aim, lastGame, lastDevice) = (new(), game, device);
        // NOTE: 0 is Steam's own menu. The camera stays known behind it, or the gyro would come back late.
        if (game != 0 && game != gameOfCamera)
            (camera, gameOfCamera) = (cameraFor(game), game);
        var settings = game == 0 || camera is null ? null : games.For(game);
        if (settings is null)
            Rest();
        else if (++samples % SamplesBetweenLooks == 0)
            Look(settings);
        if (camera is null || settings is null || seconds <= 0)
            return;
        if (aim.Turn(motion, pad, seconds, settings, view == View.Aiming, camera.Zoom) is { } turn)
            camera.Turn(turn.X, turn.Y);
    }

    /// <summary>The gyro has nothing to do here, or no motion comes any more. Nobody else would hide the crosshair.</summary>
    public void Rest()
    {
        if (watches)
            camera?.Rest();
        (watches, view) = (false, View.Nothing);
        Show(null, null);
    }

    void Look(GameSettings settings)
    {
        if (camera is null)
            return;
        var crosshair = settings.Crosshair;
        var hasCrosshair = crosshair.Shape != CrosshairShape.None;
        view = camera.Watch(hasCrosshair && crosshair.KeepTarget);
        watches = true;
        Show(hasCrosshair && (view == View.Walking || (view == View.Aiming && crosshair.WhileAiming)) ? crosshair : null, settings);
    }

    void Show(Crosshair? crosshair, GameSettings? settings)
    {
        if (crosshair == shown)
            return;
        shown = crosshair;
        showCrosshair?.Invoke(crosshair is null ? null : settings);
    }
}
