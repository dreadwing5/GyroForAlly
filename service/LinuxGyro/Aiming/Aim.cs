using System.Numerics;

namespace LinuxGyro.Aiming;

/// <summary>Turns the motion of the hands into mouse movement, the way the mod does it (GyroProcessor and MouseOutput in src/main.cpp).</summary>
sealed class Aim
{
    const byte TriggerPulled = 128;

    Vector2 smooth;
    Vector2 rest;
    bool isToggledOn = true;
    bool wasHeld;

    /// <summary>Mouse counts to the right and down.</summary>
    public (int Right, int Down) Take(Motion motion, Pad pad, float seconds, GameSettings settings)
    {
        var turning = motion.PlayerSpace(settings.YawRelaxFactor);
        if (settings.InvertX)
            turning.X = -turning.X;
        if (settings.InvertY)
            turning.Y = -turning.Y;
        var camera = Camera(turning, seconds, settings);
        if (!IsOn(pad, settings))
        {
            smooth = rest = default;
            return default;
        }

        rest += new Vector2(camera.X, -camera.Y) * seconds * settings.MouseCountsPerDegree;
        var (right, down) = ((int)rest.X, (int)rest.Y);
        rest -= new Vector2(right, down);
        return (right, down);
    }

    /// <summary>Degrees per second of the camera for those of the hands.</summary>
    internal Vector2 Camera(Vector2 turning, float seconds, GameSettings settings)
    {
        var speed = turning.Length();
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

    bool IsOn(Pad pad, GameSettings settings)
    {
        var isHeld = IsHeld(pad, settings.Button);
        if (isHeld && !wasHeld)
            isToggledOn = !isToggledOn;
        wasHeld = isHeld;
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
