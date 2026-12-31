using System.Numerics;

namespace GyroForAlly.Aiming;

/// <summary>
/// Knows how one controller is held and turned. After GamepadMotionHelpers by Julian "Jibb" Smart (MIT, third_party/GamepadMotion.hpp).
/// </summary>
sealed class Motion
{
    const float LongestStep = 0.1f;
    const float SteadinessHalfTime = 0.25f;
    const float LeastShaking = 0.01f;
    const float MostShaking = 0.4f;
    const float SpeedAtRest = 1;
    const float SpeedWhenShaken = 0.1f;
    const float ShareOfTurning = 0.1f;
    const float SmallestSpeed = 0.01f;
    const float CloseEnough = 0.05f;
    const float FarOff = 0.25f;

    readonly Stillness stillness = new();
    ulong lastMicroseconds;
    Vector3 turning;
    Vector3 gravity;
    Vector3 smoothAcceleration;
    float shaking;

    public float Confidence => stillness.Confidence;

    /// <summary>Takes in a reading and returns the seconds since the one before, 0 if the reading is of no use.</summary>
    public float Take(in Sample sample)
    {
        var before = lastMicroseconds;
        lastMicroseconds = sample.Microseconds;
        var seconds = before != 0 && sample.Microseconds > before ? (sample.Microseconds - before) * 1e-6f : 0;
        if (seconds is <= 0 or >= LongestStep)
            return 0;
        var (acceleration, raw) = (ToVector(sample.Acceleration), ToVector(sample.Turning));
        if (acceleration == Vector3.Zero && raw == Vector3.Zero)
            return 0;

        stillness.Look(raw, acceleration, seconds);
        turning = raw - stillness.Bias;
        FollowGravity(acceleration, seconds);
        return seconds;
    }

    /// <summary>
    /// Player Space: degrees per second to the right and up, as somebody who holds the controller at any tilt means it.
    /// </summary>
    /// <param name="relax">How much rolling the controller also turns.</param>
    public Vector2 PlayerSpace(float relax)
    {
        var left = -(gravity.Y * turning.Y + gravity.Z * turning.Z);
        var speed = Math.Min(Math.Abs(left) * relax, MathF.Sqrt(turning.Y * turning.Y + turning.Z * turning.Z));
        return new(left < 0 ? speed : -speed, turning.X);
    }

    void FollowGravity(Vector3 acceleration, float seconds)
    {
        var radians = turning.Length() * MathF.PI / 180;
        // NOTE: the world turns the other way than the controller.
        var back = Quaternion.CreateFromAxisAngle(Stillness.Unit(turning), -radians * seconds);
        gravity = Vector3.Transform(gravity, back);
        if (acceleration == Vector3.Zero)
            return;

        smoothAcceleration = Vector3.Transform(smoothAcceleration, back);
        var keep = MathF.Pow(2, -seconds / SteadinessHalfTime);
        shaking = Math.Max(shaking * keep, (acceleration - smoothAcceleration).Length());
        smoothAcceleration = Stillness.Mix(acceleration, smoothAcceleration, keep);

        var measured = Stillness.Unit(acceleration) * -stillness.Gravity;
        var gap = measured - gravity;
        var speed = SpeedAtRest + (SpeedWhenShaken - SpeedAtRest) * Share(shaking, LeastShaking, MostShaking);
        // NOTE: a correction faster than the turning itself would be seen.
        var unseen = Math.Max(radians * ShareOfTurning, SmallestSpeed);
        if (speed > unseen)
            speed = unseen + (speed - unseen) * Share(gap.Length(), CloseEnough, FarOff);
        var step = Stillness.Unit(gap) * speed * seconds;
        gravity = step.LengthSquared() < gap.LengthSquared() ? gravity + step : measured;
    }

    internal static float Share(float value, float from, float to) => Math.Clamp((value - from) / (to - from), 0, 1);

    static Vector3 ToVector(Axes axes) => new((float)axes.X, (float)axes.Y, (float)axes.Z);
}
