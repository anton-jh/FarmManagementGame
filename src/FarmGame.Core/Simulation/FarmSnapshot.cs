using FarmGame.Core.Collections;
using FarmGame.Core.Ground;

namespace FarmGame.Core.Simulation;

/// <summary>All there is to know about a farm at one time, apart from its map, the game's rules and the ground.</summary>
/// <param name="Fields">In the map file's order.</param>
/// <param name="Implements">In the order they came to the farm.</param>
/// <param name="Vehicles">In the order they came to the farm.</param>
internal sealed record FarmState(
    long NowMs, int StepsAdded, int JobsAdded, BinSiteState BinSite, ValueList<FarmFieldState> Fields, ValueList<FarmImplementState> Implements, ValueList<VehicleState> Vehicles);

/// <summary>
/// A farm at one time. The only list of what makes up its state: copies and saved games are both made from it. The
/// simulation goes on without changing it.
/// </summary>
public sealed class FarmSnapshot
{
    internal FarmSnapshot(GroundLayer ground, FarmState state) => (Ground, State) = (ground, state);

    /// <summary>A farm started from the snapshot takes this over.</summary>
    internal GroundLayer Ground { get; }

    internal FarmState State { get; }
}
