// TR2013Gyro - gyro aiming for Tomb Raider (2013), loaded by Ultimate ASI Loader.
//
// Pipeline (per sensor sample, ~1 kHz):
//   gyro/accel (DSU server on the Linux side, or SDL3) -> GamepadMotionHelpers (auto-calibration + Player Space)
//   -> tightening -> soft tiered smoothing -> acceleration/sensitivity (RWS)
//   -> ratchet/enable button -> output (mouse deltas via SendInput for now).
//
// Settings live in TR2013Gyro.ini next to TombRaider.exe and are reloaded when the file changes.

#include <winsock2.h>
#include <windows.h>
#include <mmsystem.h>
#include <algorithm>
#include <atomic>
#include <cmath>
#include <cstdarg>
#include <cstdio>
#include <cstdint>
#include <cstring>
#include <map>
#include <vector>
#include <string>

#include <SDL3/SDL.h>
#include <MinHook.h>
#include "GamepadMotion.hpp"

namespace {

HMODULE g_module = nullptr;
FILE* g_log = nullptr;
std::atomic<bool> g_running{true};
std::string g_dir;  // game directory, with trailing backslash

// ---------------------------------------------------------------------------------------------
// Logging

void Log(const char* fmt, ...)
{
    if (!g_log) return;
    SYSTEMTIME t;
    GetLocalTime(&t);
    std::fprintf(g_log, "[%02d:%02d:%02d.%03d] ", t.wHour, t.wMinute, t.wSecond, t.wMilliseconds);
    va_list args;
    va_start(args, fmt);
    std::vfprintf(g_log, fmt, args);
    va_end(args);
    std::fputc('\n', g_log);
    std::fflush(g_log);
}

// ---------------------------------------------------------------------------------------------
// Settings

enum class GyroMode { Always, WhileHeld, OffWhileHeld, Toggle };

// A button from the ini: an SDL gamepad button, or a trigger (trigger = SDL axis index).
struct ButtonSpec {
    SDL_GamepadButton button = SDL_GAMEPAD_BUTTON_INVALID;
    int trigger = -1;
    bool Valid() const { return trigger >= 0 || button != SDL_GAMEPAD_BUTTON_INVALID; }
};

ButtonSpec ParseButton(const std::string& name)
{
    ButtonSpec b;
    const char* n = name.c_str();
    if (!_stricmp(n, "lefttrigger")) b.trigger = SDL_GAMEPAD_AXIS_LEFT_TRIGGER;
    else if (!_stricmp(n, "righttrigger")) b.trigger = SDL_GAMEPAD_AXIS_RIGHT_TRIGGER;
    else if (!_stricmp(n, "l4")) b.button = SDL_GAMEPAD_BUTTON_LEFT_PADDLE1;   // left back button
    else if (!_stricmp(n, "r4")) b.button = SDL_GAMEPAD_BUTTON_RIGHT_PADDLE1;  // right back button
    else if (!_stricmp(n, "menu")) b.button = SDL_GAMEPAD_BUTTON_START;
    else if (!_stricmp(n, "view")) b.button = SDL_GAMEPAD_BUTTON_BACK;
    else b.button = SDL_GetGamepadButtonFromString(n);
    return b;
}

// "lefttrigger, l4" -> both buttons; gyro activates while any of them is held.
std::vector<ButtonSpec> ParseButtonList(const std::string& list, std::string& unknown)
{
    std::vector<ButtonSpec> out;
    size_t start = 0;
    while (start <= list.size()) {
        size_t end = list.find(',', start);
        if (end == std::string::npos) end = list.size();
        std::string name = list.substr(start, end - start);
        name.erase(0, name.find_first_not_of(" \t"));
        name.erase(name.find_last_not_of(" \t") + 1);
        if (!name.empty()) {
            ButtonSpec b = ParseButton(name);
            if (b.Valid()) out.push_back(b);
            else unknown += (unknown.empty() ? "" : ", ") + name;
        }
        start = end + 1;
    }
    return out;
}

struct Settings {
    bool enabled = true;             // master switch
    // Sensitivity: degrees the camera turns per degree the device turns (Real World Sensitivity).
    float sensitivity = 2.0f;
    float verticalScale = 0.8f;      // pitch sensitivity relative to yaw
    bool invertX = false;
    bool invertY = false;
    float yawRelax = 1.41f;          // Player Space yaw relax factor

