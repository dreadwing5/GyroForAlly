using System.Buffers.Binary;
using GyroForAlly.Controllers;

namespace GyroForAlly.Tests;

/// <summary>On the Ally as a DualSense a trigger says only how far it is pulled.</summary>
public sealed class TriggerTests
{
    [Theory]
    [InlineData(2, true)]
    [InlineData(5, false)]
    public void APulledTriggerIsAHeldButton(ushort axis, bool isLeft)
    {
        var button = isLeft ? Buttons.LeftTrigger : Buttons.RightTrigger;
        var pad = KeyEvents.Apply(new(Buttons.South), Event(InputEvent.Axis, axis, 200), hasTriggerAxes: true);
        Assert.Equal(Buttons.South | button, pad.Buttons);
        Assert.Equal(200, pad.LeftTrigger + pad.RightTrigger);

        pad = KeyEvents.Apply(pad, Event(InputEvent.Axis, axis, 10), hasTriggerAxes: true);
        Assert.Equal(Buttons.South, pad.Buttons);
    }

    [Fact]
    public void TheButtonOfARealDualSenseDoesNotGetInTheWay()
    {
        var pad = KeyEvents.Apply(default, Event(InputEvent.Axis, 2, 255), hasTriggerAxes: true);
        Assert.Equal(pad, KeyEvents.Apply(pad, Event(InputEvent.Key, 0x138, 0), hasTriggerAxes: true));
    }

    [Fact]
    public void OtherControllersUseTheseAxesForSomethingElse() => Assert.Equal(default, KeyEvents.Apply(default, Event(InputEvent.Axis, 2, 255)));

    static byte[] Event(ushort kind, ushort code, int value)
    {
        var data = new byte[InputEvent.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(16), kind);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(18), code);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(20), value);
        return data;
    }
}
