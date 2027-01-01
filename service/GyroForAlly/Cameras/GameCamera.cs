using System.Numerics;

namespace GyroForAlly.Cameras;

enum View
{
    /// <summary>A menu, a film, or the game is still loading.</summary>
    Nothing,
    Walking,
    Aiming,
}

/// <summary>The camera inside a running game. It is turned in the game's memory, which is as before when the game starts again: no library is loaded into it and none of its files change.</summary>
abstract class GameCamera
{
    /// <summary>The games we know, by their numbers in Steam.</summary>
    public static readonly int[] Games = [TombRaiderCamera.Game];

    /// <summary>Null when we do not know the inside of this game.</summary>
    public static GameCamera? For(int game) =>
        game switch
        {
            TombRaiderCamera.Game => new TombRaiderCamera(() => ProcessMemory.Find(TombRaiderCamera.Program)),
            _ => null,
        };

    /// <summary>Degrees. False when the game does not run or is another version. What comes while the game shows no camera, as in a menu, is dropped.</summary>
    public abstract bool Turn(float right, float up);

    /// <summary>What the player sees now. It is to be asked again and again: the answer is about the time since the last call.</summary>
    public abstract View Watch();

    /// <summary>Where on the screen the aim will be when the player starts to aim now: to the right and up from the middle, in heights of the screen. As of the last <see cref="Watch"/>.</summary>
    public virtual Vector2 AimPlace => default;

    /// <summary>For tests and for finding out what a new version of the game changed.</summary>
    public abstract IEnumerable<string> Describe();
}
