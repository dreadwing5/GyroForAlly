using System.Globalization;

namespace GyroForAlly.Controllers;

/// <summary>Looks for controllers with motion sensors that are not known yet.</summary>
sealed class Finder
{
    const int AccelerometerProperty = 6;
    const string SteamVendor = "000028DE";

    const string InputPlumbersDeck = "000012FD";

    static readonly string[] deckProducts = ["00001205", InputPlumbersDeck];

    readonly HashSet<string> complained = [];

    public IEnumerable<Controller> FindNew(IReadOnlyDictionary<string, Controller> known)
    {
        foreach (var folder in Folders("/sys/class/input", "event*"))
        {
            var device = "/dev/input/" + Path.GetFileName(folder);
            if (!known.ContainsKey(device) && Open(device, () => OpenSensor(folder, device)) is { } found)
                yield return found;
        }
        foreach (var folder in Folders("/sys/class/hidraw", "hidraw*"))
        {
            var device = "/dev/" + Path.GetFileName(folder);
            if (!known.ContainsKey(device) && Open(device, () => OpenDeck(folder, device)) is { } found)
                yield return found;
        }
    }

    static SensorController? OpenSensor(string folder, string device)
    {
        // NOTE: the last word holds the lowest 64 properties.
        var properties = Hex(Text(folder, "device/properties").Split(' ')[^1]);
        if ((properties & (1UL << AccelerometerProperty)) == 0)
            return null;
        return new(device, Text(folder, "device/name"), (int)Hex(Text(folder, "device/id/vendor")), folder);
    }

    static DeckController? OpenDeck(string folder, string device)
    {
        var lines = Text(folder, "device/uevent").Split('\n');
        if (Value(lines, "HID_ID=")?.Split(':') is not [_, SteamVendor, var product] || !deckProducts.Contains(product))
            return null;
        var found = new DeckController(device, Value(lines, "HID_NAME=") ?? "Steam Deck", product == InputPlumbersDeck);
        Log.Say($"found {found.Name}: Steam Deck reports on {device}");
        return found;
    }

    Controller? Open(string device, Func<Controller?> open)
    {
        try
        {
            return open();
        }
        catch (UnauthorizedAccessException e)
        {
            if (complained.Add(device))
                Log.Say($"{e.Message}; run tools/install-linux-helper.sh once");
        }
        catch (IOException)
        {
            // NOTE: it went away while we looked. If it comes back, the next look finds it.
        }
        return null;
    }

    static string? Value(string[] lines, string key) => lines.FirstOrDefault(l => l.StartsWith(key, StringComparison.Ordinal))?[key.Length..].Trim();

    static string Text(string folder, string file) => File.ReadAllText(Path.Combine(folder, file)).Trim();

    static ulong Hex(string text) => ulong.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value) ? value : 0;

    static IEnumerable<string> Folders(string parent, string pattern) => Directory.GetDirectories(parent, pattern).Order(StringComparer.Ordinal);
}
