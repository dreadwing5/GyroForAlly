using System.Globalization;
using System.Net.Sockets;
using System.Numerics;
using System.Runtime.InteropServices;
using GyroForAlly;
using GyroForAlly.Aiming;
using GyroForAlly.Cameras;

const string Usage = """
    gyro-for-ally serve                       turn the camera in the games that have settings in
                                           ~/.config/gyro-for-ally/games
                    [--until-input-ends]   stop when stdin is closed, so as not to outlive the plugin
    gyro-for-ally settings                    list the games that have settings, as JSON
    gyro-for-ally settings <game>             its settings, as JSON
                    [--new]                make the file first, if there is none
                    [Gyro.InvertY=1 ...]   change these; the game takes them at once
    gyro-for-ally camera <game>               show where the game's camera looks, until stopped
    gyro-for-ally record <file>               write down what the controller sends until stopped
    """;

using var stop = new CancellationTokenSource();
using var ended = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);
using var interrupted = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
using var hungUp = PosixSignalRegistration.Create(PosixSignal.SIGHUP, Stop);

try
{
    switch (args)
    {
        case ["serve"]:
            Serve();
            return 0;
        case ["serve", "--until-input-ends"]:
            new Thread(StopWhenInputEnds) { IsBackground = true }.Start();
            Serve();
            return 0;
        case ["settings", .. var rest]:
            SettingsCommand.Run(rest, Games.UsualFolder, Console.Out);
            return 0;
        case ["camera", var number]:
            return CameraCommand.Run(number, Console.Out, stop.Token);
        case ["record", var path]:
            return Recorder.Run(path, stop.Token);
        default:
            Console.Error.WriteLine(Usage);
            return 2;
    }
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
catch (SocketException)
{
    Console.Error.WriteLine("GyroForAlly already runs");
    return 1;
}

void Serve()
{
    // NOTE: two of us would fight over the camera. Linux frees this name when the program ends, however it ends.
    using var only = new Socket(AddressFamily.Unix, SocketType.Dgram, ProtocolType.Unspecified);
    only.Bind(new UnixDomainSocketEndPoint("\0gyro-for-ally"));
    using var game = new GameInFront();
    new Server(new(() => game.Number, new(Games.UsualFolder), showCrosshair: TellPanel)).Run(stop.Token);
}

// The panel draws the crosshair. Each line on stdout is how it looks from now on; {} is none.
void TellPanel(GameSettings? settings, Vector2 place) => SettingsCommand.Print(Console.Out, json =>
    {
        foreach (var (name, value) in settings?.AllOfCrosshair() ?? [])
            json.WriteString(name, value);
        if (settings is null)
            return;
        json.WriteString("Right", place.X.ToString("0.####", CultureInfo.InvariantCulture));
        json.WriteString("Up", place.Y.ToString("0.####", CultureInfo.InvariantCulture));
    });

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
