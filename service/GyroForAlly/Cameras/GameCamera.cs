namespace GyroForAlly.Cameras;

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

    /// <summary>For tests and for finding out what a new version of the game changed.</summary>
    public abstract IEnumerable<string> Describe();
}
