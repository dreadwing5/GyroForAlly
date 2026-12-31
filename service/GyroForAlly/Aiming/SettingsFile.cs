namespace GyroForAlly.Aiming;

/// <summary>Changes values in the text of a settings file and leaves its comments and order alone.</summary>
static class SettingsFile
{
    /// <param name="name">"Section.Name"</param>
    public static string With(string text, string name, string value)
    {
        if (name.Split('.') is not [var section, var key])
            throw new FormatException($"not a setting: {name}");
        var lines = text.Split('\n').ToList();
        var end = -1;
        var current = "";
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].Trim();
            if (line.StartsWith('['))
                current = line.Trim('[', ']', ' ');
            if (!current.Equals(section, StringComparison.OrdinalIgnoreCase) || line.Length == 0)
                continue;
            if (line[0] is not (';' or '#') && line.Split('=')[0].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                lines[i] = $"{key}={value}";
                return string.Join('\n', lines);
            }
            end = i + 1;
        }

        if (end >= 0)
        {
            lines.Insert(end, $"{key}={value}");
            return string.Join('\n', lines);
        }
        var before = text.TrimEnd();
        return $"{before}{(before.Length > 0 ? "\n\n" : "")}[{section}]\n{key}={value}\n";
    }
}
