using System.Globalization;
using System.Runtime.InteropServices;
using LinuxGyro;

const string Usage = """
    linux-gyro serve [--port N]            send the controller's motion to the mod
    linux-gyro fake [--yaw N] [--pitch N]  pretend that the controller turns: degrees right, degrees up
                    [--seconds N]          how long the turn takes (2)
                    [--no-hold]            do not hold the left trigger, so that the gyro stays off
                    [--wait N]             seconds to wait for the mod (5)
                    [--port N]             another port leaves the service alone
    """;

using var stop = new CancellationTokenSource();
using var ended = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);
using var interrupted = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
using var hungUp = PosixSignalRegistration.Create(PosixSignal.SIGHUP, Stop);

try
{
    switch (args)
    {
        case ["serve", .. var rest]:
            var options = new Options(rest);
            var port = (int)options.Number("--port", Dsu.Port);
            options.End();
            new Server(port).Run(stop.Token);
            return 0;
        case ["fake", .. var rest]:
            return Fake(new Options(rest)).Run(stop.Token);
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
catch (System.Net.Sockets.SocketException e)
{
    Console.Error.WriteLine($"cannot use the port: {e.Message}");
    return 1;
}

static FakeTurn Fake(Options options)
{
    var turn = new FakeTurn(
        options.Number("--yaw", 0),
        options.Number("--pitch", 0),
        TimeSpan.FromSeconds(options.Number("--seconds", 2)),
        !options.Has("--no-hold"),
        TimeSpan.FromSeconds(options.Number("--wait", 5)),
        (int)options.Number("--port", Dsu.Port)
    );
    options.End();
    if (turn is { Yaw: 0, Pitch: 0 })
        throw new FormatException("give --yaw or --pitch");
    if (turn.Duration < TimeSpan.FromSeconds(0.1))
        throw new FormatException("--seconds must be at least 0.1");
    return turn;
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