    // Acceleration: sensitivity ramps from sensitivity -> accelSensitivity between these speeds (deg/s).
    float accelSensitivity = 2.0f;   // equal to sensitivity = acceleration off
    float accelLowSpeed = 0.0f;
    float accelHighSpeed = 75.0f;

    float tighteningThreshold = 3.0f; // deg/s; below this, input is scaled down to kill hand jitter
    float smoothingThreshold = 6.0f;  // deg/s; below this, input is (partly) smoothed
    float smoothingTime = 0.125f;     // seconds

    GyroMode mode = GyroMode::WhileHeld;
    std::vector<ButtonSpec> buttons{ParseButton("lefttrigger")};
    bool aimOnly = false;             // only apply gyro while left trigger (aim) is held

    float mouseCountsPerDegree = 10.0f; // game-specific: mouse counts per degree of camera turn
    bool dsuEnabled = true;
    int dsuPort = 26760;
    bool debug = false;
};

Settings g_cfg;
FILETIME g_iniTime{};

const char* kDefaultIni =
    "; TR2013Gyro settings. Saved changes are picked up while the game is running.\n"
    "\n"
    "[Gyro]\n"
    "; 0 = gyro off completely.\n"
    "Enabled=1\n"
    "; Real World Sensitivity: camera degrees per degree you turn the device. 1.0 = 1:1.\n"
    "Sensitivity=2.0\n"
    "; Pitch sensitivity relative to yaw.\n"
    "VerticalScale=0.8\n"
    "InvertX=0\n"
    "InvertY=0\n"
    "; Player Space: how much rolling the device also turns you (1.41 recommended, 1.0 = less).\n"
    "YawRelaxFactor=1.41\n"
    "\n"
    "; Acceleration: sensitivity ramps toward AccelSensitivity as turning speed goes from\n"
    "; AccelLowSpeed to AccelHighSpeed (deg/s). Set AccelSensitivity = Sensitivity to disable.\n"
    "AccelSensitivity=2.0\n"
    "AccelLowSpeed=0\n"
    "AccelHighSpeed=75\n"
    "\n"
    "; Tightening: movement slower than this (deg/s) is scaled down, so a steady hand stays still.\n"
    "TighteningThreshold=3\n"
    "; Soft tiered smoothing: movement slower than this (deg/s) is smoothed over SmoothingTime seconds.\n"
    "SmoothingThreshold=6\n"
    "SmoothingTime=0.125\n"
    "\n"
    "[Button]\n"
    "; Always | WhileHeld | OffWhileHeld (ratchet) | Toggle\n"
    "Mode=WhileHeld\n"
    "; One or more buttons, comma separated; gyro reacts while any of them is held. Names:\n"
    "; lefttrigger righttrigger leftshoulder rightshoulder l4 r4 leftstick rightstick a b x y view menu\n"
    "; dpup dpdown dpleft dpright (l4 / r4 = left / right back buttons). Example: Button=lefttrigger,l4\n"
    "; (In Tomb Raider the left trigger aims and the right trigger fires.)\n"
    "Button=lefttrigger\n"
    "; 1 = gyro only while aiming (left trigger held).\n"
    "AimOnly=0\n"
    "\n"
    "[Output]\n"
    "; Mouse counts sent per degree of camera turn. Tune this so Sensitivity=1.0 feels 1:1\n"
    "; (turn the device 90 degrees, the camera should turn 90 degrees).\n"
    "MouseCountsPerDegree=10\n"
    "\n"
    "[DSU]\n"
    "; Read gyro from a DSU (cemuhook) server, e.g. tools/tr2013gyro-dsu.py on the Linux side.\n"
    "; Used whenever it is sending data; otherwise gyro comes from the gamepad via SDL.\n"
    "Enabled=1\n"
    "Port=26760\n"
    "\n"
    "[Debug]\n"
    "; 1 = log processed gyro output once per second.\n"
    "Log=0\n";

std::string IniPath() { return g_dir + "TR2013Gyro.ini"; }

float IniFloat(const char* sec, const char* key, float def)
{
    char buf[64], defBuf[32];
    std::snprintf(defBuf, sizeof(defBuf), "%g", def);
    GetPrivateProfileStringA(sec, key, defBuf, buf, sizeof(buf), IniPath().c_str());
    return float(std::atof(buf));
}

std::string IniString(const char* sec, const char* key, const char* def)
{
    char buf[128];
    GetPrivateProfileStringA(sec, key, def, buf, sizeof(buf), IniPath().c_str());
    return buf;
}

bool IniChanged()
{
    WIN32_FILE_ATTRIBUTE_DATA a;
    if (!GetFileAttributesExA(IniPath().c_str(), GetFileExInfoStandard, &a)) return false;
    if (CompareFileTime(&a.ftLastWriteTime, &g_iniTime) == 0) return false;
    g_iniTime = a.ftLastWriteTime;
    return true;
}

void LoadSettings()
{
    if (GetFileAttributesA(IniPath().c_str()) == INVALID_FILE_ATTRIBUTES) {
        if (FILE* f = std::fopen(IniPath().c_str(), "w")) {
            std::fputs(kDefaultIni, f);
            std::fclose(f);
            Log("Wrote default %s", IniPath().c_str());
        }
    }

    Settings s;
    s.enabled = IniFloat("Gyro", "Enabled", 1) != 0;
    s.sensitivity = IniFloat("Gyro", "Sensitivity", s.sensitivity);
    s.verticalScale = IniFloat("Gyro", "VerticalScale", s.verticalScale);
    s.invertX = IniFloat("Gyro", "InvertX", 0) != 0;
    s.invertY = IniFloat("Gyro", "InvertY", 0) != 0;
    s.yawRelax = IniFloat("Gyro", "YawRelaxFactor", s.yawRelax);
    s.accelSensitivity = IniFloat("Gyro", "AccelSensitivity", s.sensitivity);
    s.accelLowSpeed = IniFloat("Gyro", "AccelLowSpeed", s.accelLowSpeed);
    s.accelHighSpeed = IniFloat("Gyro", "AccelHighSpeed", s.accelHighSpeed);
    s.tighteningThreshold = IniFloat("Gyro", "TighteningThreshold", s.tighteningThreshold);
    s.smoothingThreshold = IniFloat("Gyro", "SmoothingThreshold", s.smoothingThreshold);
    s.smoothingTime = IniFloat("Gyro", "SmoothingTime", s.smoothingTime);

    std::string mode = IniString("Button", "Mode", "WhileHeld");
    if (!_stricmp(mode.c_str(), "Always")) s.mode = GyroMode::Always;
    else if (!_stricmp(mode.c_str(), "WhileHeld")) s.mode = GyroMode::WhileHeld;
    else if (!_stricmp(mode.c_str(), "Toggle")) s.mode = GyroMode::Toggle;
    else if (!_stricmp(mode.c_str(), "OffWhileHeld")) s.mode = GyroMode::OffWhileHeld;
    else s.mode = GyroMode::WhileHeld;

    std::string button = IniString("Button", "Button", "lefttrigger");
    std::string unknown;
    s.buttons = ParseButtonList(button, unknown);
    if (!unknown.empty()) Log("Unknown button name(s) ignored: %s", unknown.c_str());
    if (s.buttons.empty() && s.mode != GyroMode::Always) {
        Log("No valid gyro button in '%s', gyro will stay always on", button.c_str());
        s.mode = GyroMode::Always;
    }
    s.aimOnly = IniFloat("Button", "AimOnly", 0) != 0;
    s.mouseCountsPerDegree = IniFloat("Output", "MouseCountsPerDegree", s.mouseCountsPerDegree);
    s.debug = IniFloat("Debug", "Log", 0) != 0;
    s.dsuEnabled = IniFloat("DSU", "Enabled", 1) != 0;
    s.dsuPort = int(IniFloat("DSU", "Port", 26760));

    g_cfg = s;
    Log("Settings: %s, sens %.2f (accel %.2f @ %.0f-%.0f deg/s) vert %.2f tighten %.1f smooth %.1f/%.3fs "
        "mode %s button %s aimOnly %d counts/deg %.2f",
        s.enabled ? "enabled" : "DISABLED", s.sensitivity, s.accelSensitivity, s.accelLowSpeed, s.accelHighSpeed, s.verticalScale,
        s.tighteningThreshold, s.smoothingThreshold, s.smoothingTime, mode.c_str(), button.c_str(),
        s.aimOnly, s.mouseCountsPerDegree);
}

// ---------------------------------------------------------------------------------------------
// Gyro processing (thresholds and formulas follow GyroWiki / Jibb Smart's recommendations)

struct GyroProcessor {
    float smoothX = 0.0f, smoothY = 0.0f;

