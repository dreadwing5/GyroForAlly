namespace GyroForAlly.Cameras;

/// <summary>
/// Lets Tomb Raider (2013) take the mouse at any time, whoever moves it: Steam's gyro or ours. The game always takes it while Lara aims. While she walks it does so only after it has changed to mouse and keyboard, so with a controller the mouse did nothing.
/// </summary>
/// <remarks>Three jumps in the game's code are changed in memory, one byte each, so that the game can never see half a change. Its file stays as it is, and the next start is as before.</remarks>
sealed class TombRaiderMouse(GameMemory memory)
{
    /// <summary>if (mouse and keyboard) turn += mouse: this skips the rest unless it is so. With a distance of 0 it skips nothing.</summary>
    static readonly Place walkingSideways = new("walking, left and right", WalkingTakesMouse(axis: 0x10), At: 30, Usual: 0x2C, Changed: 0x00);

    static readonly Place walkingUp = new("walking, up and down", WalkingTakesMouse(axis: 0x11), At: 30, Usual: 0x2C, Changed: 0x00);

    /// <summary>A mouse that moves fast, or a click, changes the game to mouse and keyboard, and all button pictures with it. Now only the keyboard does.</summary>
    static readonly Place pictures = new(
        "button pictures stay",
        [0x80, 0x3D, null, null, null, null, 0x00, 0x75, 0x18, 0x84, 0xF6, null, 0x14, 0xC6, 0x05],
        At: 11,
        Usual: 0x75,
        Changed: 0xEB
    );

    static readonly Place[] places = [walkingSideways, walkingUp, pictures];

    internal readonly record struct Place(string Name, byte?[] Code, int At, byte Usual, byte Changed);

    /// <summary>Where the three are. Null when this version of the game differs, and then nothing may be changed.</summary>
    (Place Place, uint Address)[]? found;

    /// <summary>All or nothing.</summary>
    public bool Set(bool takesMouse)
    {
        if (Find() is not { } all)
            return false;
        foreach (var (place, address) in all)
            if (!memory.TryWriteCode(address, takesMouse ? place.Changed : place.Usual))
                return false;
        return true;
    }

    public IEnumerable<string> Describe() =>
        Find() is { } all
            ? all.Select(one => $"{one.Place.Name}: {one.Address:x8} {(Read(one.Address) == one.Place.Changed ? "on" : "off")}")
            : ["this version of the game is different"];

    (Place Place, uint Address)[]? Find()
    {
        if (found is not null || ProgramImage.Read(memory) is not { } image)
            return found;
        var all = new (Place Place, uint Address)[places.Length];
        for (var i = 0; i < places.Length; i++)
        {
            var place = places[i];
            if (image.AddressOfOnly(place.Code) is not { } start)
                return null;
            var address = start + (uint)place.At;
            if (Read(address) is not { } now || (now != place.Usual && now != place.Changed))
                return null;
            all[i] = (place, address);
        }
        return found = all;
    }

    byte? Read(uint address) => memory.TryRead(address, out byte value) ? value : null;

    /// <summary>cmp [mouse and keyboard],0; ...; je; mov ecx,[input]; push axis; call. The same for both axes.</summary>
    static byte?[] WalkingTakesMouse(byte axis) =>
        [
            .. (byte?[])[0x80, 0x3D, null, null, null, null, 0x00],
            .. (byte?[])[0xF3, 0x0F, 0x10, 0x8F, 0xB0, 0x00, 0x00, 0x00],
            .. (byte?[])[0xF3, 0x0F, 0x59, 0xC8],
            .. (byte?[])[0xF3, 0x0F, 0x11, 0x4D, 0xFC],
            .. (byte?[])[0xF3, 0x0F, 0x11, 0x4D, 0x08],
            .. (byte?[])[0x74, null],
            .. (byte?[])[0x8B, 0x0D, null, null, null, null],
            .. (byte?[])[0x6A, axis, 0xE8],
        ];
}
