using System.Buffers.Binary;
using System.Text;

namespace GyroForAlly;

/// <summary>The DSU protocol, also known as cemuhook: motion and buttons over UDP.</summary>
static class Dsu
{
    public const int Port = 26760;
    public const uint AskVersion = 0x100000;
    public const uint AskPorts = 0x100001;
    public const uint PadData = 0x100002;
    public const int PadDataLength = 100;
    public const int HeaderLength = 20;

    const ushort Protocol = 1001;
    const int InfoLength = 11;
    const byte Connected = 2;
    const byte FullGyro = 2;
    const byte Bluetooth = 2;
    const byte FullBattery = 5;
    const byte StickAtRest = 128;

    static readonly uint[] crcTable = MakeCrcTable();

    /// <summary>An id that stays the same for a controller, so that the mod can keep its calibration.</summary>
    public static byte[] IdFor(string key)
    {
        var crc = Crc(Encoding.UTF8.GetBytes(key));
        return [(byte)'T', (byte)'R', (byte)'G', (byte)crc, (byte)(crc >> 8), (byte)(crc >> 16)];
    }

    public static byte[] Version(uint server)
    {
        var packet = new byte[HeaderLength + 2];
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(HeaderLength), Protocol);
        return Seal(packet, server, AskVersion);
    }

    /// <summary>Only slot 0 is ever used. An id of null means that no controller is there.</summary>
    public static byte[] PortInfo(uint server, byte slot, byte[]? id)
    {
        var packet = new byte[HeaderLength + InfoLength + 1];
        if (slot == 0)
            WriteInfo(packet.AsSpan(HeaderLength), id);
        else
            packet[HeaderLength] = slot;
        return Seal(packet, server, AskPorts);
    }

    /// <summary>The packet for one reading, written into <paramref name="packet"/>, which must hold <see cref="PadDataLength"/> bytes.</summary>
    public static void WritePadData(byte[] packet, uint server, uint counter, byte[] id, in Pad pad, in Sample sample)
    {
        Array.Clear(packet);
        var body = packet.AsSpan();
        WriteInfo(body[HeaderLength..], id);
        body[31] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(body[32..], counter);
        BinaryPrimitives.WriteUInt32LittleEndian(body[36..], (uint)pad.Buttons);
        body.Slice(40, 4).Fill(StickAtRest);
        body[52] = pad.Buttons.HasFlag(Buttons.RightShoulder) ? byte.MaxValue : (byte)0;
        body[53] = pad.Buttons.HasFlag(Buttons.LeftShoulder) ? byte.MaxValue : (byte)0;
        body[54] = pad.RightTrigger;
        body[55] = pad.LeftTrigger;
        BinaryPrimitives.WriteUInt64LittleEndian(body[68..], sample.Microseconds);
        WriteAxes(body[76..], sample.Acceleration);
        WriteAxes(body[88..], sample.Turning);
        Seal(packet, server, PadData);
    }

    public static bool IsQuestion(ReadOnlySpan<byte> packet, out uint kind)
    {
        kind = 0;
        if (packet.Length < HeaderLength || !packet.StartsWith("DSUC"u8))
            return false;
        kind = BinaryPrimitives.ReadUInt32LittleEndian(packet[16..]);
        return true;
    }

    public static uint Crc(ReadOnlySpan<byte> data)
    {
        var crc = uint.MaxValue;
        foreach (var value in data)
            crc = (crc >> 8) ^ crcTable[(byte)(crc ^ value)];
        return ~crc;
    }

    static void WriteInfo(Span<byte> info, byte[]? id)
    {
        info[1] = id is null ? (byte)0 : Connected;
        info[2] = FullGyro;
        info[3] = Bluetooth;
        id?.CopyTo(info[4..]);
        info[10] = id is null ? (byte)0 : FullBattery;
    }

    static void WriteAxes(Span<byte> place, in Axes axes)
    {
        BinaryPrimitives.WriteSingleLittleEndian(place, (float)axes.X);
        BinaryPrimitives.WriteSingleLittleEndian(place[4..], (float)axes.Y);
        BinaryPrimitives.WriteSingleLittleEndian(place[8..], (float)axes.Z);
    }

    static byte[] Seal(byte[] packet, uint server, uint kind)
    {
        var span = packet.AsSpan();
        "DSUS"u8.CopyTo(span);
        BinaryPrimitives.WriteUInt16LittleEndian(span[4..], Protocol);
        BinaryPrimitives.WriteUInt16LittleEndian(span[6..], (ushort)(packet.Length - 16));
        BinaryPrimitives.WriteUInt32LittleEndian(span[12..], server);
        BinaryPrimitives.WriteUInt32LittleEndian(span[16..], kind);
        BinaryPrimitives.WriteUInt32LittleEndian(span[8..], Crc(span));
        return packet;
    }

    static uint[] MakeCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < table.Length; i++)
        {
            var value = i;
            for (var bit = 0; bit < 8; bit++)
                value = (value & 1) != 0 ? (value >> 1) ^ 0xEDB88320 : value >> 1;
            table[i] = value;
        }
        return table;
    }
}
