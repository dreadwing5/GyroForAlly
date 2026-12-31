using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace GyroForAlly;

/// <summary>The socket, and the programs that asked for pad data in the last few seconds.</summary>
sealed class Subscribers : IDisposable
{
    const int LongestQuestion = 1024;
    const int LastSlot = 3;

    static readonly TimeSpan patience = TimeSpan.FromSeconds(5);

    readonly uint server = (uint)Environment.ProcessId;
    readonly Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
    readonly Dictionary<IPEndPoint, long> lastAsked = [];
    readonly byte[] question = new byte[LongestQuestion];
    readonly byte[] packet = new byte[Dsu.PadDataLength];
    uint counter;

    public Subscribers(int port) => socket.Bind(new IPEndPoint(IPAddress.Loopback, port));

    public int Handle => (int)socket.Handle;
    public int Count => lastAsked.Count;

    /// <summary>Answers all questions that wait.</summary>
    /// <param name="controller">The id of the controller in use, or null.</param>
    public void Answer(byte[]? controller)
    {
        while (socket.Poll(0, SelectMode.SelectRead))
        {
            EndPoint from = new IPEndPoint(IPAddress.Any, 0);
            try
            {
                var length = socket.ReceiveFrom(question, ref from);
                Answer(question.AsSpan(0, length), (IPEndPoint)from, controller);
            }
            catch (SocketException)
            {
                // NOTE: a program that has closed its socket. It is dropped when it stops asking.
            }
        }
    }

    public void Send(byte[] controller, in Pad pad, in Sample sample)
    {
        Dsu.WritePadData(packet, server, ++counter, controller, pad, sample);
        foreach (var (address, asked) in lastAsked)
        {
            if (Stopwatch.GetElapsedTime(asked) > patience)
                lastAsked.Remove(address);
            else
                Send(packet, address);
        }
    }

    public void Dispose() => socket.Dispose();

    void Answer(ReadOnlySpan<byte> data, IPEndPoint from, byte[]? controller)
    {
        if (!Dsu.IsQuestion(data, out var kind))
            return;
        switch (kind)
        {
            case Dsu.AskVersion:
                Send(Dsu.Version(server), from);
                break;
            case Dsu.AskPorts when data.Length >= Dsu.HeaderLength + 4:
                var slots = data[(Dsu.HeaderLength + 4)..];
                foreach (var slot in slots[..Math.Min(slots.Length, Math.Min((int)data[Dsu.HeaderLength], LastSlot + 1))])
                    Send(Dsu.PortInfo(server, slot, controller), from);
                break;
            case Dsu.PadData:
                if (!lastAsked.ContainsKey(from))
                    Log.Say($"{from} listens");
                lastAsked[from] = Stopwatch.GetTimestamp();
                break;
        }
    }

    void Send(byte[] data, IPEndPoint to)
    {
        try
        {
            socket.SendTo(data, to);
        }
        catch (SocketException)
        {
            // NOTE: nobody is there any more, or the buffer is full. The next reading comes in a moment.
        }
    }
}
