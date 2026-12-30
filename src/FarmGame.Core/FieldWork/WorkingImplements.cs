using FarmGame.Core.Collections;
using FarmGame.Core.Ground;

namespace FarmGame.Core.FieldWork;

/// <summary>How a vehicle goes over a field: how far apart its strips are, how fast it works, how slowly it can, and how long a turn takes.</summary>
public readonly record struct PassSettings(double WidthMetres, double SpeedKmPerHour, double MinSpeedKmPerHour, double TurnSeconds);

/// <summary>Something the player probably didn't mean. The vehicle does it all the same.</summary>
public enum WorkWarning
{
    DestroysCrop,
    DestroysSeed,
    ChangesNothing,
}

/// <summary>The implements that work in one pass, from front to back. Each meets the ground as the one before left it.</summary>
public sealed class WorkingImplements
{
    private static readonly int CoverCount = Enum.GetValues<GroundCover>().Length;

    private readonly IReadOnlyList<(ImplementKind Kind, GroundWork Work)> _implements;
    private readonly GroundCover[] _leaves = Enum.GetValues<GroundCover>();
    private readonly bool[] _canMeet = new bool[CoverCount];
    private readonly bool[] _works = new bool[CoverCount];
    private readonly bool[] _destroysCrop = new bool[CoverCount];
    private readonly bool[] _destroysSeed = new bool[CoverCount];
    private readonly bool[] _cutsGrain = new bool[CoverCount];

    /// <param name="implements">Those that don't work the ground, such as a trailer, are left out.</param>
    public WorkingImplements(IReadOnlyList<Implement> implements)
    {
        var working = implements.Where(i => i.Work is not null).ToList();
        Ids = working.Select(i => i.Id).ToValueList();
        _implements = working.Select(i => (i.Kind, i.Work!)).ToList();
        if (_implements.Count == 0) throw new ArgumentException("Nothing can't work.", nameof(implements));
        for (var start = 0; start < CoverCount; start++) Follow(start);

        // As narrow as the narrowest, so that no ground is missed.
        var speed = _implements.Min(i => i.Work.SpeedKmPerHour);
        Settings = new PassSettings(_implements.Min(i => i.Work.WorkingWidthMetres), speed, Math.Min(speed, _implements.Max(i => i.Work.MinSpeedKmPerHour)), _implements.Max(i => i.Work.TurnSeconds));
    }

    /// <summary>From front to back.</summary>
    public ValueList<ImplementId> Ids { get; }

    public PassSettings Settings { get; }

    /// <summary>Whether any of the implements harvests.</summary>
    public bool CutsGrain => Array.IndexOf(_cutsGrain, true) >= 0;

    /// <summary>Whether ground with this cover gives grain. A crop that is destroyed gives none.</summary>
    public bool CutsGrainOf(GroundCover cover) => _cutsGrain[(int)cover];

    /// <summary>What the pass turns ground into, indexed by its cover before.</summary>
    public ReadOnlySpan<GroundCover> Leaves => _leaves;

    /// <summary>Whether all of the ground can be worked or passed over, and at least some of it worked.</summary>
    /// <param name="counts">The number of pixels with each cover.</param>
    public bool CanWork(ReadOnlySpan<int> counts)
    {
        if (!CanMeet(counts)) return false;
        for (var cover = 0; cover < CoverCount; cover++)
            if (counts[cover] > 0 && _works[cover]) return true;
        return false;
    }

    /// <summary>Whether all of the ground can be worked or passed over.</summary>
    public bool CanMeet(ReadOnlySpan<int> counts)
    {
        for (var cover = 0; cover < CoverCount; cover++)
            if (counts[cover] > 0 && !_canMeet[cover]) return false;
        return true;
    }

    /// <summary>The worst that is wrong with working this ground, if anything.</summary>
    public WorkWarning? WarningFor(ReadOnlySpan<int> counts)
    {
        bool destroysCrop = false, destroysSeed = false, changes = false;
        for (var cover = 0; cover < CoverCount; cover++)
        {
            if (counts[cover] == 0) continue;
            destroysCrop |= _destroysCrop[cover];
            destroysSeed |= _destroysSeed[cover];
            changes |= (int)_leaves[cover] != cover;
        }
        return destroysCrop ? WorkWarning.DestroysCrop : destroysSeed ? WorkWarning.DestroysSeed : changes ? null : WorkWarning.ChangesNothing;
    }

    private void Follow(int start)
    {
        var cover = (GroundCover)start;
        foreach (var (kind, work) in _implements)
        {
            if (work.WorksOn.Contains(cover))
            {
                _works[start] = true;
                _destroysCrop[start] |= cover.IsStandingCrop() && kind != ImplementKind.Harvesting;
                _cutsGrain[start] |= cover == GroundCover.RipeCrop && kind == ImplementKind.Harvesting;
                _destroysSeed[start] |= cover == GroundCover.Drilled;
                cover = work.Leaves;
            }
            else if (work.PassesOver?.Contains(cover) != true) return;
        }
        _canMeet[start] = true;
        _leaves[start] = cover;
    }
}
