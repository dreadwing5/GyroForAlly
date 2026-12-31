namespace GyroForAlly.Cameras;

/// <summary>The camera inside a running game. It is turned from outside, by writing to the game's memory: nothing is loaded into the game and none of its files change.</summary>
abstract class GameCamera
{
    /// <summary>Null when we do not know the inside of this game.</summary>
    public static GameCamera? For(int game) =>
        game switch
        {
            TombRaiderCamera.Game => new TombRaiderCamera(() => ProcessMemory.Find(TombRaiderCamera.Program)),
            _ => null,
        };

    /// <summary>Degrees. False when there is no camera to turn, as in a menu or while the game loads.</summary>
    public abstract bool Turn(float right, float up);

    /// <summary>For tests and for finding out what a new version of the game changed.</summary>
    public abstract IEnumerable<string> Describe();
}
