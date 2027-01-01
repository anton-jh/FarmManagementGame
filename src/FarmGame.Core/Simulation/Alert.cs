using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

public enum AlertKind
{
    /// <summary>Something stands in a vehicle's way, for longer than a few minutes or nobody knows how long.</summary>
    Blocked,

    /// <summary>A combine's tank is full and there is no trailer for it, so it has stopped.</summary>
    TankFull,

    /// <summary>A combine has finished its work with grain in its tank, and emptying it isn't its next step.</summary>
    LeftWithGrain,

    /// <summary>A vehicle waits for something that only the player can put right.</summary>
    NeedsPlayer,
}

/// <summary>Something that happened to a vehicle that the player may have to react to.</summary>
/// <param name="Field">Null if it has nothing to do with a field.</param>
/// <param name="GrainGrams">What was in its tank then.</param>
/// <param name="Wait">What it waits for, if it needs the player for that.</param>
public sealed record Alert(long AtMs, AlertKind Kind, VehicleId Vehicle, FieldId? Field, long GrainGrams, Standing? Wait = null);
