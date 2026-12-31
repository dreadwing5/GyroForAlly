namespace GyroForAlly.Tests;

public sealed class CalmHoldTests
{
    static readonly Pad aiming = new(Buttons.LeftTrigger, LeftTrigger: 255);

    readonly CalmHold hold = new();
    ulong now;

    void Hold(Pad pad, double seconds, double speed = 1)
    {
        for (var end = now + seconds * 1e6; now < end; now += 4000)
            hold.Look(pad, new(now, default, new(0, speed, 0)));
    }

    [Fact]
    public void StartsAfterACalmHoldAndEndsWhenLetGo()
    {
        Hold(aiming, 6.9);
        Assert.False(hold.HasStarted);
        Hold(aiming, 0.2);
        Assert.True(hold.HasStarted);
        Hold(aiming, 30, speed: 40); // NOTE: hands may move once it runs
        Assert.False(hold.HasEnded);
        Hold(default, 0.004);
        Assert.True(hold.HasEnded);
    }

    [Theory]
    [InlineData(nameof(Buttons.RightTrigger))]
    [InlineData(nameof(Buttons.Up))]
    [InlineData(nameof(Buttons.South))]
    public void NeverStartsInAFight(string name)
    {
        var other = Enum.Parse<Buttons>(name);
        for (var i = 0; i < 10; i++)
        {
            Hold(aiming, 6);
            Hold(aiming with { Buttons = Buttons.LeftTrigger | other }, 0.1);
            Hold(aiming, 6);
            Hold(aiming, 0.1, speed: 60);
        }
        Assert.False(hold.HasStarted);
    }

    [Fact]
    public void AnotherButtonEndsIt()
    {
        Hold(aiming, 8);
        Hold(aiming with { Buttons = Buttons.LeftTrigger | Buttons.RightTrigger }, 0.004);
        Assert.True(hold.HasEnded);
    }
}
