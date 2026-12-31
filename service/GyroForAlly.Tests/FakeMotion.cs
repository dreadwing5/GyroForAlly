namespace GyroForAlly;

/// <summary>What the sensors of a controller would say while it is turned.</summary>
sealed class FakeMotion(int rate)
{
    const double Noise = 0.03;

    readonly Random random = new(1); // NOTE: the same noise on every run
    Axes up = new(0, 1, 0);

    /// <summary>
    /// The turn eases in and out and has a little noise: the mod takes a perfectly even turn for a controller at rest.
    /// </summary>
    public IEnumerable<(Axes Acceleration, Axes Turning)> Turn(double right, double up, TimeSpan time)
    {
        var count = (int)Math.Round(time.TotalSeconds * rate);
        for (var i = 0; i < count; i++)
        {
            var share = (1 - Math.Cos(2 * Math.PI * (i + 0.5) / count)) / time.TotalSeconds;
            var (x, y) = (up * share, -right * share); // NOTE: y turns to the left
            Tilt(double.DegreesToRadians(x) / rate, double.DegreesToRadians(y) / rate);
            yield return (this.up, new(x + Gaussian(), y + Gaussian(), Gaussian()));
        }
    }

    void Tilt(double x, double y)
    {
        var (right, top, near) = (up.X - y * up.Z, up.Y + x * up.Z, up.Z + y * up.X - x * up.Y);
        var length = Math.Sqrt(right * right + top * top + near * near);
        up = new(right / length, top / length, near / length);
    }

    double Gaussian() => Noise * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
}
