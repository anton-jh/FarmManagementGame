using FarmGame.Core.Collections;

namespace FarmGame.Core.Maps.Content;

/// <summary>
/// A field as drawn on the map: one or more parts. Which pixels belong to it is worked out from this
/// (<see cref="Geometry.FieldRasteriser"/>); field-wide figures such as area come from those pixels.
/// </summary>
public sealed record Field(FieldId Id, string Name, ValueList<FieldPart> Parts);

/// <summary>An area of a field: everything inside <see cref="Outer"/> except what is inside any of its <see cref="Islands"/>.</summary>
/// <param name="Outer">A closed ring of at least 3 corners; the last corner joins back to the first.</param>
/// <param name="Islands">Closed rings cut out of the part: ponds, copses, pylons.</param>
public sealed record FieldPart(ValueList<PixelPoint> Outer, ValueList<ValueList<PixelPoint>> Islands);
