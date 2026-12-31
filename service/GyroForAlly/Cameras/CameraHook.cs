using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace GyroForAlly.Cameras;

/// <summary>
/// A small piece of our own code in a 32-bit game. The game runs it each time it is about to update a camera, and it adds what the hands turned since that camera's last update. So every picture gets exactly its share: writing the angles from outside, out of step with the game, makes the view judder.
/// </summary>
/// <remarks>
/// <para>We write running totals, and the code remembers for each camera which total it had. So nobody has to take turns: no lock, nothing lost and nothing counted twice, however many cameras the game updates in one picture.</para>
/// <para>A camera without an update for <see cref="Pause"/> ms is treated as new and starts from the total of now. So what the hands do in a menu, while the game loads or between two aims is forgotten.</para>
/// </remarks>
sealed class CameraHook
{
    public const int CodeLength = 0x200;
    public const int DataLength = 0x30 + Rows * RowLength;

    internal const int Pause = 100;
    internal const double Unit = 1e-6; // NOTE: radians. A total may run over: the difference stays right
    const float SteepestLook = 1.4f; // NOTE: 80 degrees; the game itself stops earlier in most places
    const int UpdateSlot = 4;

    // The data: what we write, then what only the code writes.
    const int Tick = 0;
    const int Yaw = 4;
    const int Pitch = 8;
    const int NextRow = 16;
    const int FirstRow = 0x30;
    const int RowLength = 16; // NOTE: camera, tick, yaw, pitch
    const int Rows = 32;

    // The code: numbers it needs, then one function for each kind of camera.
    const int Mask = 0;
    const int UnitAt = 16;
    const int Limit = 20;
    const int Originals = 24;
    const int FirstFunction = 0x20;
    const int FunctionLength = 0xF0;

    readonly GameMemory memory;
    readonly uint data;
    readonly Kind[] kinds;
    int yaw;
    int pitch;

    /// <summary>A class of cameras: its list of functions, and where its objects keep the angles, in radians.</summary>
    internal readonly record struct Kind(string Name, uint Functions, uint Yaw, uint Pitch);

    CameraHook(GameMemory memory, uint data, Kind[] kinds)
    {
        (this.memory, this.data, this.kinds) = (memory, data, kinds);
        memory.TryRead(data + Yaw, out yaw);
        memory.TryRead(data + Pitch, out pitch);
    }

    /// <summary>Null when it could not be put in, and then the game is as it was.</summary>
    /// <param name="code">Unused memory that the game may run.</param>
    /// <param name="data">Unused memory that the game may write.</param>
    public static CameraHook? PutInto(GameMemory memory, uint code, uint data, Kind kind, Kind other)
    {
        Kind[] kinds = [kind, other];
        Span<uint> originals = stackalloc uint[kinds.Length];
        for (var i = 0; i < kinds.Length; i++)
        {
            if (!memory.TryRead(SlotOf(kinds[i]), out originals[i]))
                return null;
            // NOTE: ours is still in when the service has started again while the game ran on.
            if (originals[i] == FunctionAt(code, i) && !memory.TryRead(code + Originals + (uint)i * 4, out originals[i]))
                return null;
        }
        var bytes = Assemble(code, data, kinds, originals);
        var now = new byte[bytes.Length];
        if (!memory.TryRead(code, now))
            return null;
        if (!now.AsSpan().SequenceEqual(bytes))
        {
            if (now.AsSpan().ContainsAnyExcept((byte)0))
            {
                if (!now.AsSpan(Mask, 16).SequenceEqual(bytes.AsSpan(Mask, 16)))
                    return null; // NOTE: not empty and not ours
                // NOTE: an older version of ours goes out first, so that the game never runs code that is half new.
                if (!SetSlots(memory, kinds, originals))
                    return null;
                Thread.Sleep(Pause);
            }
            if (!memory.TryWriteCode(code, bytes))
                return null;
        }
        Span<uint> ours = [FunctionAt(code, 0), FunctionAt(code, 1)];
        if (SetSlots(memory, kinds, ours))
            return new(memory, data, kinds);
        SetSlots(memory, kinds, originals);
        return null;
    }

