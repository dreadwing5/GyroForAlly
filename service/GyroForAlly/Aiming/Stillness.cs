using System.Numerics;

namespace GyroForAlly.Aiming;

/// <summary>
/// Finds out what the sensors say while the controller lies still, so that this can be taken off. After GamepadMotionHelpers by Julian "Jibb" Smart
/// (MIT, third_party/GamepadMotion.hpp), in the way that the first version used it: stillness together with sensor fusion.
/// </summary>
sealed class Stillness
{
    const int FewestSamples = 10;
    const float TimeToCollect = 0.5f;
    const float TimeToCorrect = 2;
    const float LargestError = 2;
    const float LimitClimbRate = 0.2f;
    const float ErrorClimbRate = 0.1f;
    const float ErrorDrop = 0.1f;
    const float EaseInTime = 3;
    const float HalfTime = 0.1f;
    const float StrongAxis = 0.7f;

    readonly Window window = new();
    Vector3 turningLimit = new(1);
    Vector3 accelerationLimit = new(0.25f);
    float allowedError = 1;
    float timeSteady;

    /// <summary>What the gyro says at rest, in degrees per second.</summary>
    public Vector3 Bias { get; private set; }

    /// <summary>How long the measured gravity is, in g.</summary>
    public float Gravity { get; private set; } = 1;

    /// <summary>0 before the first rest, 1 when the bias is well known.</summary>
    public float Confidence { get; private set; }

    public void Look(Vector3 turning, Vector3 acceleration, float seconds)
    {
        window.Add(turning, acceleration, seconds);
        if (Confidence < 1)
        {
            turningLimit += new Vector3(LimitClimbRate * seconds);
            accelerationLimit += new Vector3(LimitClimbRate * seconds);
        }
        if (window.Count < FewestSamples || window.Seconds < TimeToCollect)
        {
            AllowMore(seconds);
            return;
        }

        turningLimit = Vector3.Min(turningLimit, window.TurningRange);
        accelerationLimit = Vector3.Min(accelerationLimit, window.AccelerationRange);
        var isSteady = IsWithin(window.TurningRange, turningLimit * allowedError) && IsWithin(window.AccelerationRange, accelerationLimit * allowedError);
        if (isSteady && window.Seconds >= TimeToCorrect)
        {
            Correct(acceleration, seconds);
            return;
        }
        if (!isSteady && timeSteady > 0)
        {
            allowedError = Math.Max(1, allowedError - ErrorDrop);
            timeSteady = 0;
            window.Clear();
            return;
        }
        AllowMore(seconds);
        if (!isSteady)
            window.Clear();
    }

    void AllowMore(float seconds) => allowedError = Math.Min(allowedError + ErrorClimbRate * seconds, LargestError);

    void Correct(Vector3 acceleration, float seconds)
    {
        timeSteady = Math.Min(timeSteady + seconds, EaseInTime);
        var halfTime = HalfTime * Confidence;
        var keep = halfTime <= 0 ? 0 : MathF.Pow(2, -timeSteady / EaseInTime * seconds / halfTime);
        Confidence = Math.Min(Confidence + seconds, 1);

        // NOTE: a very slow, even turn looks like rest to the gyro. Gravity shows it, except around the axis that gravity runs along.
        var normal = Unit(acceleration);
        var rest = window.Turning;
        var restWithoutTurn = rest - TurnBetween(Unit(window.FirstAcceleration), normal, window.Seconds);
        Bias = Mix(
            new(Pick(normal.X, rest.X, restWithoutTurn.X), Pick(normal.Y, rest.Y, restWithoutTurn.Y), Pick(normal.Z, rest.Z, restWithoutTurn.Z)),
            Bias,
            keep
        );
        Gravity = window.Acceleration.Length();
    }

    static float Pick(float normal, float rest, float restWithoutTurn) => MathF.Abs(normal) <= StrongAxis ? restWithoutTurn : rest;

    /// <summary>Degrees per second that turned gravity from one direction to the other.</summary>
    static Vector3 TurnBetween(Vector3 before, Vector3 after, float seconds)
    {
        var axis = Vector3.Cross(after, before);
        var length = axis.Length();
        if (length <= 0)
            return axis;
        var degrees = MathF.Acos(Math.Clamp(Vector3.Dot(after, before), -1, 1)) * 180 / MathF.PI;
        return axis * (degrees / seconds / length);
    }

    static bool IsWithin(Vector3 range, Vector3 limit) => range.X <= limit.X && range.Y <= limit.Y && range.Z <= limit.Z;

    internal static Vector3 Mix(Vector3 value, Vector3 old, float keep) => value + (old - value) * keep;

    internal static Vector3 Unit(Vector3 value) => value.Length() is > 0 and var length ? value * (1 / length) : value;

    /// <summary>The readings since the controller last moved.</summary>
    sealed class Window
    {
        Vector3 leastTurning;
        Vector3 mostTurning;
        Vector3 leastAcceleration;
        Vector3 mostAcceleration;

        public int Count { get; private set; }
        public float Seconds { get; private set; }
        public Vector3 Turning { get; private set; }
        public Vector3 Acceleration { get; private set; }
        public Vector3 FirstAcceleration { get; private set; }
        public Vector3 TurningRange => mostTurning - leastTurning;
        public Vector3 AccelerationRange => mostAcceleration - leastAcceleration;

        public void Add(Vector3 turning, Vector3 acceleration, float seconds)
        {
            Seconds += seconds;
            if (Count++ == 0)
            {
                Turning = leastTurning = mostTurning = turning;
                Acceleration = FirstAcceleration = leastAcceleration = mostAcceleration = acceleration;
                return;
            }
            leastTurning = Vector3.Min(leastTurning, turning);
            mostTurning = Vector3.Max(mostTurning, turning);
            leastAcceleration = Vector3.Min(leastAcceleration, acceleration);
            mostAcceleration = Vector3.Max(mostAcceleration, acceleration);
            Turning += (turning - Turning) * (1f / Count);
            Acceleration += (acceleration - Acceleration) * (1f / Count);
        }

        public void Clear() => (Count, Seconds) = (0, 0);
    }
}
