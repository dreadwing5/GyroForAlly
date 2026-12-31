using System.Globalization;
using System.Text.Json;
using GyroForAlly.Aiming;
using GyroForAlly.Cameras;
using GyroForAlly.Controllers;

namespace GyroForAlly;

/// <summary>Reads and changes the settings files for the panel, which only passes words on.</summary>
static class SettingsCommand
{
    /// <summary>In the plugin: what is known to be good for a game, to start with.</summary>
    public static string KnownGames => Path.Combine(AppContext.BaseDirectory, "..", "games");

    const string Board = "/sys/class/dmi/id/board_name";

    /// <summary>Throws a <see cref="FormatException"/> that says what is wrong. The file is then as it was.</summary>
    public static void Run(string[] words, string folder, TextWriter output, string? knownGames = null)
    {
        if (words is not [var game, .. var changes])
        {
            Print(output, json => List(json, folder));
            return;
        }
        if (!int.TryParse(game, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number == 0)
            throw new FormatException($"not a game's number: {game}");

        if (changes.Contains("--new") && !GameCamera.Games.Contains(number))
            throw new FormatException($"the gyro does not work in game {number} yet");

        var path = Path.Combine(folder, $"{number}.ini");
        var isNew = changes.Contains("--new") && !File.Exists(path);
        if (!isNew && !File.Exists(path))
            throw new FormatException($"no settings for game {number}");
        var before = isNew ? "" : File.ReadAllText(path);
        var usual = new GameSettings().All().ToList();
        var after = isNew ? Start(Path.Combine(knownGames ?? KnownGames, $"{number}.ini"), usual) : before;
        foreach (var change in changes.Where(word => word != "--new"))
        {
            if (change.Split('=', 2) is not [var name, var value] || !usual.Exists(entry => entry.Key == name))
                throw new FormatException($"not a setting: {change}");
            if (value.Any(char.IsControl))
                throw new FormatException($"{name} must be one line");
            after = SettingsFile.With(after, name, value);
        }

        var settings = GameSettings.Parse(after);
        if (after != before)
            Save(path, after);
        Print(output, json =>
        {
            foreach (var (name, value) in settings.All())
                json.WriteString(name, value);
        });
    }

    static string Start(string known, IEnumerable<KeyValuePair<string, string>> usual) =>
        File.Exists(known) ? File.ReadAllText(known) : usual.Aggregate("", (text, entry) => SettingsFile.With(text, entry.Key, entry.Value));

    static void List(Utf8JsonWriter json, string folder)
    {
        json.WriteStartArray("games");
        if (Directory.Exists(folder))
            foreach (var path in Directory.EnumerateFiles(folder, "*.ini").Order(StringComparer.Ordinal))
                if (int.TryParse(Path.GetFileNameWithoutExtension(path), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                    json.WriteNumberValue(number);
        json.WriteEndArray();
        json.WriteStartArray("supported");
        foreach (var number in GameCamera.Games)
            json.WriteNumberValue(number);
        json.WriteEndArray();
        // The panel shows a picture of the device.
        json.WriteString("device", File.Exists(Board) ? File.ReadAllText(Board).Trim() : "");
        json.WriteBoolean("hasMotion", Finder.HasDeck());
    }

    /// <summary>The service may read at any time, so the file is swapped in whole.</summary>
    static void Save(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var next = $"{path}.{Environment.ProcessId}.new";
        File.WriteAllText(next, text);
        File.Move(next, path, overwrite: true);
    }

    /// <summary>One object in one line.</summary>
    public static void Print(TextWriter output, Action<Utf8JsonWriter> write)
    {
        using var memory = new MemoryStream();
        using (var json = new Utf8JsonWriter(memory))
        {
            json.WriteStartObject();
            write(json);
            json.WriteEndObject();
        }
        output.WriteLine(System.Text.Encoding.UTF8.GetString(memory.ToArray()));
    }
}