    /// <summary>In radians, as the game counts them. False when the game is gone.</summary>
    public bool Add(double yaw, double pitch, long milliseconds)
    {
        this.yaw = unchecked(this.yaw + (int)Math.Round(yaw / Unit));
        this.pitch = unchecked(this.pitch + (int)Math.Round(pitch / Unit));
        ReadOnlySpan<int> all = [unchecked((int)milliseconds), this.yaw, this.pitch];
        return memory.TryWrite(data, MemoryMarshal.AsBytes(all));
    }

    /// <summary>The kinds of the cameras that the game has updated lately: 1 for the first, 2 for the second, 3 for both.</summary>
    public int KindsInUse()
    {
        Span<uint> table = stackalloc uint[Rows * RowLength / 4];
        if (!memory.TryRead(data + Tick, out uint tick) || !memory.TryRead(data + FirstRow, MemoryMarshal.AsBytes(table)))
            return 0;
        var found = 0;
        for (var row = 0; row < table.Length; row += RowLength / 4)
        {
            var (camera, last) = (table[row], table[row + 1]);
            if (camera == 0 || unchecked(tick - last) > Pause || !memory.TryRead(camera, out uint functions))
                continue;
            for (var i = 0; i < kinds.Length; i++)
                if (kinds[i].Functions == functions)
                    found |= 1 << i;
        }
        return found;
    }

    static uint SlotOf(Kind kind) => kind.Functions + UpdateSlot * 4;

    static uint FunctionAt(uint code, int index) => code + FirstFunction + (uint)(index * FunctionLength);

    static bool SetSlots(GameMemory memory, Kind[] kinds, ReadOnlySpan<uint> functions)
    {
        var done = true;
        for (var i = 0; i < kinds.Length; i++)
            done &= memory.TryWriteCode(SlotOf(kinds[i]), MemoryMarshal.AsBytes(functions.Slice(i, 1)));
        return done;
    }

