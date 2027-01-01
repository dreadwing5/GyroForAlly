// A 32-bit program that stands in for a game: it maps memory where the game has its own, the test fills that memory in,
// and for each number on stdin it updates that camera as the game does, through the class's list of functions.
typedef unsigned int u32;

struct answer {
    float yaw, pitch;
    u32 calls, argumentsRight;
};

static u32 calls, argumentsRight;

static int call(int number, u32 a, u32 b, u32 c) {
    int result;
    __asm__ volatile("int $0x80" : "=a"(result) : "a"(number), "b"(a), "c"(b), "d"(c) : "memory");
    return result;
}

static void map(u32 address, u32 length, u32 allowed) {
    const u32 arguments[] = {address, length, allowed, 0x32 /* private, anonymous, exactly there */, -1u, 0};
    call(90, (u32)arguments, 0, 0);
}

typedef __attribute__((thiscall)) u32 function(void*, float, void*);

__attribute__((thiscall, noinline)) static u32 update(void* camera, float seconds, void* other) {
    calls++;
    argumentsRight = seconds == 0.25f && other == (void*)0x1234;
    return (u32)camera ^ 0x5555;
}

// Stands in for the game's line of sight. It writes down what it was asked and says what the test wants: how far along something is.
__attribute__((thiscall, noinline)) static u32 ray(void* world, u32 mask, const float* from, const float* to, u32* result, u32 ignored) {
    u32* note = (u32*)0x500100;
    note[0]++;
    note[1] = (u32)world;
    note[2] = mask;
    note[3] = ignored;
    for (int i = 0; i < 3; i++) {
        ((float*)note)[4 + i] = from[i];
        ((float*)note)[7 + i] = to[i];
    }
    ((float*)result)[8] = *(float*)0x500200;
    result[9] = 2;
    return 0x12345601;
}

__attribute__((used, force_align_arg_pointer)) static void run(void) {
    map(0x400000, 0x1000, 1);  // the header: read
    map(0x401000, 0x1000, 5);  // the code: read and run
    map(0x402000, 0x1000, 1);  // constants
    map(0x403000, 0x1000, 3);  // data: read and write
    map(0x500000, 0x10000, 3); // the manager and the cameras
    map(0x600000, 0x1000, 3);  // the things in the game
    const u32 address = (u32)update;
    call(4, 1, (u32)&address, 4);
    const u32 rayAddress = (u32)ray;
    call(4, 1, (u32)&rayAddress, 4);
    unsigned char number;
    while (call(3, 0, (u32)&number, 1) == 1) {
        char* camera = (char*)0x50C000 + number * 0x1000;
        function** functions = *(function***)camera;
        const u32 result = functions[4](camera, 0.25f, (void*)0x1234);
        const int aims = number & 1;
        struct answer answer = {*(float*)(camera + (aims ? 0x7F8 : 0xD38)), *(float*)(camera + (aims ? 0x810 : 0xD50)), calls,
                                argumentsRight && result == ((u32)camera ^ 0x5555)};
        call(4, 1, (u32)&answer, sizeof answer);
    }
    call(1, 0, 0, 0);
}

__asm__(".globl _start\n_start: call run");
