using System.Text.Json.Serialization;
using FarmGame.Core.Collections;
using FarmGame.Core.Grain;
using FarmGame.Core.Ground;
using FarmGame.Core.Serialization;

namespace FarmGame.Core.FieldWork;

/// <summary>What an implement is for, broadly (07, Implements).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ImplementKind>))]
public enum ImplementKind
{
    [JsonStringEnumMemberName("tillage")] Tillage,
    [JsonStringEnumMemberName("seeding")] Seeding,
    [JsonStringEnumMemberName("harvesting")] Harvesting,
    [JsonStringEnumMemberName("trailer")] Trailer,
}

/// <summary>What an implement looks like. It has no effect on what it does.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ImplementShape>))]
public enum ImplementShape
{
    [JsonStringEnumMemberName("cultivator")] Cultivator,
    [JsonStringEnumMemberName("frontCultivator")] FrontCultivator,
    [JsonStringEnumMemberName("powerHarrow")] PowerHarrow,
    [JsonStringEnumMemberName("seedDrill")] SeedDrill,
    [JsonStringEnumMemberName("header")] Header,
    [JsonStringEnumMemberName("trailer")] Trailer,
}

/// <summary>A kind of coupling that holds one implement.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<MountPoint>))]
public enum MountPoint
{
    [JsonStringEnumMemberName("header")] Header,
    [JsonStringEnumMemberName("frontThreePoint")] FrontThreePoint,
    [JsonStringEnumMemberName("rearThreePoint")] RearThreePoint,
    [JsonStringEnumMemberName("hitch")] Hitch,
}

[JsonConverter(typeof(ImplementTypeIdJsonConverter))]
public readonly record struct ImplementTypeId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>What an implement does to the ground.</summary>
/// <param name="SpeedKmPerHour">How fast it works, unless it has to go slower for ground that isn't finished yet.</param>
/// <param name="WorksOn">The ground it can work, which it turns into <paramref name="Leaves"/>.</param>
/// <param name="PassesOver">Ground it has no use for but can be driven over while it works.</param>
public sealed record GroundWork(
    double WorkingWidthMetres, double SpeedKmPerHour, double MinSpeedKmPerHour, double TurnSeconds, ValueList<GroundCover> WorksOn, GroundCover Leaves, ValueList<GroundCover>? PassesOver = null);

/// <summary>A kind of implement the farm can have any number of.</summary>
/// <param name="Fits">The mounting points it can be attached to.</param>
/// <param name="ChangeSeconds">How long attaching or detaching it takes.</param>
/// <param name="Work">Null for a trailer, which never works.</param>
/// <param name="Tank">What a trailer holds. Null for anything else.</param>
/// <param name="Offers">Mounting points it has itself, for an implement right behind it.</param>
public sealed record ImplementType(
    ImplementTypeId Id, string Name, ImplementKind Kind, ImplementShape Shape, ValueList<MountPoint> Fits, double ChangeSeconds, GroundWork? Work = null, TankConfig? Tank = null, ValueList<MountPoint>? Offers = null)
{
    /// <param name="number">Counted from 1 among the implements of this type.</param>
    public Implement Create(int number) => new(new ImplementId($"{Id}-{number}"), $"{Name} {number}", this);
}

internal sealed class ImplementTypeIdJsonConverter() : WordJsonConverter<ImplementTypeId>("an implement type", word => new ImplementTypeId(word), id => id.Value);
