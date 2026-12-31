using FarmGame.Client.Style;
using Godot;

namespace FarmGame.Client.Scenery;

/// <summary>The lamps on the walls of barns, which light the ground in front of them at night.</summary>
public sealed partial class YardLamps : Node3D
{
    private const float Energy = 3;

    private readonly List<OmniLight3D> _lamps = [];

    public void Add(Vector3 position)
    {
        var lamp = new OmniLight3D { Position = position, OmniRange = 20, LightColor = Palette.LampLight, LightSpecular = 0 };
        _lamps.Add(lamp);
        AddChild(lamp);
    }

    /// <param name="lampLight">How strongly lamps show at this time of day.</param>
    public void Show(float lampLight)
    {
        Visible = lampLight > 0;
        foreach (var lamp in _lamps) lamp.LightEnergy = Energy * lampLight;
    }
}