    void Reset() { smoothX = smoothY = 0.0f; }

    // in/out: deg/s in player space. Returns camera deg/s.
    void Process(float& x, float& y, float dt, const Settings& s)
    {
        float mag = std::sqrt(x * x + y * y);

        // Tightening: scale down slow movement so a steady hand doesn't wobble the camera.
        if (s.tighteningThreshold > 0.0f && mag < s.tighteningThreshold) {
            float k = mag / s.tighteningThreshold;
            x *= k;
            y *= k;
            mag *= k;
        }

        // Soft tiered smoothing: fully direct above threshold, fully smoothed below half of it.
        if (s.smoothingThreshold > 0.0f && s.smoothingTime > 0.0f) {
            float lo = s.smoothingThreshold * 0.5f, hi = s.smoothingThreshold;
            float direct = std::clamp((mag - lo) / (hi - lo), 0.0f, 1.0f);
            float alpha = 1.0f - std::exp(-dt / s.smoothingTime);
            smoothX += (x * (1.0f - direct) - smoothX) * alpha;
            smoothY += (y * (1.0f - direct) - smoothY) * alpha;
            x = x * direct + smoothX;
            y = y * direct + smoothY;
        }

        // Acceleration curve on top of the base Real World Sensitivity.
        float sens = s.sensitivity;
        if (s.accelSensitivity != s.sensitivity && s.accelHighSpeed > s.accelLowSpeed) {
            float t = std::clamp((mag - s.accelLowSpeed) / (s.accelHighSpeed - s.accelLowSpeed), 0.0f, 1.0f);
            sens = s.sensitivity + (s.accelSensitivity - s.sensitivity) * t;
        }
        x *= sens;
        y *= sens * s.verticalScale;
    }
};

// ---------------------------------------------------------------------------------------------
// Output: mouse deltas. Only sent while the game window is in the foreground.

bool GameHasFocus()
{
    HWND fg = GetForegroundWindow();
    DWORD pid = 0;
    if (fg) GetWindowThreadProcessId(fg, &pid);
    return pid == GetCurrentProcessId();
}

struct MouseOutput {
    float remX = 0.0f, remY = 0.0f;

