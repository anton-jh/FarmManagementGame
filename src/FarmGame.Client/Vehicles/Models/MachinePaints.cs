using FarmGame.Client.Shapes;
using FarmGame.Client.Style;

namespace FarmGame.Client.Vehicles.Models;

/// <summary>What machines are painted with: satin bodies, dull tyres and frames, polished glass.</summary>
internal static class MachinePaints
{
    public static readonly Paint Vehicle = new(Palette.VehicleBody, 0.6f);
    public static readonly Paint Implement = new(Palette.ImplementBody, 0.6f);
    public static readonly Paint Dark = new(Palette.MachineDark, 0.24f);
    public static readonly Paint Frame = new(Palette.MachineFrame, 0.3f);
    public static readonly Paint Steel = new(Palette.MachineSteel, 0.54f);
    public static readonly Paint Glass = new(Palette.MachineGlass, 1);
    public static readonly Paint Rim = new(Palette.WheelRim, 0.48f);
    public static readonly Paint Tyre = new(Palette.Tyre, 0.05f);
    public static readonly Paint TyreTread = new(Palette.TyreTread, 0.1f);
    public static readonly Paint Headlight = new(Palette.Headlight, 0.6f, new Glow(GlowKind.Lamp, Palette.LampLight));
    public static readonly Paint TailLight = new(Palette.TailLight, 0.6f, new Glow(GlowKind.Lamp, Palette.TailLight));
    public static readonly Paint Beacon = new(Palette.Beacon, 0.6f, new Glow(GlowKind.Beacon, Palette.Beacon));
}
