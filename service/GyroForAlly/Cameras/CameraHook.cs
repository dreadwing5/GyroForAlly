using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;

namespace GyroForAlly.Cameras;

/// <summary>
/// A small piece of our own code in a 32-bit game. The game runs it each time it is about to update a camera, and it adds what the hands turned since that camera's last update. So every picture gets exactly its share: writing the angles from outside, out of step with the game, makes the view judder.
/// </summary>
/// <remarks>
/// <para>We write running totals, and the code remembers for each camera which total it had. So nobody has to take turns: no lock, nothing lost and nothing counted twice, however many cameras the game updates in one picture.</para>
/// <para>A camera without an update for <see cref="Pause"/> ms is treated as new and starts from the total of now. So what the hands do in a menu, while the game loads or between two aims is forgotten.</para>
/// <para>A new camera may also get a turn that was prepared for its kind. It starts from the total less that turn, so the turn comes with its second update. In the first one the game may still set the camera up.</para>
/// </remarks>
sealed class CameraHook
{
    public const int CodeLength = 0x300;
    public const int DataLength = PreparedAt + 2 * PreparedLength;

    internal const int Pause = 100;
    internal const double Unit = 1e-6; // NOTE: radians. A total may run over: the difference stays right
    const float SteepestLook = 1.4f; // NOTE: 80 degrees; the game itself stops earlier in most places
    const int UpdateSlot = 4;

    // The data: what we write, then what only the code writes.
    const int Tick = 0;
    const int Yaw = 4;
    const int Pitch = 8;
    const int NextRow = 16;
    const int Question = 0x20; // NOTE: its number; the code answers by writing the same number
    const int Answer = 0x24;
    const int FirstRow = 0x30;
    const int RowLength = 16; // NOTE: camera, tick, yaw, pitch
    const int Rows = 32;
    const int From = FirstRow + Rows * RowLength;
    const int To = From + 16;
    const int ResultAt = To + 16;
    const int PreparedAt = ResultAt + 0x50; // NOTE: for each kind a yaw and a pitch; the code makes them 0 when it has used them
    const int PreparedLength = 8;
    const int HitAt = 0x20; // NOTE: how far along the line, from 0 to 1, then what was hit: 0 is nothing

    // The code: numbers it needs, then one function for each kind of camera.
    const int Mask = 0;
    const int UnitAt = 16;
    const int Limit = 20;
    const int Originals = 24;
    const int FirstFunction = 0x20;
    const int FunctionLength = 0x160;

    readonly GameMemory memory;
    readonly uint data;
    readonly Kind[] kinds;
    int yaw;
    int pitch;
    int question;

    /// <summary>A class of cameras: its list of functions, and where its objects keep the angles, in radians.</summary>
    internal readonly record struct Kind(string Name, uint Functions, uint Yaw, uint Pitch);

    /// <summary>The game's own function that follows a line until it hits something, as its cameras and weapons use it.</summary>
    /// <param name="World">Where the pointer to the world is. The function belongs to what the world has at +10.</param>
    /// <param name="Things">The table of all things in the game. A camera has the number of the one it follows, and the line goes through that one.</param>
    /// <param name="Mask">What stops the line.</param>
    internal readonly record struct Ray(uint Function, uint World, uint Things, uint Mask)
    {
        public const uint ThingLength = 0xD0;
        public const uint Followed = 0x1C8;
    }

    CameraHook(GameMemory memory, uint data, Kind[] kinds)
    {
        (this.memory, this.data, this.kinds) = (memory, data, kinds);
        memory.TryRead(data + Yaw, out yaw);
        memory.TryRead(data + Pitch, out pitch);
        memory.TryRead(data + Question, out question);
    }

