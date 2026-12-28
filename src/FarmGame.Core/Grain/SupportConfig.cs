namespace FarmGame.Core.Grain;

/// <summary>How combines and trailers meet on a field (07, Emptying combines and Support jobs).</summary>
/// <param name="BesideMetres">How far apart they stand side by side, from middle to middle.</param>
/// <param name="BehindMetres">How far behind a combine a trailer stands if there is no finished ground beside it.</param>
/// <param name="GapPasses">How many of the combines' passes the job behind a supported harvest stays back, so that trailers can wait on ground it hasn't worked.</param>
/// <param name="FullShare">How much of its capacity a trailer has to hold to count as full.</param>
public sealed record SupportConfig(double BesideMetres, double BehindMetres, int GapPasses, double FullShare);