    void Reset() { remX = remY = 0.0f; }

    // yawDeg/pitchDeg: camera degrees to turn this step (positive = right / up).
    void Send(float yawDeg, float pitchDeg, const Settings& s)
    {
        remX += yawDeg * s.mouseCountsPerDegree;
        remY += -pitchDeg * s.mouseCountsPerDegree;  // mouse +y = look down
        LONG dx = LONG(remX), dy = LONG(remY);
        if (!dx && !dy) return;
        remX -= float(dx);
        remY -= float(dy);

        INPUT in{};
        in.type = INPUT_MOUSE;
        in.mi.dx = dx;
        in.mi.dy = dy;
        in.mi.dwFlags = MOUSEEVENTF_MOVE;
        SendInput(1, &in, sizeof(in));
    }
};

// ---------------------------------------------------------------------------------------------
// Gamepad

bool HasMotion(SDL_Gamepad* gp)
{
    return gp && SDL_GamepadHasSensor(gp, SDL_SENSOR_GYRO) && SDL_GamepadHasSensor(gp, SDL_SENSOR_ACCEL);
}

// Prefers a gamepad with motion sensors; otherwise opens the first gamepad anyway so its buttons
// (ratchet, aim trigger) are available while gyro comes from DSU.
SDL_Gamepad* OpenBestGamepad()
{
    int count = 0;
    SDL_JoystickID* ids = SDL_GetGamepads(&count);
    SDL_JoystickID chosen = 0;
    for (int i = 0; ids && i < count; ++i) {
        SDL_Gamepad* gp = SDL_OpenGamepad(ids[i]);
        bool motion = HasMotion(gp);
        if (gp) SDL_CloseGamepad(gp);
        if (motion) { chosen = ids[i]; break; }
        if (!chosen) chosen = ids[i];
    }
    SDL_free(ids);
    if (!chosen) return nullptr;

    SDL_Gamepad* gp = SDL_OpenGamepad(chosen);
    if (!gp) return nullptr;
    if (HasMotion(gp)) {
        SDL_SetGamepadSensorEnabled(gp, SDL_SENSOR_GYRO, true);
        SDL_SetGamepadSensorEnabled(gp, SDL_SENSOR_ACCEL, true);
    }
    return gp;
}

// ---------------------------------------------------------------------------------------------
// DSU (cemuhook) client: subscribes to slot 0 of a server on 127.0.0.1 and yields motion samples.

uint32_t Crc32(const uint8_t* data, size_t len)
{
    uint32_t crc = 0xFFFFFFFFu;
    for (size_t i = 0; i < len; ++i) {
        crc ^= data[i];
        for (int k = 0; k < 8; ++k) crc = (crc >> 1) ^ (0xEDB88320u & (0u - (crc & 1u)));
    }
    return ~crc;
}

struct DsuClient {
    SOCKET sock = INVALID_SOCKET;
    sockaddr_in server{};
    uint32_t id = 0;
    DWORD nextRequest = 0, lastPacket = 0;
    uint64_t lastTs = 0;
    uint64_t lastMac = 0;
    bool announced = false;

