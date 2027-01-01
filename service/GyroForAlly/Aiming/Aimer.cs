using System.Numerics;
using GyroForAlly.Cameras;

namespace GyroForAlly.Aiming;

/// <summary>Turns the camera of the game in front, if we know that game and there are settings for it.</summary>
/// <param name="showCrosshair">Called with every change; null hides it.</param>
sealed class Aimer(Func<int> gameInFront, Games games, Func<int, GameCamera?>? cameraFor = null, Action<GameSettings?, Vector2>? showCrosshair = null)
{
    const int SamplesBetweenLooks = 5; // NOTE: 0.02 to 0.04 s
    const float SmallestMove = 1 / 540f; // NOTE: 2 pixels on a screen of 1080

    readonly Func<int, GameCamera?> cameraFor = cameraFor ?? GameCamera.For;
    readonly Dictionary<string, Motion> motions = [];
    Aim aim = new();
    string? lastDevice;
    int lastGame;
    int gameOfCamera;
    GameCamera? camera;
    Crosshair? shown;
    Vector2 shownAt;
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
        if (settings is null || ++samples % SamplesBetweenLooks == 0)
            ShowCrosshair(settings);
        if (camera is null || settings is null || seconds <= 0)
            return;
        if (aim.Turn(motion, pad, seconds, settings) is { } turn)
            camera.Turn(turn.X, turn.Y);
    }

    /// <summary>No motion comes any more, so nobody would hide the crosshair.</summary>
    public void Rest() => ShowCrosshair(null);

    void ShowCrosshair(GameSettings? settings)
    {
        var wanted = settings?.Crosshair is { Shape: not CrosshairShape.None } crosshair
            ? camera?.Watch() switch
            {
                View.Walking => crosshair,
                View.Aiming when crosshair.WhileAiming => crosshair,
                _ => null,
            }
            : null;
        var place = wanted is null ? default : camera?.AimPlace ?? default;
        if (wanted == shown && Vector2.Distance(place, shownAt) < SmallestMove)
            return;
        (shown, shownAt) = (wanted, place);
        showCrosshair?.Invoke(wanted is null ? null : settings, place);
    }
}