    /// <summary>Null when it could not be put in, and then the game is as it was.</summary>
    /// <param name="code">Unused memory that the game may run.</param>
    /// <param name="data">Unused memory that the game may write.</param>
    /// <param name="ray">The cameras answer <see cref="Ask"/> with it.</param>
    public static CameraHook? PutInto(GameMemory memory, uint code, uint data, Kind kind, Kind other, Ray? ray = null)
    {
        Kind[] kinds = [kind, other];
        Span<uint> originals = stackalloc uint[kinds.Length];
        for (var i = 0; i < kinds.Length; i++)
        {
            if (!memory.TryRead(SlotOf(kinds[i]), out originals[i]))
                return null;
            // NOTE: ours is still in when the service has started again while the game ran on, maybe as an older version with its functions elsewhere.
            if (originals[i] - code < CodeLength && !memory.TryRead(code + Originals + (uint)i * 4, out originals[i]))
                return null;
        }
        var bytes = Assemble(code, data, kinds, originals, ray);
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

    /// <summary>The next new camera of this kind, 0 or 1, turns this far when it starts. In radians, as the game counts them.</summary>
    public bool Prepare(int kind, double yaw, double pitch)
    {
        ReadOnlySpan<int> turn = [(int)Math.Round(yaw / Unit), (int)Math.Round(pitch / Unit)];
        return memory.TryWrite(data + PreparedAt + (uint)(kind * PreparedLength), MemoryMarshal.AsBytes(turn));
    }

    /// <summary>What is in the way between these points? A camera finds out when the game updates it next. False while the last question has no answer yet.</summary>
    public bool Ask(Vector3 from, Vector3 to)
    {
        if (!memory.TryRead(data + Answer, out int answer) || answer != question)
            return false;
        ReadOnlySpan<Vector4> line = [new(from, 1), new(to, 1)];
        if (!memory.TryWrite(data + From, MemoryMarshal.AsBytes(line)))
            return false;
        // NOTE: the number goes last, so the code never sees half a line.
        return memory.TryWrite(data + Question, unchecked(++question));
    }

    /// <summary>The answer to the last question: how far along the line, from 0 to 1. Null while there is none.</summary>
    public float? Hit()
    {
        if (question == 0 || !memory.TryRead(data + Answer, out int answer) || answer != question)
            return null;
        Span<float> hit = stackalloc float[2];
        if (!memory.TryRead(data + ResultAt + HitAt, MemoryMarshal.AsBytes(hit)))
            return null;
        return BitConverter.SingleToInt32Bits(hit[1]) == 0 || !(hit[0] is >= 0 and <= 1) ? 1 : hit[0];
    }

    /// <summary>The cameras that the game has updated lately, one of each kind, or 0. Two at once mean that the picture is going over from one to the other.</summary>
    public (uint First, uint Second) InUse()
    {
        Span<uint> table = stackalloc uint[Rows * RowLength / 4];
        if (!memory.TryRead(data + Tick, out uint tick) || !memory.TryRead(data + FirstRow, MemoryMarshal.AsBytes(table)))
            return default;
        Span<(uint Camera, uint Age)> newest = [(0, Pause + 1), (0, Pause + 1)];
        for (var row = 0; row < table.Length; row += RowLength / 4)
        {
            var (camera, age) = (table[row], unchecked(tick - table[row + 1]));
            if (camera == 0 || age > Pause || !memory.TryRead(camera, out uint functions))
                continue;
            for (var i = 0; i < kinds.Length; i++)
                if (kinds[i].Functions == functions && age < newest[i].Age)
                    newest[i] = (camera, age);
        }
        return (newest[0].Camera, newest[1].Camera);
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

    static byte[] Assemble(uint code, uint data, Kind[] kinds, ReadOnlySpan<uint> originals, Ray? ray)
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
            Function(code, FunctionAt(code, i), data, i, kinds[i], originals[i], ray).CopyTo(bytes, FirstFunction + i * FunctionLength);
        }
        return bytes;
    }

    /// <summary>The game calls it with the camera in ecx. eax, edx and the xmm registers are free to use.</summary>
    static byte[] Function(uint code, uint start, uint data, int number, Kind kind, uint original, Ray? ray)
    {
        var prepared = data + PreparedAt + (uint)(number * PreparedLength);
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
        to.Mark("begin");
        to.Add([0x2B, 0x35], prepared); // sub esi,[yaw]
        to.Add([0x2B, 0x3D], prepared + 4); // sub edi,[pitch]
        to.Add([0x33, 0xC0]); // xor eax,eax
        to.Add([0xA3], prepared); // mov [yaw],eax
        to.Add([0xA3], prepared + 4); // mov [pitch],eax
        to.Jump(0xEB, "remember"); // jmp

        to.Mark("found");
        to.Add([0xA1], data + Tick); // mov eax,[tick]
        to.Add([0x2B, 0x42, 0x04]); // sub eax,[edx+4]
        to.Add([0x83, 0xF8, Pause]); // cmp eax,100
        to.Jump(0x77, "begin"); // ja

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
        if (ray is { } line)
        {
            to.Add([0x8B, 0x3D], data + Question); // mov edi,[question]
            to.Add([0x3B, 0x3D], data + Answer); // cmp edi,[answer]
            to.Jump(0x74, "end"); // je
            to.Add([0x8B, 0x15], line.World); // mov edx,[world]
            to.Add([0x85, 0xD2]); // test edx,edx
            to.Jump(0x74, "end"); // je
            to.Add([0x69, 0x81], Ray.Followed); // imul eax,[ecx+1C8],D0
            to.Number(Ray.ThingLength);
            to.Add([0x05], line.Things); // add eax,things
            to.Add([0x51]); // push ecx
            to.Add([0x50]); // push eax
            to.Add([0x68], data + ResultAt); // push result
            to.Add([0x68], data + To); // push to
            to.Add([0x68], data + From); // push from
            to.Add([0x68], line.Mask); // push mask
            to.Add([0x8B, 0x4A, 0x10]); // mov ecx,[edx+10]
            to.Call(line.Function); // NOTE: it takes its arguments off the stack
            to.Add([0x59]); // pop ecx
            to.Add([0x89, 0x3D], data + Answer); // mov [answer],edi
            to.Mark("end");
        }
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
            Number(number);
        }

        public void Number(uint number)
        {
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
        public void JumpTo(uint address) => Add([0xE9], From(address));

        public void Call(uint address) => Add([0xE8], From(address));

        uint From(uint address) => unchecked(address - (start + (uint)bytes.Count + 5));

        public byte[] Done(int longest)
        {
            foreach (var (at, mark) in jumps)
                bytes[at] = unchecked((byte)checked((sbyte)(marks[mark] - at - 1)));
            return bytes.Count <= longest ? [.. bytes] : throw new InvalidOperationException("the function is too long");
        }
    }
}
