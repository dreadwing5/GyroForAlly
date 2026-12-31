namespace GyroForAlly.Controllers;

/// <summary>Looks for controllers with motion sensors that are not known yet.</summary>
/// <param name="list">Where the kernel lists the devices.</param>
/// <param name="devices">Where they can be opened.</param>
sealed class Finder(string list = Finder.UsualList, string devices = "/dev")
{
    const string UsualList = "/sys/class/hidraw";
    const string SteamVendor = "000028DE";

    const string InputPlumbersDeck = "000012FD";

    static readonly string[] deckProducts = ["00001205", InputPlumbersDeck];

    readonly HashSet<string> complained = [];

    public IEnumerable<Controller> FindNew(IReadOnlyDictionary<string, Controller> known)
    {
        foreach (var folder in Folders(list))
        {
            var device = Path.Combine(devices, Path.GetFileName(folder));
            if (!known.ContainsKey(device) && Open(device, () => OpenDeck(folder, device)) is { } found)
                yield return found;
        }
    }

    /// <summary>True when there is something to read motion from. Opens nothing.</summary>
    public static bool HasDeck()
    {
        try
        {
            return Folders(UsualList).Any(folder => DeckProduct(Lines(folder)) is not null);
        }
        catch (IOException)
        {
            return false;
        }
    }

    static DeckController? OpenDeck(string folder, string device)
    {
        var lines = Lines(folder);
        if (DeckProduct(lines) is not { } product)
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
                Log.Say(e.Message);
        }
        catch (IOException)
        {
            // NOTE: it went away while we looked. If it comes back, the next look finds it.
        }
        return null;
    }

    static string? DeckProduct(string[] lines) =>
        Value(lines, "HID_ID=")?.Split(':') is [_, SteamVendor, var product] && deckProducts.Contains(product) ? product : null;

    static string[] Lines(string folder) => File.ReadAllLines(Path.Combine(folder, "device/uevent"));

    static string? Value(string[] lines, string key) => lines.FirstOrDefault(l => l.StartsWith(key, StringComparison.Ordinal))?[key.Length..].Trim();

    static IEnumerable<string> Folders(string parent) =>
        Directory.Exists(parent) ? Directory.GetDirectories(parent, "hidraw*").Order(StringComparer.Ordinal) : [];
}
