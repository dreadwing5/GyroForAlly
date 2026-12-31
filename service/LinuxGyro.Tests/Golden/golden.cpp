// Writes down what the mod's own maths makes of motion, for AimTests.cs. make.sh cuts GyroProcessor and MouseOutput out of src/main.cpp.
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstring>
#include <random>
#include "GamepadMotion.hpp"

using LONG = int32_t;
struct Mouse { LONG dx, dy; unsigned dwFlags; };
struct INPUT { int type; Mouse mi; };
constexpr int INPUT_MOUSE = 0;
constexpr unsigned MOUSEEVENTF_MOVE = 1;
LONG movedX, movedY;
void SendInput(int, INPUT* in, size_t) { movedX += in->mi.dx; movedY += in->mi.dy; }

struct Settings {
    float sensitivity, verticalScale, yawRelax, accelSensitivity, accelLowSpeed, accelHighSpeed;
    float tighteningThreshold, smoothingThreshold, smoothingTime, mouseCountsPerDegree;
};
#include "cut.inc"

const Settings plain{4.8f, 0.8f, 1.41f, 4.8f, 0, 75, 3, 6, 0.125f, 10};
const Settings accelerated{2, 0.8f, 1.41f, 5, 5, 60, 3, 6, 0.125f, 19.3f};

#pragma pack(push, 1)
struct Entry {
    uint64_t microseconds;
    float accel[3], gyro[3];               // in
    float yaw, pitch;                      // Player Space
    float camera[2][2];                    // plain, accelerated
    LONG moved[2][2];                      // mouse so far
    float confidence;
};
#pragma pack(pop)

struct Chain {
    GamepadMotion motion;
    GyroProcessor proc[2];
    MouseOutput mouse[2];
    LONG moved[2][2]{};
    uint64_t last = 0;

    Chain() { motion.SetCalibrationMode(GamepadMotionHelpers::Stillness | GamepadMotionHelpers::SensorFusion); }

    void Take(Entry& e)
    {
        float dt = last && e.microseconds > last ? float(e.microseconds - last) * 1e-6f : 0.0f;
        last = e.microseconds;
        // The one difference that is meant: at a reading of zeros the mod goes on turning, the service does not.
        bool dead = !e.gyro[0] && !e.gyro[1] && !e.gyro[2] && !e.accel[0] && !e.accel[1] && !e.accel[2];
        if (dt > 0.0f && dt < 0.1f && !dead) {
            motion.ProcessMotion(e.gyro[0], e.gyro[1], e.gyro[2], e.accel[0], e.accel[1], e.accel[2], dt);
            const Settings* all[] = {&plain, &accelerated};
            for (int i = 0; i < 2; i++) {
                float x = 0, y = 0;
                motion.GetPlayerSpaceGyro(x, y, all[i]->yawRelax);
                float yaw = -y, pitch = x;
                e.yaw = yaw;
                e.pitch = pitch;
                proc[i].Process(yaw, pitch, dt, *all[i]);
                e.camera[i][0] = yaw;
                e.camera[i][1] = pitch;
                movedX = movedY = 0;
                mouse[i].Send(yaw * dt, pitch * dt, *all[i]);
                moved[i][0] += movedX;
                moved[i][1] += movedY;
            }
        }
        std::memcpy(e.moved, moved, sizeof(moved));
        e.confidence = motion.GetAutoCalibrationConfidence();
    }
};

// 40 s: rest, slow and fast turns at three tilts, shaking, rest again. The sensors have noise and a bias.
void MadeUp(FILE* out)
{
    std::mt19937 random(7);
    auto noise = [&](float size) { return size * (float(random() % 20001) / 10000.0f - 1.0f); };
    Chain chain;
    uint64_t now = 5'000'000;
    GamepadMotionHelpers::Quat pose = GamepadMotionHelpers::AngleAxis(0.6f, 1, 0, 0);
    for (int i = 0; i < 4000; i++) {
        float t = i * 0.01f, turn[3] = {}, shake = 0;
        int part = int(t / 4);
        if (part == 2) turn[1] = 1.5f * std::sin(t * 2);
        if (part == 3) { turn[0] = 25 * std::sin(t * 3); turn[1] = 60 * std::sin(t * 2); }
        if (part == 4) { turn[0] = 220 * std::sin(t * 9); turn[2] = 150 * std::cos(t * 7); }
        if (part == 5) turn[0] = 20;
        if (part == 6) { turn[1] = -30; turn[2] = 40; shake = 0.6f; }
        if (part == 7) { turn[0] = 4 * std::sin(t); turn[1] = 5 * std::cos(t); }
        float dt = (i % 50 == 0 ? 0.013f : i % 7 == 0 ? 0.004f : 0.0101f);
        if (i == 1700) dt = 0.3f;  // the connection was gone for a moment
        now += uint64_t(dt * 1e6f);
        GamepadMotionHelpers::Vec w(turn[0], turn[1], turn[2]);
        pose = pose * GamepadMotionHelpers::AngleAxis(w.Length() * float(M_PI) / 180 * dt, w.x, w.y, w.z);
        GamepadMotionHelpers::Vec up = GamepadMotionHelpers::Vec(0, 1, 0) * pose.Inverse();
        Entry e{};
        e.microseconds = now;
        const float bias[3] = {0.4f, -0.7f, 0.25f}, dir[3] = {up.x, up.y, up.z};
        for (int k = 0; k < 3; k++) {
            e.gyro[k] = turn[k] + bias[k] + noise(0.05f);
            e.accel[k] = dir[k] * 1.01f + noise(0.004f) + noise(shake);
        }
        if (i == 900) std::memset(e.gyro, 0, sizeof(e.gyro)), std::memset(e.accel, 0, sizeof(e.accel));
        chain.Take(e);
        std::fwrite(&e, sizeof(e), 1, out);
    }
}

// What "linux-gyro record" wrote, as the Ally's reports.
void Recorded(FILE* in, FILE* out)
{
    Chain chain;
    uint8_t d[72];
    while (std::fread(d, sizeof(d), 1, in) == 1) {
        const uint8_t* r = d + 8;
        if (r[0] != 1 || r[2] != 9) continue;
        auto s = [&](int at) { int16_t v; std::memcpy(&v, r + at, 2); return double(v); };
        Entry e{};
        std::memcpy(&e.microseconds, d, 8);
        const double g = 1 / 9.80665, w = 2000.0 / 32768;
        const double accel[3] = {s(24) * g, s(28) * g, -s(26) * g}, gyro[3] = {s(30) * w, s(34) * w, -s(32) * w};
        for (int k = 0; k < 3; k++) { e.accel[k] = float(accel[k]); e.gyro[k] = float(gyro[k]); }
        chain.Take(e);
        std::fwrite(&e, sizeof(e), 1, out);
    }
}

int main(int count, char** words)
{
    FILE* out = std::fopen(words[1], "wb");
    if (count == 2) MadeUp(out);
    else Recorded(std::fopen(words[2], "rb"), out);
    std::fclose(out);
}
