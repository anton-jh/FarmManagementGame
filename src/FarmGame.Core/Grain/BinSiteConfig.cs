namespace FarmGame.Core.Grain;

/// <summary>How vehicles take turns at the farmyard's bin site (07, Unloading in turn).</summary>
/// <param name="VehiclesAtOnce">How many can unload at the same time.</param>
/// <param name="MetresPerVehicle">How much road each takes up in the line, with its implements and a gap.</param>
public sealed record BinSiteConfig(int VehiclesAtOnce, double MetresPerVehicle);
