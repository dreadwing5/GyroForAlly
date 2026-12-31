using System.Globalization;
using System.Runtime.InteropServices;
using GyroForAlly;
using GyroForAlly.Aiming;
using GyroForAlly.Cameras;

const string Usage = """
    gyro-for-ally serve [--port N]            aim in the games that have settings in ~/.config/gyro-for-ally/games,
                                           and send the controller's motion to whoever asks in all others
                    [--until-input-ends]   stop when stdin is closed, so as not to outlive the plugin
    gyro-for-ally fake [--yaw N] [--pitch N]  pretend that the controller turns: degrees right, degrees up
                    [--seconds N]          how long the turn takes (2)
                    [--no-hold]            do not hold the left trigger, so that the gyro stays off
                    [--wait N]             seconds to wait for the mod (5)
                    [--port N]             another port leaves the service alone
    gyro-for-ally settings                    list the games that have settings, as JSON
    gyro-for-ally settings <game>             its settings, as JSON
                    [--new]                make the file first, if there is none
                    [Gyro.InvertY=1 ...]   change these; the game takes them at once
    gyro-for-ally camera <game>               show where the game's camera looks, until stopped
                    [--turn <right> <up>]  turn it by so many degrees first
    gyro-for-ally mouse <game> [on|off]       let the game take the mouse at any time, until it ends
    gyro-for-ally record <file>               write down what the controller sends until stopped
    gyro-for-ally drive                       do what stdin says, line by line:
                                           turn <right> <up> <seconds>, mouse <right> <down> <seconds>,
                                           wait <seconds>, hold, release
                    [--while-held]         wait until the left trigger is held calmly for 7 seconds,
                                           and stop when it is let go or another button is pressed
    """;

using var stop = new CancellationTokenSource();
using var ended = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);
using var interrupted = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
using var hungUp = PosixSignalRegistration.Create(PosixSignal.SIGHUP, Stop);

using var game = new GameInFront();
using var aimer = new Aimer(() => game.Number, new(Games.UsualFolder), () => new());

try
{
    switch (args)
    {
        case ["serve", .. var rest]:
            var options = new Options(rest);
            var port = (int)options.Number("--port", Dsu.Port);
            var untilInputEnds = options.Has("--until-input-ends");
            options.End();
            if (untilInputEnds)
                new Thread(StopWhenInputEnds) { IsBackground = true }.Start();
            new Server(port, aimer).Run(stop.Token);
            return 0;
        case ["fake", .. var rest]:
            return Fake(new Options(rest));
        case ["settings", .. var rest]:
            SettingsCommand.Run(rest, Games.UsualFolder, Console.Out);
            return 0;
        case ["camera", var number, .. var rest]:
            return CameraCommand.Run(number, rest, Console.Out, stop.Token);
        case ["mouse", var number, .. var rest]:
            return CameraCommand.RunMouse(number, rest, Console.Out);
        case ["record", var path]:
            return Recorder.Run(path, stop.Token);
        case ["drive"]:
            using (var controller = new FakeController(Dsu.Port, aimer, stop.Token))
                new Drive(controller, stop.Token).Run(Console.In);
            return 0;
        case ["drive", "--while-held"]:
            if (!CalmHold.Wait(TimeSpan.FromMinutes(5), stop.Cancel, stop.Token))
            {
                Console.Error.WriteLine("nobody held the trigger calmly");
                return 3;
            }
            using (var controller = new FakeController(Dsu.Port, aimer, stop.Token))
                new Drive(controller, stop.Token).Run(Console.In);
            if (!stop.IsCancellationRequested)
                return 0;
            Console.Error.WriteLine("stopped: the trigger was let go or another button was pressed");
            return 4;
        default:
            Console.Error.WriteLine(Usage);
            return 2;
    }
}
catch (OperationCanceledException)
{
    return 1;
}
catch (FormatException e)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
catch (System.Net.Sockets.SocketException e)
{
    Console.Error.WriteLine($"cannot use the port: {e.Message}");
    return 1;
}

int Fake(Options options)
{
    var right = options.Number("--yaw", 0);
    var up = options.Number("--pitch", 0);
    var time = TimeSpan.FromSeconds(options.Number("--seconds", 2));
    var holdTrigger = !options.Has("--no-hold");
    var patience = TimeSpan.FromSeconds(options.Number("--wait", 5));
    var port = (int)options.Number("--port", Dsu.Port);
    options.End();
    if (right == 0 && up == 0)
        throw new FormatException("give --yaw or --pitch");
    if (time < TimeSpan.FromSeconds(0.1))
        throw new FormatException("--seconds must be at least 0.1");

    using var controller = new FakeController(port, aimer, stop.Token);
    if (!controller.WaitForGame(patience))
    {
        Console.Error.WriteLine("no settings for the game in front, and no mod that asks for motion");
        return 1;
    }
    controller.Rest(TimeSpan.FromSeconds(3), holdTrigger: false); // NOTE: at rest first, so that the mod can calibrate
    controller.Turn(right, up, time, holdTrigger);
    controller.Rest(TimeSpan.FromSeconds(0.5), holdTrigger: false);
    Console.WriteLine(FormattableString.Invariant($"sent yaw {right}, pitch {up} degrees over {time.TotalSeconds} s"));
    return 0;
}

void StopWhenInputEnds()
{
    while (Console.In.ReadLine() is not null) { }
    stop.Cancel();
}

void Stop(PosixSignalContext context)
{
    context.Cancel = true;
    stop.Cancel();
}

/// <summary>Takes options out of the command line one by one.</summary>
sealed class Options(IEnumerable<string> words)
{
    readonly List<string> words = [.. words];

    public bool Has(string name) => words.Remove(name);

    public double Number(string name, double usual)
    {
        var at = words.IndexOf(name);
        if (at < 0)
            return usual;
        if (at + 1 == words.Count || !double.TryParse(words[at + 1], CultureInfo.InvariantCulture, out var value))
            throw new FormatException($"{name} needs a number");
        words.RemoveRange(at, 2);
        return value;
    }

    public void End()
    {
        if (words.Count > 0)
            throw new FormatException($"unknown option {words[0]}");
    }
}
