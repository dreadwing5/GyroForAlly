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
