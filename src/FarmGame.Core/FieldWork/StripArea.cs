namespace FarmGame.Core.FieldWork;

/// <summary>A rectangle in the direction a field is worked in, in the units of <see cref="FieldLines"/>. The ends aren't part of it.</summary>
public readonly record struct StripArea(long AcrossFrom, long AcrossTo, long AlongFrom, long AlongTo);
