using System.Text.Json;
using GyroForAlly.Aiming;

namespace GyroForAlly.Tests;

/// <summary>What the panel does to the owner's files.</summary>
public sealed class SettingsTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("gyro-for-ally-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void ChangesOnlyTheLineThatIsMeant()
    {
        const string Text = "; mine\n[Gyro]\n; how fast\nSensitivity=3.52\nInvertY=0\n\n[Button]\nMode=Always\n";
        File.WriteAllText(FileOf(7), Text);
        Run("7", "Gyro.Sensitivity=4");
        Assert.Equal(Text.Replace("3.52", "4"), File.ReadAllText(FileOf(7)));
    }

    [Fact]
    public void PutsAMissingSettingIntoItsSection()
    {
        File.WriteAllText(FileOf(7), "[Gyro]\nSensitivity=2\n\n[Other]\nName=1\n");
        Run("7", "Gyro.TriggerDamping=50", "Button.Mode=Always");
        Assert.Equal("[Gyro]\nSensitivity=2\nTriggerDamping=50\n\n[Other]\nName=1\n\n[Button]\nMode=Always\n", File.ReadAllText(FileOf(7)));
    }

    [Theory]
    [InlineData("Gyro.Sensitivity=fast")]
    [InlineData("Gyro.Speed=2")]
    [InlineData("Gyro.InvertY=0\nMode=Toggle")]
    [InlineData("Button.Button=")]
    [InlineData("Button.PauseButton=l9")]
    [InlineData("Crosshair.Color=red")]
    public void LeavesTheFileAloneWhenSomethingIsWrong(string change)
    {
        const string Text = "[Gyro]\nSensitivity=2";
        File.WriteAllText(FileOf(7), Text);
        Assert.Throws<FormatException>(() => Run("7", "Gyro.InvertX=1", change));
        Assert.Equal(Text, File.ReadAllText(FileOf(7)));
    }

    [Theory]
    [InlineData("../7")]
    [InlineData("0")]
    [InlineData("-7")]
    public void TakesOnlyNumbersOfGames(string game) => Assert.Throws<FormatException>(() => Run(game, "--new"));

    [Fact]
    public void MakesAFileOnlyWhenAsked()
    {
        Assert.Throws<FormatException>(() => Run("203160"));
        Run("203160", "--new", "Gyro.Sensitivity=3");
        Assert.Equal(new GameSettings { Sensitivity = 3 }, GameSettings.Parse(File.ReadAllText(FileOf(203160))));
        Run("203160", "--new");
        Assert.Equal("3", Run("203160").GetProperty("Gyro.Sensitivity").GetString());
        Assert.Equal(203160, Run().GetProperty("games")[0].GetInt32());
        Assert.Equal(203160, Run().GetProperty("supported")[0].GetInt32());
        Assert.Throws<FormatException>(() => Run("7", "--new"));
        Assert.Equal(JsonValueKind.String, Run().GetProperty("device").ValueKind);
    }

    [Fact]
    public void StartsWithWhatIsKnownToBeGood()
    {
        var known = Directory.CreateDirectory(Path.Combine(folder, "known")).FullName;
        File.WriteAllText(Path.Combine(known, "203160.ini"), "; tried\n[Gyro]\nSensitivity=3.52\n");
        using var output = new StringWriter();
        SettingsCommand.Run(["203160", "--new", "Gyro.InvertY=1"], folder, output, known);
        Assert.Equal("; tried\n[Gyro]\nSensitivity=3.52\nInvertY=1\n", File.ReadAllText(FileOf(203160)));
    }

    [Fact]
    public void WritesEverySettingItReads()
    {
        var settings = new GameSettings
        {
            Enabled = false,
            InvertY = true,
            SpeedDeadzone = 0.5f,
            AimSensitivity = 1.5f,
            ZoomScaling = true,
            TriggerDamping = 40,
            Mode = GyroMode.Toggle,
            Button = Buttons.LeftBack | Buttons.LeftTrigger,
            PauseButton = Buttons.RightBack,
            AimOnly = true,
            Crosshair = new()
            {
                Shape = CrosshairShape.CrossDot,
                Color = "00ff80",
                Size = 30,
                Thickness = 3,
                Gap = 6,
                Opacity = 50,
                Outline = false,
                WhileAiming = true,
                KeepTarget = false,
            },
        };
        var text = settings.All().Aggregate("", (text, entry) => SettingsFile.With(text, entry.Key, entry.Value));
        Assert.Equal(settings, GameSettings.Parse(text));
    }

    string FileOf(int game) => Path.Combine(folder, $"{game}.ini");

    JsonElement Run(params string[] words)
    {
        using var output = new StringWriter();
        SettingsCommand.Run(words, folder, output);
        return JsonDocument.Parse(output.ToString()).RootElement;
    }
}