    bool Open(int port)
    {
        WSADATA wsa;
        if (WSAStartup(MAKEWORD(2, 2), &wsa) != 0) return false;
        sock = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP);
        if (sock == INVALID_SOCKET) return false;
        u_long nonblocking = 1;
        ioctlsocket(sock, FIONBIO, &nonblocking);
        server.sin_family = AF_INET;
        server.sin_port = htons(u_short(port));
        server.sin_addr.s_addr = htonl(INADDR_LOOPBACK);
        id = GetTickCount() ^ GetCurrentProcessId();
        return true;
    }

    // Latest button state from the server (DSU layout): [0] share L3 R3 options up right down left,
    // [1] L2 R2 L1 R1 north east south west, [2] home,
    // [3] touchpad byte; our helper adds 0x02 = left back button, 0x04 = right back button.
    uint8_t buttons[4] = {};
    uint8_t l2 = 0, r2 = 0;

    bool Active() const { return lastPacket && GetTickCount() - lastPacket < 500; }

    void RequestIfDue()
    {
        DWORD now = GetTickCount();
        if (sock == INVALID_SOCKET || now < nextRequest) return;
        nextRequest = now + 1000;
        uint8_t pkt[28] = {'D', 'S', 'U', 'C'};
        uint16_t version = 1001, length = 12;
        uint32_t type = 0x100002;
        std::memcpy(pkt + 4, &version, 2);
        std::memcpy(pkt + 6, &length, 2);
        std::memcpy(pkt + 12, &id, 4);
        std::memcpy(pkt + 16, &type, 4);
        // pkt[20] = 0 (all pads), slot 0, mac zeros
        uint32_t crc = Crc32(pkt, sizeof(pkt));
        std::memcpy(pkt + 8, &crc, 4);
        sendto(sock, reinterpret_cast<const char*>(pkt), sizeof(pkt), 0,
               reinterpret_cast<const sockaddr*>(&server), sizeof(server));
    }

    // Calls fn(gyroDegPerSec[3], accelG[3], dt, deviceMac) for each new sample.
    template <typename Fn>
    void Poll(Fn&& fn)
    {
        if (sock == INVALID_SOCKET) return;
        RequestIfDue();
        uint8_t buf[256];
        for (;;) {
            int n = recv(sock, reinterpret_cast<char*>(buf), sizeof(buf), 0);
            if (n <= 0) break;
            uint32_t type;
            if (n < 100 || std::memcmp(buf, "DSUS", 4) != 0) continue;
            std::memcpy(&type, buf + 16, 4);
            if (type != 0x100002 || buf[20] != 0 || buf[31] != 1) continue;

            uint64_t ts;
            float accel[3], gyro[3];
            std::memcpy(&ts, buf + 68, 8);
            std::memcpy(accel, buf + 76, 12);
            std::memcpy(gyro, buf + 88, 12);
            std::memcpy(buttons, buf + 36, 4);
            r2 = buf[54];
            l2 = buf[55];
            if (!announced) {
                Log("DSU server on port %d is sending motion data", ntohs(server.sin_port));
                announced = true;
            }
            lastPacket = GetTickCount();
            uint64_t mac = 0;
            std::memcpy(&mac, buf + 24, 6);
            if (mac != lastMac) {  // the server switched to another controller
                lastMac = mac;
                lastTs = 0;
            }
            float dt = lastTs && ts > lastTs ? float(ts - lastTs) * 1e-6f : 0.0f;
            lastTs = ts;
            if (dt > 0.0f && dt < 0.1f) fn(gyro, accel, dt, mac);
        }
        if (announced && !Active()) {
            Log("DSU data stopped");
            announced = false;
            lastTs = 0;
        }
    }
};

