using GyroForAlly.Aiming;

namespace GyroForAlly.Tests;

public sealed class AimerTests
{
    const int Rate = 250;

    static readonly GameSettings usual = new()
    {
        Sensitivity = 1,
        AccelSensitivity = 1,
        VerticalScale = 1,
    };
    static readonly Pad aiming = new(Buttons.LeftTrigger, LeftTrigger: 255);

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(64)] // NOTE: how the owner holds the Ally
    [InlineData(90)]
    [InlineData(-20)]
    public void TurnsAsFarAsTheHandsAtAnyTilt(double leanBack)
    {
        // NOTE: 30 degrees are 300 counts. Tightening and smoothing take a little at both ends.
        Assert.Equal((300, 0), Turn(new(0, -1, 0), 30, leanBack), Near(4));
        Assert.Equal((-300, 0), Turn(new(0, 1, 0), 30, leanBack), Near(4));
        Assert.Equal((0, -300), Turn(new(1, 0, 0), 30, leanBack), Near(4));
    }

    [Fact]
    public void ASteadyHandStaysStill()
    {
        var (motion, aim) = (new Motion(), new Counts(10));
        var random = new Random(3);
        var moved = (Right: 0, Down: 0);
        for (var i = 0; i < 60 * Rate; i++)
        {
            // NOTE: a bias as large as cheap sensors have, and a hand that trembles a little.
            Axes turning = new(0.5 + random.NextDouble() * 0.2, -0.8 + random.NextDouble() * 0.2, 0.3);
            var (right, down) = Feed(motion, aim, aiming, usual, i, new(0, 1, 0), turning);
            if (i > 5 * Rate)
                moved = (moved.Right + right, moved.Down + down);
        }
        Assert.Equal((0, 0), moved);
    }

    [Fact]
    public void ASensorThatDiesDoesNotGoOnTurning()
    {
        var (motion, aim) = (new Motion(), new Counts(10));
        for (var i = 0; i < Rate; i++)
            Feed(motion, aim, aiming, usual, i, new(0, 1, 0), new(0, 50 + i % 3, 0));
        for (var i = Rate; i < 2 * Rate; i++)
            Assert.Equal((0, 0), Feed(motion, aim, aiming, usual, i, default, default));
    }

    [Theory]
    [InlineData("WhileHeld", "l4", new[] { false, true, true, false, true })]
    [InlineData("OffWhileHeld", "l4", new[] { true, false, false, true, false })]
    [InlineData("Toggle", "l4", new[] { true, false, false, false, true })]
    [InlineData("Always", "", new[] { true, true, true, true, true })]
    [InlineData("WhileHeld", "a, l4", new[] { false, true, true, false, true })]
    public void TheButtonDecides(string mode, string button, bool[] expected)
    {
        var settings = GameSettings.Parse($"[Button]\nMode={mode}\nButton={button}");
        var (motion, aim) = (new Motion(), new Counts(10));
        bool[] held = [false, true, true, false, true];
        for (var part = 0; part < held.Length; part++)
        {
            var pad = new Pad(held[part] ? Buttons.LeftBack : Buttons.None);
            var moved = false;
            for (var i = part * Rate; i < (part + 1) * Rate; i++)
                moved |= Feed(motion, aim, pad, settings, i, new(0, 1, 0), new(0, 50 + i % 3, 0)) != default;
            Assert.Equal(expected[part], moved);
        }
    }

    [Fact]
    public void ReadsTheOwnersFile()
    {
        // NOTE: a copy of the file that the first version, a mod, used.
        var settings = GameSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Recorded", "TR2013Gyro.ini")));
        Assert.Equal(
            new()
            {
                Sensitivity = 4.8f,
                AccelSensitivity = 4.8f,
                AimSensitivity = 4.8f,
            },
            settings
        );
    }

    [Fact]
    public void ReadsEveryFileInGames()
    {
        var files = Directory.GetFiles(Path.Combine(RecordingsFactAttribute.Folder, "..", "games"), "*.ini");
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var settings = GameSettings.Parse(File.ReadAllText(file));
            Assert.True(settings.Enabled);
            Assert.Equal(settings.Sensitivity, settings.AccelSensitivity); // NOTE: the owner plays without acceleration
        }
    }

    [Fact]
    public void AccelerationFollowsSensitivityWhenItIsNotSet() => Assert.Equal(3, GameSettings.Parse("[Gyro]\r\nsensitivity = 3\r\n").AccelSensitivity);

    [Theory]
    [InlineData("[Gyro]\nSensitivity=fast", "Sensitivity")]
    [InlineData("[Gyro]\nSensitivity=NaN", "Sensitivity")]
    [InlineData("[Button]\nButton=l5", "l5")]
    [InlineData("[Button]\nButton=", "Button")]
    [InlineData("[Button]\nMode=7", "Mode")]
    public void SaysWhatIsWrong(string text, string word) => Assert.Contains(word, Assert.Throws<FormatException>(() => GameSettings.Parse(text)).Message);

    [Fact]
    public void EveryGameHasItsOwnFile()
    {
        var folder = Directory.CreateTempSubdirectory("gyro-for-ally-").FullName;
        try
        {
            var games = new Games(folder);
            File.WriteAllText(Path.Combine(folder, "620.ini"), "[Gyro]\nSensitivity=3");
            File.WriteAllText(Path.Combine(folder, "550.ini"), "[Gyro]\nEnabled=0");
            Assert.Null(games.For(0));
            Assert.Equal(3, games.For(620)?.Sensitivity);
            Assert.Null(games.For(550));
            Assert.Null(games.For(49520));
            Assert.Equal(3, games.For(620)?.Sensitivity);

            Save("[Gyro]\nSensitivity=4", 1);
            Assert.Equal(4, games.For(620)?.Sensitivity);
            Save("[Gyro]\nSensitivity=oops", 2);
            Assert.Equal(4, games.For(620)?.Sensitivity);
            File.Delete(Path.Combine(folder, "620.ini"));
            Thread.Sleep(600);
            Assert.Null(games.For(620));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        void Save(string text, int minutes)
        {
            var path = Path.Combine(folder, "620.ini");
            File.WriteAllText(path, text);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(minutes));
            Thread.Sleep(600);
        }
    }

    [Fact]
    public void TurnsOnlyTheCameraOfTheGameInFront()
    {
        var folder = Directory.CreateTempSubdirectory("gyro-for-ally-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "7.ini"), "[Button]\nMode=Always");
            File.WriteAllText(Path.Combine(folder, "8.ini"), "[Button]\nMode=Always");
            var camera = new CountingCamera();
            var (game, asked) = (0, new List<int>());
            var aimer = new Aimer(
                () => game,
                new(folder),
                number =>
                {
                    asked.Add(number);
                    return number == 7 ? camera : null;
                }
            );
            Assert.Equal(99, Play(7)); // NOTE: the first reading has no time before it
            Assert.Equal(0, Play(0)); // NOTE: Steam's menu is open
            Assert.Equal(0, Play(8)); // NOTE: settings, but a game we do not know
            Assert.Equal(100, Play(7));
            Play(0);
            Play(7);
            Assert.Equal([7, 8, 7], asked); // NOTE: the menu is no reason to look for the camera again

            int Play(int number)
            {
                (game, camera.Turns) = (number, 0);
                for (var i = 0; i < 100; i++)
                    aimer.Take("a", default, new(++time * 4000, new(0, 1, 0), new(0, 50 + i % 3, 0)));
                return camera.Turns;
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("Sensitivity=4", 1)] // NOTE: a file from before feels as before
    [InlineData("Sensitivity=4\nAimSensitivity=1", 0.25)]
    [InlineData("Sensitivity=4\nAimSensitivity=6", 1.5)]
    [InlineData("Sensitivity=4\nAccelSensitivity=8\nAccelLowSpeed=0\nAccelHighSpeed=100\nAimSensitivity=2", 0.5)]
    [InlineData("Sensitivity=4\nZoomScaling=1", 0.5)]
    [InlineData("Sensitivity=4\nAimSensitivity=2\nZoomScaling=1", 0.25)]
    public void AimingHasItsOwnSensitivity(string lines, double expected)
    {
        var folder = Directory.CreateTempSubdirectory("gyro-for-ally-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "7.ini"), $"[Gyro]\n{lines}\n[Button]\nMode=Always");
            Assert.Equal(expected, Turned(Cameras.View.Aiming) / Turned(Cameras.View.Walking), 0.01);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        double Turned(Cameras.View view)
        {
            var camera = new CountingCamera { View = view };
            var aimer = new Aimer(() => 7, new(folder), _ => camera);
            for (var i = 0; i < 4 * Rate; i++)
                aimer.Take("a", default, new((ulong)(1_000_000 + i * 1_000_000L / Rate), new(0, 1, 0), new(0, i < 3 * Rate ? i % 3 * 0.03 : 45 + i % 11, 0)));
            return Math.Abs(camera.Right);
        }
    }

    [Fact]
    public void AdsOnlyFollowsTheGame()
    {
        var folder = Directory.CreateTempSubdirectory("gyro-for-ally-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "7.ini"), "[Button]\nMode=Always\nAimOnly=1");
            var camera = new CountingCamera();
            var aimer = new Aimer(() => 7, new(folder), _ => camera);
            Assert.False(Turns(Cameras.View.Walking, aiming)); // NOTE: the trigger alone does nothing
            Assert.True(Turns(Cameras.View.Aiming, default));
            Assert.False(Turns(Cameras.View.Walking, default));
            Assert.True(Turns(Cameras.View.Aiming, aiming));
            Assert.False(Turns(Cameras.View.Nothing, aiming));

            bool Turns(Cameras.View view, Pad pad)
            {
                camera.View = view;
                Take(6); // NOTE: until it has looked at the game
                camera.Turns = 0;
                Take(20);
                return camera.Turns > 0;

                void Take(int samples)
                {
                    for (var i = 0; i < samples; i++)
                        aimer.Take("a", pad, new(++time * 4000, new(0, 1, 0), new(0, 45 + i % 11, 0)));
                }
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void ShowsTheCrosshairWhileLaraWalks()
    {
        var folder = Directory.CreateTempSubdirectory("gyro-for-ally-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "7.ini"), "[Crosshair]\nShape=Circle");
            File.WriteAllText(Path.Combine(folder, "8.ini"), "[Crosshair]\nShape=Circle\nWhileAiming=1");
            var camera = new CountingCamera();
            var (game, told) = (7, new List<CrosshairShape?>());
            var aimer = new Aimer(() => game, new(folder), _ => camera, settings => told.Add(settings?.Crosshair.Shape));
            See(7, Cameras.View.Nothing);
            Assert.Empty(told);
            See(7, Cameras.View.Walking);
            See(7, Cameras.View.Aiming);
            See(8, Cameras.View.Aiming); // NOTE: an older version could show it here, and its files still say so
            See(0, Cameras.View.Walking); // NOTE: Steam's menu
            See(8, Cameras.View.Walking);
            aimer.Rest(); // NOTE: the controls are gone
            aimer.Rest();
            Assert.Equal([CrosshairShape.Circle, null, CrosshairShape.Circle, null], told);
            Assert.Equal(2, camera.Rests);

            void See(int number, Cameras.View view)
            {
                (game, camera.View) = (number, view);
                for (var i = 0; i < 30; i++)
                    aimer.Take("a", default, new(++time * 4000, new(0, 1, 0), default));
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    ulong time;

    sealed class CountingCamera : Cameras.GameCamera
    {
        public int Turns { get; set; }
        public float Right { get; set; }
        public override float Zoom => View == Cameras.View.Aiming ? 0.5f : 1;

        public override bool Turn(float right, float up)
        {
            Turns++;
            Right += right;
            return true;
        }

        public Cameras.View View { get; set; }

        public int Rests { get; private set; }

        public override Cameras.View Watch(bool keepsTarget) => View;

        public override void Rest() => Rests++;

        public override IEnumerable<string> Describe() => [];
    }

    [Theory]
    [InlineData("GAMESCOPE_FOCUSED_APP(CARDINAL) = 203160", 203160)]
    [InlineData("GAMESCOPE_FOCUSED_APP(CARDINAL) = 769", 0)]
    [InlineData("GAMESCOPE_FOCUSED_APP:  not found.", 0)]
    [InlineData("GAMESCOPE_FOCUSED_APP(CARDINAL) = ", 0)]
    [InlineData("", 0)]
    public void SeesTheGameInFront(string line, int expected) => Assert.Equal(expected, GameInFront.Read(line));

    [Fact]
    public void ThePauseButtonWinsInEveryMode()
    {
        foreach (var mode in Enum.GetValues<GyroMode>())
        {
            var settings = usual with { Mode = mode, Button = Buttons.LeftTrigger, PauseButton = Buttons.RightBack };
            var pad = mode is GyroMode.OffWhileHeld or GyroMode.Toggle ? default : aiming;
            Assert.NotEqual(0, Second(settings, _ => pad));
            Assert.Equal(0, Second(settings, _ => pad with { Buttons = pad.Buttons | Buttons.RightBack }));
        }
    }

    [Fact]
    public void ATriggerThatMovesSlowsTheGyro()
    {
        var damped = usual with { TriggerDamping = 100 };
        var free = Second(usual, _ => aiming);
        Assert.Equal(0, Second(damped, i => aiming with { RightTrigger = (byte)(i * 5 % 256) }), 2.0);
        Assert.Equal(free / 2.0, Second(damped with { TriggerDamping = 50 }, i => aiming with { RightTrigger = (byte)(i * 5 % 256) }), 2.0);
        // NOTE: held for a whole second, only the pull itself counts: about half of 0.15 s.
        Assert.Equal(free * 0.925, Second(damped, _ => aiming with { RightTrigger = 255 }), 5.0);
        Assert.Equal(free, Second(damped, i => aiming with { RightTrigger = (byte)(i % 3) }));
    }

    [Fact]
    public void TheDeadzoneStopsOnlySlowMovement()
    {
        Assert.Equal(0, Second(usual with { SpeedDeadzone = 60 }, _ => aiming));
        Assert.Equal(Second(usual, _ => aiming), Second(usual with { SpeedDeadzone = 40 }, _ => aiming));
    }

    /// <summary>Counts to the left in a second at 45 to 55 degrees per second, after a rest.</summary>
    static int Second(GameSettings settings, Func<int, Pad> pad)
    {
        var (motion, aim) = (new Motion(), new Counts(10));
        const int Resting = 3 * Rate;
        for (var i = 0; i < Resting; i++)
            Feed(motion, aim, default, settings, i, new(0, 1, 0), new(0, i % 3 * 0.03, 0));
        var sum = 0;
        for (var i = 0; i < Rate; i++)
            sum -= Feed(motion, aim, pad(i), settings, Resting + i, new(0, 1, 0), new(0, 45 + i % 11, 0)).Right;
        return sum;
    }

    /// <summary>Rests, then turns around an axis of the room (x right, y up) while the controller leans back.</summary>
    static (int Right, int Down) Turn(Axes axis, double degrees, double leanBack)
    {
        var (motion, aim) = (new Motion(), new Counts(10));
        var lean = double.DegreesToRadians(leanBack);
        var moved = (Right: 0, Down: 0);
        const int Resting = 3 * Rate;
        const int Turning = Rate;
        var turned = 0.0;
        for (var i = 0; i < Resting + Turning + Rate; i++)
        {
            var part = i - Resting;
            var speed = part is >= 0 and < Turning ? degrees * (1 - Math.Cos(2 * Math.PI * (part + 0.5) / Turning)) : 0;
            var tilt = lean + double.DegreesToRadians(turned * axis.X);
            turned += speed / Rate;
            // NOTE: the room's up, seen from the controller. The sensors tremble, or a turn could pass for rest.
            Axes up = new(0, Math.Cos(tilt), Math.Sin(tilt) * -1);
            Axes turning = new(speed * axis.X + (i % 2) * 0.05, speed * axis.Y * up.Y + (i % 3) * 0.03, speed * axis.Y * up.Z);
            var (right, down) = Feed(motion, aim, aiming, usual, i, up, turning);
            moved = (moved.Right + right, moved.Down + down);
        }
        return moved;
    }

    static (int Right, int Down) Feed(Motion motion, Counts aim, Pad pad, GameSettings settings, int index, Axes acceleration, Axes turning)
    {
        var seconds = motion.Take(new((ulong)(1_000_000 + index * 1_000_000L / Rate), acceleration, turning));
        return seconds > 0 ? aim.Take(motion, pad, seconds, settings) : default;
    }

    static Func<(int Right, int Down), (int Right, int Down), bool> Near(int counts) =>
        (a, b) => Math.Abs(a.Right - b.Right) <= counts && Math.Abs(a.Down - b.Down) <= counts;
}
