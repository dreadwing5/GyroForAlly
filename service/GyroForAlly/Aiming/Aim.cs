using System.Numerics;

namespace GyroForAlly.Aiming;

/// <summary>Turns the motion of the hands into mouse movement, the way the mod does it (GyroForAlly.Tests/Golden/mod.inc).</summary>
sealed class Aim
{
    const byte TriggerPulled = 128;
    const int TriggerJitter = 3;
    const float DampingFades = 0.15f;

    Vector2 smooth;
    Vector2 rest;
    bool isToggledOn = true;
    bool wasHeld;
    int trigger;
    float damping;

    /// <summary>Mouse counts to the right and down.</summary>
    public (int Right, int Down) Take(Motion motion, Pad pad, float seconds, GameSettings settings)
    {
        if (Turn(motion, pad, seconds, settings) is not { } turn)
        {
            rest = default;
            return default;
        }
        rest += new Vector2(turn.X, -turn.Y) * settings.MouseCountsPerDegree;
        var (right, down) = ((int)rest.X, (int)rest.Y);
        rest -= new Vector2(right, down);
        return (right, down);
    }

    /// <summary>Degrees of the camera to the right and up. Null while the gyro is off.</summary>
    public Vector2? Turn(Motion motion, Pad pad, float seconds, GameSettings settings)
    {
        var turning = motion.PlayerSpace(settings.YawRelaxFactor);
        if (settings.InvertX)
            turning.X = -turning.X;
        if (settings.InvertY)
            turning.Y = -turning.Y;
        var camera = Camera(turning, seconds, settings) * (1 - Damping(pad, seconds) * Math.Clamp(settings.TriggerDamping / 100, 0, 1));
        if (!IsOn(pad, settings))
        {
            smooth = default;
            return null;
        }
        return camera * seconds;
    }

    /// <summary>Degrees per second of the camera for those of the hands.</summary>
    internal Vector2 Camera(Vector2 turning, float seconds, GameSettings settings)
    {
        var speed = turning.Length();
        if (speed <= settings.SpeedDeadzone)
            (turning, speed) = (default, 0);
        if (settings.TighteningThreshold > 0 && speed < settings.TighteningThreshold)
        {
            var share = speed / settings.TighteningThreshold;
            turning *= share;
            speed *= share;
        }

        // NOTE: fast movement goes through at once, slow movement is smoothed, and in between it is a bit of both.
        if (settings.SmoothingThreshold > 0 && settings.SmoothingTime > 0)
        {
            var direct = Motion.Share(speed, settings.SmoothingThreshold / 2, settings.SmoothingThreshold);
            smooth += (turning * (1 - direct) - smooth) * (1 - MathF.Exp(-seconds / settings.SmoothingTime));
            turning = turning * direct + smooth;
        }

        var sensitivity = settings.Sensitivity;
        if (settings.AccelSensitivity != sensitivity && settings.AccelHighSpeed > settings.AccelLowSpeed)
            sensitivity += (settings.AccelSensitivity - sensitivity) * Motion.Share(speed, settings.AccelLowSpeed, settings.AccelHighSpeed);
        return new(turning.X * sensitivity, turning.Y * sensitivity * settings.VerticalScale);
    }

    /// <summary>1 while the right trigger moves, then back to 0. A trigger that is held still does not count, so aiming in long bursts keeps its speed.</summary>
    float Damping(Pad pad, float seconds)
    {
        damping = Math.Max(0, damping - seconds / DampingFades);
        if (Math.Abs(pad.RightTrigger - trigger) > TriggerJitter)
            (trigger, damping) = (pad.RightTrigger, 1);
        return damping;
    }

    bool IsOn(Pad pad, GameSettings settings)
    {
        var isHeld = IsHeld(pad, settings.Button);
        if (isHeld && !wasHeld)
            isToggledOn = !isToggledOn;
        wasHeld = isHeld;
        if (IsHeld(pad, settings.PauseButton))
            return false;
        if (settings.AimOnly && !IsHeld(pad, Buttons.LeftTrigger))
            return false;
        return settings.Mode switch
        {
            GyroMode.WhileHeld => isHeld,
            GyroMode.OffWhileHeld => !isHeld,
            GyroMode.Toggle => isToggledOn,
            _ => true,
        };
    }

    /// <summary>For the triggers it counts how far they are pulled, as in the mod.</summary>
    static bool IsHeld(Pad pad, Buttons wanted) =>
        (pad.Buttons & wanted & ~(Buttons.LeftTrigger | Buttons.RightTrigger)) != 0
        || (wanted.HasFlag(Buttons.LeftTrigger) && pad.LeftTrigger > TriggerPulled)
        || (wanted.HasFlag(Buttons.RightTrigger) && pad.RightTrigger > TriggerPulled);
}