// Debug: logs every controller the game process can see, via XInput and SDL.
void LogVisibleControllers()
{
    typedef DWORD(WINAPI * XInputGetStateFn)(DWORD, void*);
    static XInputGetStateFn getState = [] {
        for (const char* dll : {"xinput1_4.dll", "xinput1_3.dll", "xinput9_1_0.dll"})
            if (HMODULE m = LoadLibraryA(dll)) return (XInputGetStateFn)(void*)GetProcAddress(m, "XInputGetState");
        return (XInputGetStateFn) nullptr;
    }();
    char line[256] = "XInput slots:";
    for (DWORD i = 0; i < 4 && getState; ++i) {
        uint8_t state[16] = {};
        DWORD r = getState(i, state);
        std::snprintf(line + std::strlen(line), sizeof(line) - std::strlen(line), " %lu=%s", i,
                      r == ERROR_SUCCESS ? "connected" : "-");
    }
    Log("%s", getState ? line : "XInput not available");

    int count = 0;
    SDL_JoystickID* ids = SDL_GetJoysticks(&count);
    Log("SDL joysticks: %d", count);
    for (int i = 0; ids && i < count; ++i)
        Log("  '%s' path=%s gamepad=%d", SDL_GetJoystickNameForID(ids[i]),
            SDL_GetJoystickPathForID(ids[i]) ? SDL_GetJoystickPathForID(ids[i]) : "?", SDL_IsGamepad(ids[i]));
    SDL_free(ids);
}

// Reads a button from DSU while the server is sending (its controller is the one in use),
// otherwise from the SDL gamepad.
bool ButtonDown(const ButtonSpec& b, SDL_Gamepad* gp, const DsuClient& dsu)
{
    if (dsu.Active()) {
        if (b.trigger == SDL_GAMEPAD_AXIS_LEFT_TRIGGER) return dsu.l2 > 128;
        if (b.trigger == SDL_GAMEPAD_AXIS_RIGHT_TRIGGER) return dsu.r2 > 128;
        auto bit = [&](int byte, uint8_t mask) { return (dsu.buttons[byte] & mask) != 0; };
        switch (b.button) {
        case SDL_GAMEPAD_BUTTON_BACK: return bit(0, 0x01);
        case SDL_GAMEPAD_BUTTON_LEFT_STICK: return bit(0, 0x02);
        case SDL_GAMEPAD_BUTTON_RIGHT_STICK: return bit(0, 0x04);
        case SDL_GAMEPAD_BUTTON_START: return bit(0, 0x08);
        case SDL_GAMEPAD_BUTTON_DPAD_UP: return bit(0, 0x10);
        case SDL_GAMEPAD_BUTTON_DPAD_RIGHT: return bit(0, 0x20);
        case SDL_GAMEPAD_BUTTON_DPAD_DOWN: return bit(0, 0x40);
        case SDL_GAMEPAD_BUTTON_DPAD_LEFT: return bit(0, 0x80);
        case SDL_GAMEPAD_BUTTON_LEFT_SHOULDER: return bit(1, 0x04);
        case SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER: return bit(1, 0x08);
        case SDL_GAMEPAD_BUTTON_NORTH: return bit(1, 0x10);
        case SDL_GAMEPAD_BUTTON_EAST: return bit(1, 0x20);
        case SDL_GAMEPAD_BUTTON_SOUTH: return bit(1, 0x40);
        case SDL_GAMEPAD_BUTTON_WEST: return bit(1, 0x80);
        case SDL_GAMEPAD_BUTTON_GUIDE: return bit(2, 0x01);
        case SDL_GAMEPAD_BUTTON_LEFT_PADDLE1: return bit(3, 0x02);
        case SDL_GAMEPAD_BUTTON_RIGHT_PADDLE1: return bit(3, 0x04);
        default: return false;
        }
    }
    if (!gp) return false;
    if (b.trigger >= 0) return SDL_GetGamepadAxis(gp, SDL_GamepadAxis(b.trigger)) > 16000;
    return b.button != SDL_GAMEPAD_BUTTON_INVALID && SDL_GetGamepadButton(gp, b.button);
}

