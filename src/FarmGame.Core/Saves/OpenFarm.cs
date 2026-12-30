using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Core.Saves;

/// <summary>A farm being played, with the map it is on.</summary>
public sealed record OpenFarm(CheckedMap Map, HeightField Heights, FarmSimulation Simulation)
{
    /// <summary>The farm as it is now, to be saved while the game goes on.</summary>
    public CapturedFarm Capture() => new(Map.Header, Heights, Simulation.DateAt(Simulation.NowMs), Simulation.Capture());
}

/// <summary>What a save holds. Nothing changes it.</summary>
public sealed record CapturedFarm(MapHeader Map, HeightField Heights, DateTime FarmDate, FarmSnapshot Snapshot);