    static byte[] Assemble(uint code, uint data, Kind[] kinds, ReadOnlySpan<uint> originals)
    {
        var bytes = new byte[CodeLength];
        bytes.AsSpan(Mask, 16).Fill(0xFF);
        for (var i = 3; i < 16; i += 4)
            bytes[i] = 0x7F; // NOTE: all but the sign
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(UnitAt), (float)Unit);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(Limit), SteepestLook);
        for (var i = 0; i < kinds.Length; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(Originals + i * 4), originals[i]);
            Function(code, FunctionAt(code, i), data, kinds[i], originals[i]).CopyTo(bytes, FirstFunction + i * FunctionLength);
        }
        return bytes;
    }

    /// <summary>The game calls it with the camera in ecx. eax, edx and the xmm registers are free to use.</summary>
    static byte[] Function(uint code, uint start, uint data, Kind kind, uint original)
    {
        var to = new Assembly(start);
        to.Add([0x56, 0x57]); // push esi; push edi
        to.Add([0x8B, 0x35], data + Yaw); // mov esi,[yaw]
        to.Add([0x8B, 0x3D], data + Pitch); // mov edi,[pitch]
        to.Add([0xBA], data + FirstRow); // mov edx,rows
        to.Mark("search");
        to.Add([0x39, 0x0A]); // cmp [edx],ecx
        to.Jump(0x74, "found"); // je
        to.Add([0x83, 0xC2, RowLength]); // add edx,16
        to.Add([0x81, 0xFA], data + FirstRow + Rows * RowLength); // cmp edx,end
        to.Jump(0x72, "search"); // jb

        // A camera we have not seen, or not for long: it gets the oldest row.
        to.Add([0x8B, 0x15], data + NextRow); // mov edx,[next]
        to.Add([0x83, 0xC2, RowLength]); // add edx,16
        to.Add([0x81, 0xE2], (Rows - 1) * RowLength); // and edx,...
        to.Add([0x89, 0x15], data + NextRow); // mov [next],edx
        to.Add([0x81, 0xC2], data + FirstRow); // add edx,rows
        to.Add([0x89, 0x0A]); // mov [edx],ecx
        to.Jump(0xEB, "remember"); // jmp

        to.Mark("found");
        to.Add([0xA1], data + Tick); // mov eax,[tick]
        to.Add([0x2B, 0x42, 0x04]); // sub eax,[edx+4]
        to.Add([0x83, 0xF8, Pause]); // cmp eax,100
        to.Jump(0x77, "remember"); // ja

        to.Add([0x8B, 0xC6, 0x2B, 0x42, 0x08]); // mov eax,esi; sub eax,[edx+8]
        to.Add([0xF3, 0x0F, 0x2A, 0xC0]); // cvtsi2ss xmm0,eax
        to.Add([0xF3, 0x0F, 0x59, 0x05], code + UnitAt); // mulss xmm0,[unit]
        to.Add([0xF3, 0x0F, 0x58, 0x81], kind.Yaw); // addss xmm0,[ecx+yaw]
        to.Add([0xF3, 0x0F, 0x11, 0x81], kind.Yaw); // movss [ecx+yaw],xmm0

        to.Add([0x8B, 0xC7, 0x2B, 0x42, 0x0C]); // mov eax,edi; sub eax,[edx+12]
        to.Add([0xF3, 0x0F, 0x2A, 0xC0]);
        to.Add([0xF3, 0x0F, 0x59, 0x05], code + UnitAt);
        to.Add([0xF3, 0x0F, 0x58, 0x81], kind.Pitch);
        to.Add([0x0F, 0x28, 0xC8]); // movaps xmm1,xmm0
        to.Add([0x0F, 0x54, 0x0D], code + Mask); // andps xmm1,[mask]
        to.Add([0x0F, 0x2F, 0x0D], code + Limit); // comiss xmm1,[limit]
        to.Jump(0x76, "tilt"); // jbe
        to.Add([0xF3, 0x0F, 0x10, 0x91], kind.Pitch); // movss xmm2,[ecx+pitch]
        to.Add([0x0F, 0x54, 0x15], code + Mask); // andps xmm2,[mask]
        to.Add([0x0F, 0x2F, 0xCA]); // comiss xmm1,xmm2
        to.Jump(0x73, "remember"); // jae: beyond the limit there is only the way back
        to.Mark("tilt");
        to.Add([0xF3, 0x0F, 0x11, 0x81], kind.Pitch);

        to.Mark("remember");
        to.Add([0xA1], data + Tick);
        to.Add([0x89, 0x42, 0x04]); // mov [edx+4],eax
        to.Add([0x89, 0x72, 0x08]); // mov [edx+8],esi
        to.Add([0x89, 0x7A, 0x0C]); // mov [edx+12],edi
        to.Add([0x5F, 0x5E]); // pop edi; pop esi
        to.JumpTo(original);
        return to.Done(FunctionLength);
    }

    /// <summary>Puts instructions behind each other and fills in the short jumps between them.</summary>
    sealed class Assembly(uint start)
    {
        readonly List<byte> bytes = [];
        readonly Dictionary<string, int> marks = [];
        readonly List<(int At, string Mark)> jumps = [];

        public void Add(ReadOnlySpan<byte> instruction) => bytes.AddRange(instruction);

        public void Add(ReadOnlySpan<byte> instruction, uint number)
        {
            Add(instruction);
            Span<byte> four = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(four, number);
            Add(four);
        }

        public void Mark(string name) => marks.Add(name, bytes.Count);

        public void Jump(byte instruction, string mark)
        {
            Add([instruction, 0]);
            jumps.Add((bytes.Count - 1, mark));
        }

        /// <summary>jmp to a function of the game.</summary>
        public void JumpTo(uint address) => Add([0xE9], unchecked(address - (start + (uint)bytes.Count + 5)));

        public byte[] Done(int longest)
        {
            foreach (var (at, mark) in jumps)
                bytes[at] = unchecked((byte)checked((sbyte)(marks[mark] - at - 1)));
            return bytes.Count <= longest ? [.. bytes] : throw new InvalidOperationException("the function is too long");
        }
    }
}