DWORD WINAPI GyroThread(LPVOID)
{
    // Our thread never owns a focused window, so allow input while "in background".
    SDL_SetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, "1");
    // Our thread has no message loop, so let SDL run its own for device hotplug notifications.
    SDL_SetHint(SDL_HINT_JOYSTICK_THREAD, "1");
    if (!SDL_Init(SDL_INIT_GAMEPAD)) {
        Log("SDL_Init failed: %s", SDL_GetError());
        return 1;
    }
    Log("SDL %d.%d.%d initialised", SDL_MAJOR_VERSION, SDL_MINOR_VERSION, SDL_MICRO_VERSION);

    LoadSettings();
    IniChanged();  // record the current timestamp

    timeBeginPeriod(1);
    // One motion state (calibration, gravity) per physical controller. Key 0 = the SDL gamepad,
    // otherwise the DSU device MAC.
    std::map<uint64_t, GamepadMotion> motions;
    auto motionFor = [&](uint64_t key) -> GamepadMotion& {
        auto it = motions.find(key);
        if (it == motions.end()) {
            it = motions.emplace(key, GamepadMotion()).first;
            it->second.SetCalibrationMode(GamepadMotionHelpers::Stillness | GamepadMotionHelpers::SensorFusion);
        }
        return it->second;
    };
    uint64_t motionKey = 0;
    GyroProcessor proc;
    MouseOutput mouse;
    SDL_Gamepad* gamepad = nullptr;
    DsuClient dsu;
    if (g_cfg.dsuEnabled && !dsu.Open(g_cfg.dsuPort)) Log("DSU socket setup failed (%d)", WSAGetLastError());
    enum class Source { None, Dsu, Sdl } source = Source::None;

    LARGE_INTEGER freq, last, now;
    QueryPerformanceFrequency(&freq);
    QueryPerformanceCounter(&last);
    DWORD nextScan = 0, nextReport = 0, nextIniCheck = 0;
    bool toggledOn = true, buttonWasDown = false, warnedNoGamepad = false;
    float reportYaw = 0.0f, reportPitch = 0.0f;

    while (g_running) {
        SDL_UpdateGamepads();

        DWORD tick = GetTickCount();
        if (tick >= nextIniCheck) {
            nextIniCheck = tick + 500;
            if (IniChanged()) LoadSettings();
        }

        if (gamepad && !SDL_GamepadConnected(gamepad)) {
            Log("Gamepad disconnected");
            SDL_CloseGamepad(gamepad);
            gamepad = nullptr;
            motionFor(0).Reset();
            proc.Reset();
            mouse.Reset();
        }
        // (Re)scan when there is no gamepad, or ours has no motion sensors (one may appear later).
        if ((!gamepad || !HasMotion(gamepad)) && tick >= nextScan) {
            nextScan = tick + 2000;
            SDL_Gamepad* best = OpenBestGamepad();
            if (best && (!gamepad || HasMotion(best))) {
                if (gamepad) SDL_CloseGamepad(gamepad);
                gamepad = best;
                if (HasMotion(gamepad))
                    Log("Using gamepad '%s' (gyro %.0f Hz)", SDL_GetGamepadName(gamepad),
                        SDL_GetGamepadSensorDataRate(gamepad, SDL_SENSOR_GYRO));
                else
                    Log("Using gamepad '%s' for buttons (no motion sensors; gyro must come from DSU)",
                        SDL_GetGamepadName(gamepad));
            } else if (best) {
                SDL_CloseGamepad(best);  // same situation as before, keep the current one
            }
            if (!gamepad && !warnedNoGamepad) {
                Log("No gamepad found yet; retrying every 2 s");
                warnedNoGamepad = true;
            }
        }

        QueryPerformanceCounter(&now);
        float dt = float(now.QuadPart - last.QuadPart) / float(freq.QuadPart);
        last = now;

        // Feed motion: DSU samples when the server is sending, otherwise the gamepad's sensors.
        if (g_cfg.dsuEnabled) {
            dsu.Poll([&](const float* gyro, const float* accel, float sampleDt, uint64_t mac) {
                if (source != Source::Dsu) { proc.Reset(); source = Source::Dsu; Log("Gyro source: DSU"); }
                if (mac != motionKey) {
                    motionKey = mac;
                    proc.Reset();
                    Log("DSU controller changed (id %012llx)", (unsigned long long)mac);
                }
                motionFor(mac).ProcessMotion(gyro[0], gyro[1], gyro[2], accel[0], accel[1], accel[2], sampleDt);
            });
        }
        if (!dsu.Active() && HasMotion(gamepad)) {
            if (source != Source::Sdl) { motionKey = 0; proc.Reset(); source = Source::Sdl; Log("Gyro source: SDL gamepad"); }
            float gyro[3] = {}, accel[3] = {};
            SDL_GetGamepadSensorData(gamepad, SDL_SENSOR_GYRO, gyro, 3);
            SDL_GetGamepadSensorData(gamepad, SDL_SENSOR_ACCEL, accel, 3);

            // SDL: rad/s and m/s^2. GamepadMotionHelpers: deg/s and g.
            constexpr float kRadToDeg = 57.2957795f, kInvG = 1.0f / SDL_STANDARD_GRAVITY;
            motionFor(0).ProcessMotion(gyro[0] * kRadToDeg, gyro[1] * kRadToDeg, gyro[2] * kRadToDeg,
                                 accel[0] * kInvG, accel[1] * kInvG, accel[2] * kInvG, dt);
        }
        if (!dsu.Active() && !HasMotion(gamepad) && source != Source::None) {
            source = Source::None;
            Log("Gyro source: none");
        }

        if (source != Source::None) {

            // Player Space output (GamepadMotionHelpers): x = pitch (positive = tilt up),
            // y = yaw (positive = turn left).
            float x = 0.0f, y = 0.0f;
            GamepadMotion& motion = motionFor(motionKey);
            motion.GetPlayerSpaceGyro(x, y, g_cfg.yawRelax);
            float yaw = -y, pitch = x;  // yaw positive = right
            if (g_cfg.invertX) yaw = -yaw;
            if (g_cfg.invertY) pitch = -pitch;

            // Enable / ratchet button.
            bool down = false;
            for (const ButtonSpec& b : g_cfg.buttons) down = down || ButtonDown(b, gamepad, dsu);
            if (g_cfg.mode == GyroMode::Toggle && down && !buttonWasDown) toggledOn = !toggledOn;
            buttonWasDown = down;
            bool active = true;
            switch (g_cfg.mode) {
            case GyroMode::Always: active = true; break;
            case GyroMode::WhileHeld: active = down; break;
            case GyroMode::OffWhileHeld: active = !down; break;
            case GyroMode::Toggle: active = toggledOn; break;
            }
            if (!g_cfg.enabled) active = false;
            if (g_cfg.aimOnly)
                active = active && ButtonDown(ParseButton("lefttrigger"), gamepad, dsu);

            proc.Process(yaw, pitch, dt, g_cfg);

            if (active && GameHasFocus()) {
                mouse.Send(yaw * dt, pitch * dt, g_cfg);
            } else {
                proc.Reset();
                mouse.Reset();
            }

            reportYaw = yaw;
            reportPitch = pitch;
            if (g_cfg.debug && tick >= nextReport && tick % 10000 < 1000) LogVisibleControllers();
            if (g_cfg.debug && tick >= nextReport) {
                Log("camera yaw=%7.2f pitch=%7.2f deg/s active=%d focus=%d calib-confidence=%.2f",
                    reportYaw, reportPitch, active, GameHasFocus(), motion.GetAutoCalibrationConfidence());
                nextReport = tick + 1000;
            }
        }
        Sleep(1);
    }

    if (gamepad) SDL_CloseGamepad(gamepad);
    if (dsu.sock != INVALID_SOCKET) closesocket(dsu.sock);
    timeEndPeriod(1);
    SDL_Quit();
    return 0;
}

