namespace GyroForAlly.Controllers;

/// <summary>A controller with motion sensors that is plugged in or connected.</summary>
abstract class Controller(string device, string name)
{
    Pad pad;

    /// <summary>Its file under /dev.</summary>
    public string Device { get; } = device;
    public string Name { get; } = name;
    public byte[] Id { get; } = Dsu.IdFor(device);

    /// <summary>Set when a button goes down, until the server has looked.</summary>
    public bool WasPressed { get; set; }

    public Pad Pad
    {
        get => pad;
        protected set
        {
            WasPressed |= (value.Buttons & ~pad.Buttons) != 0;
            pad = value;
        }
    }

    public abstract IReadOnlyList<int> Handles { get; }

    /// <summary>Takes in what waits on one of the handles. Throws an <see cref="IOException"/> when the controller is gone.</summary>
    public abstract void Read(int handle, List<Sample> samples);

    public virtual void KeepAwake() { }

    public void Close()
    {
        foreach (var handle in Handles)
            Linux.Close(handle);
    }
}
