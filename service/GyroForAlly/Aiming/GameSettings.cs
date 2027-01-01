using System.Globalization;

namespace GyroForAlly.Aiming;

enum GyroMode
{
    Always,
    WhileHeld,
    OffWhileHeld,
    Toggle,
}

/// <summary>How the gyro aims in one game.</summary>
sealed record GameSettings
{
    static readonly Dictionary<string, Buttons> buttonNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["lefttrigger"] = Buttons.LeftTrigger,
        ["righttrigger"] = Buttons.RightTrigger,
        ["leftshoulder"] = Buttons.LeftShoulder,
        ["rightshoulder"] = Buttons.RightShoulder,
        ["leftstick"] = Buttons.LeftStick,
        ["rightstick"] = Buttons.RightStick,
        ["l4"] = Buttons.LeftBack,
        ["paddle2"] = Buttons.LeftBack,
        ["r4"] = Buttons.RightBack,
        ["paddle1"] = Buttons.RightBack,
        ["a"] = Buttons.South,
        ["b"] = Buttons.East,
        ["x"] = Buttons.West,
        ["y"] = Buttons.North,
        ["menu"] = Buttons.Menu,
        ["start"] = Buttons.Menu,
        ["view"] = Buttons.View,
        ["back"] = Buttons.View,
        ["guide"] = Buttons.Home,
        ["dpup"] = Buttons.Up,
        ["dpdown"] = Buttons.Down,
        ["dpleft"] = Buttons.Left,
        ["dpright"] = Buttons.Right,
    };

    public bool Enabled { get; init; } = true;

    /// <summary>Degrees the camera turns for each degree of the hands.</summary>
    public float Sensitivity { get; init; } = 2;
    public float VerticalScale { get; init; } = 0.8f;
    public bool InvertX { get; init; }
    public bool InvertY { get; init; }
    public float YawRelaxFactor { get; init; } = 1.41f;

    /// <summary>The same as <see cref="Sensitivity"/> means no acceleration.</summary>
    public float AccelSensitivity { get; init; } = 2;
    public float AccelLowSpeed { get; init; }
    public float AccelHighSpeed { get; init; } = 75;

    /// <summary>In place of <see cref="Sensitivity"/> while the player aims. Acceleration makes it faster by as much.</summary>
    public float AimSensitivity { get; init; } = 2;

    /// <summary>Slower the more the view is zoomed in, so that a target moves past as fast as without zoom.</summary>
    public bool ZoomScaling { get; init; }

    /// <summary>Slower than this, in degrees per second, counts less, so that a steady hand stays still.</summary>
    public float TighteningThreshold { get; init; } = 3;
    public float SmoothingThreshold { get; init; } = 6;

    /// <summary>In seconds.</summary>
    public float SmoothingTime { get; init; } = 0.125f;

    /// <summary>Slower than this, in degrees per second, is not movement at all.</summary>
    public float SpeedDeadzone { get; init; }

    /// <summary>How much slower the gyro gets while the right trigger moves, in percent, so that a shot does not pull the aim away.</summary>
    public float TriggerDamping { get; init; }

    public GyroMode Mode { get; init; } = GyroMode.WhileHeld;
    public Buttons Button { get; init; } = Buttons.LeftTrigger;

    /// <summary>The gyro rests until the game shows its view for aiming, whichever button that takes.</summary>
    public bool AimOnly { get; init; }

    /// <summary>The gyro rests while one of these is held, whatever the mode, to move the hands back.</summary>
    public Buttons PauseButton { get; init; }

    public Crosshair Crosshair { get; init; } = new();

    /// <summary>Throws a <see cref="FormatException"/> that says what is wrong.</summary>
    public static GameSettings Parse(string text)
    {
        var values = Values(text);
        var usual = new GameSettings();
        var sensitivity = Number("Gyro.Sensitivity", usual.Sensitivity);
        var settings = new GameSettings
        {
            Enabled = Number("Gyro.Enabled", 1) != 0,
            Sensitivity = sensitivity,
            VerticalScale = Number("Gyro.VerticalScale", usual.VerticalScale),
            InvertX = Number("Gyro.InvertX", 0) != 0,
            InvertY = Number("Gyro.InvertY", 0) != 0,
            YawRelaxFactor = Number("Gyro.YawRelaxFactor", usual.YawRelaxFactor),
            AccelSensitivity = Number("Gyro.AccelSensitivity", sensitivity),
            AccelLowSpeed = Number("Gyro.AccelLowSpeed", usual.AccelLowSpeed),
            AccelHighSpeed = Number("Gyro.AccelHighSpeed", usual.AccelHighSpeed),
            AimSensitivity = Number("Gyro.AimSensitivity", sensitivity),
            ZoomScaling = Number("Gyro.ZoomScaling", 0) != 0,
            TighteningThreshold = Number("Gyro.TighteningThreshold", usual.TighteningThreshold),
            SmoothingThreshold = Number("Gyro.SmoothingThreshold", usual.SmoothingThreshold),
            SmoothingTime = Number("Gyro.SmoothingTime", usual.SmoothingTime),
            SpeedDeadzone = Number("Gyro.SpeedDeadzone", usual.SpeedDeadzone),
            TriggerDamping = Number("Gyro.TriggerDamping", usual.TriggerDamping),
            Mode = Named<GyroMode>("Mode", values.GetValueOrDefault("Button.Mode", nameof(GyroMode.WhileHeld))),
            Button = ButtonsNamed(values.GetValueOrDefault("Button.Button", "lefttrigger")),
            AimOnly = Number("Button.AimOnly", 0) != 0,
            PauseButton = ButtonsNamed(values.GetValueOrDefault("Button.PauseButton", "")),
            Crosshair = new()
            {
                Shape = Named<CrosshairShape>("Shape", values.GetValueOrDefault("Crosshair.Shape", nameof(CrosshairShape.None))),
                Color = Color(values.GetValueOrDefault("Crosshair.Color", usual.Crosshair.Color)),
                Size = Number("Crosshair.Size", usual.Crosshair.Size),
                Thickness = Number("Crosshair.Thickness", usual.Crosshair.Thickness),
                Gap = Number("Crosshair.Gap", usual.Crosshair.Gap),
                Opacity = Number("Crosshair.Opacity", usual.Crosshair.Opacity),
                Outline = Number("Crosshair.Outline", 1) != 0,
                WhileAiming = Number("Crosshair.WhileAiming", 0) != 0,
                KeepTarget = Number("Crosshair.KeepTarget", 1) != 0,
            },
        };
        if (settings.Button == Buttons.None && settings.Mode != GyroMode.Always)
            throw new FormatException("Button is empty");
        return settings;

        float Number(string name, float usual)
        {
            if (!values.TryGetValue(name, out var word))
                return usual;
            return float.TryParse(word, CultureInfo.InvariantCulture, out var number) && float.IsFinite(number)
                ? number
                : throw new FormatException($"{name.Split('.')[1]} is not a number: {word}");
        }
    }

    /// <summary>Everything that can stand in a file, as "Section.Name" and value.</summary>
    public IEnumerable<KeyValuePair<string, string>> All() =>
        [
            new("Gyro.Enabled", Word(Enabled)),
            new("Gyro.Sensitivity", Word(Sensitivity)),
            new("Gyro.VerticalScale", Word(VerticalScale)),
            new("Gyro.InvertX", Word(InvertX)),
            new("Gyro.InvertY", Word(InvertY)),
            new("Gyro.YawRelaxFactor", Word(YawRelaxFactor)),
            new("Gyro.AccelSensitivity", Word(AccelSensitivity)),
            new("Gyro.AccelLowSpeed", Word(AccelLowSpeed)),
            new("Gyro.AccelHighSpeed", Word(AccelHighSpeed)),
            new("Gyro.AimSensitivity", Word(AimSensitivity)),
            new("Gyro.ZoomScaling", Word(ZoomScaling)),
            new("Gyro.TighteningThreshold", Word(TighteningThreshold)),
            new("Gyro.SmoothingThreshold", Word(SmoothingThreshold)),
            new("Gyro.SmoothingTime", Word(SmoothingTime)),
            new("Gyro.SpeedDeadzone", Word(SpeedDeadzone)),
            new("Gyro.TriggerDamping", Word(TriggerDamping)),
            new("Button.Mode", Mode.ToString()),
            new("Button.Button", Word(Button)),
            new("Button.AimOnly", Word(AimOnly)),
            new("Button.PauseButton", Word(PauseButton)),
            .. AllOfCrosshair(),
        ];

    public IEnumerable<KeyValuePair<string, string>> AllOfCrosshair() =>
        [
            new("Crosshair.Shape", Crosshair.Shape.ToString()),
            new("Crosshair.Color", Crosshair.Color),
            new("Crosshair.Size", Word(Crosshair.Size)),
            new("Crosshair.Thickness", Word(Crosshair.Thickness)),
            new("Crosshair.Gap", Word(Crosshair.Gap)),
            new("Crosshair.Opacity", Word(Crosshair.Opacity)),
            new("Crosshair.Outline", Word(Crosshair.Outline)),
            new("Crosshair.WhileAiming", Word(Crosshair.WhileAiming)),
            new("Crosshair.KeepTarget", Word(Crosshair.KeepTarget)),
        ];

    static string Word(bool value) => value ? "1" : "0";

    static string Word(float value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>A button with two names gets the first.</summary>
    static string Word(Buttons buttons) =>
        string.Join(',', buttonNames.Where(entry => buttons.HasFlag(entry.Value)).DistinctBy(entry => entry.Value).Select(entry => entry.Key));

    static T Named<T>(string setting, string name)
        where T : struct, Enum =>
        Enum.TryParse<T>(name, ignoreCase: true, out var value) && Enum.IsDefined(value) ? value : throw new FormatException($"unknown {setting}: {name}");

    static string Color(string word) => word.Length == 6 && word.All(char.IsAsciiHexDigit) ? word : throw new FormatException($"not a color: {word}");

    static Buttons ButtonsNamed(string names)
    {
        var buttons = Buttons.None;
        foreach (var name in names.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            buttons |= buttonNames.TryGetValue(name, out var button) ? button : throw new FormatException($"unknown button: {name}");
        return buttons;
    }

    /// <summary>"Section.Name" to value.</summary>
    static Dictionary<string, string> Values(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var section = "";
        foreach (var line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (line[0] is ';' or '#')
                continue;
            if (line[0] == '[')
                section = line.Trim('[', ']', ' ');
            else if (line.Split('=', 2, StringSplitOptions.TrimEntries) is [var name, var value])
                values.TryAdd($"{section}.{name}", value); // NOTE: the first of two counts
        }
        return values;
    }
}