bool InstallCameraHook()
{
    // TODO (option B): locate the camera update function (PINCE watchpoint on the camera yaw
    // float, confirm in Ghidra), build an AOB signature, MH_CreateHook it, and apply the
    // processed gyro there instead of sending mouse input.
    return false;
}

DWORD WINAPI InitThread(LPVOID)
{
    Log("TR2013Gyro loaded (module %p, game base %p)", g_module, GetModuleHandleA(nullptr));
    MH_STATUS mh = MH_Initialize();
    if (mh != MH_OK) Log("MH_Initialize: %s", MH_StatusToString(mh));
    else if (!InstallCameraHook()) Log("Camera hook not available; using mouse output");
    return GyroThread(nullptr);
}

} // namespace

BOOL WINAPI DllMain(HINSTANCE hinst, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH) {
        g_module = hinst;
        DisableThreadLibraryCalls(hinst);

        char path[MAX_PATH];
        GetModuleFileNameA(nullptr, path, MAX_PATH);
        if (char* slash = std::strrchr(path, '\\')) *(slash + 1) = '\0';
        g_dir = path;
        g_log = std::fopen((g_dir + "TR2013Gyro.log").c_str(), "w");

        // Keep DllMain minimal (loader lock): do the real work on our own thread.
        if (HANDLE h = CreateThread(nullptr, 0, InitThread, nullptr, 0, nullptr)) CloseHandle(h);
    } else if (reason == DLL_PROCESS_DETACH) {
        g_running = false;
        if (g_log) std::fclose(g_log);
    }
    return TRUE;
}
