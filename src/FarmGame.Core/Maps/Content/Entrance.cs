using System.Text.Json.Serialization;
using FarmGame.Core.Collections;

namespace FarmGame.Core.Maps.Content;

/// <summary>An explicit way from the road network into a field.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(PointEntrance), "point")]
[JsonDerivedType(typeof(SectionEntrance), "section")]
public abstract record Entrance(EntranceId Id, FieldId Field);

/// <summary>A road node close to the field's edge, where vehicles turn in.</summary>
public sealed record PointEntrance(EntranceId Id, FieldId Field, RoadNodeId Node) : Entrance(Id, Field);

/// <summary>
/// A stretch of road running along the field's edge, close to it, where vehicles can turn in anywhere.
/// The stretch runs along <see cref="Segments"/>, a chain of connected segments, from
/// <see cref="StartMetres"/> to <see cref="EndMetres"/> measured from the chain's start.
/// The chain starts at the first segment's end that isn't shared with the second (for one segment: its From node).
/// </summary>
public sealed record SectionEntrance(EntranceId Id, FieldId Field, ValueList<RoadSegmentId> Segments, double StartMetres, double EndMetres)
    : Entrance(Id, Field);
