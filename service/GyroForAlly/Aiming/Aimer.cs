using GyroForAlly.Cameras;

namespace GyroForAlly.Aiming;

/// <summary>Turns the camera of the game in front, if we know that game and there are settings for it.</summary>
sealed class Aimer(Func<int> gameInFront, Games games, Func<int, GameCamera?>? cameraFor = null)
{
    readonly Func<int, GameCamera?> cameraFor = cameraFor ?? GameCamera.For;
    readonly Dictionary<string, Motion> motions = [];
    Aim aim = new();
    string? lastDevice;
    int lastGame;
    int gameOfCamera;
    GameCamera? camera;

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
        if (game == 0 || camera is null || games.For(game) is not { } settings || seconds <= 0)
            return;
        if (aim.Turn(motion, pad, seconds, settings) is { } turn)
            camera.Turn(turn.X, turn.Y);
    }
}
