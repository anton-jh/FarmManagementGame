using FarmGame.Core.Collections;
using FarmGame.Core.Ground;

namespace FarmGame.Core.FieldWork;

/// <summary>All there is to know about the unclaimed ground of a job.</summary>
/// <param name="NewFrom">Where the ground that was never claimed starts.</param>
/// <param name="GivenBack">In order across the field, then along it.</param>
internal sealed record StripLedgerState(long NewFrom, ValueList<StripArea> GivenBack);

/// <summary>
/// The ground of a job that no vehicle has claimed (07, Claiming ground). It is handed out strip by strip across the
/// field: first what vehicles gave back, then new ground. Ground is always in one place: here, or with one vehicle.
/// </summary>
internal sealed class StripLedger
{
    /// <summary>The limit that lets a vehicle claim any ground.</summary>
    public const long Everywhere = long.MaxValue;

    private readonly FieldLines _lines;

    /// <summary>In order across the field, then along it. They never overlap each other or the new ground.</summary>
    private readonly List<StripArea> _givenBack = [];

    /// <summary>Where the ground that was never claimed starts.</summary>
    private long _newFrom;

    public StripLedger(FieldLines lines)
    {
        _lines = lines;
        _newFrom = lines.Whole.AcrossFrom;
        PixelCount = lines.Cells.Length;
    }

    public StripLedger(StripLedger other)
    {
        (_lines, _newFrom, PixelCount) = (other._lines, other._newFrom, other.PixelCount);
        _givenBack.AddRange(other._givenBack);
    }

    /// <exception cref="InvalidDataException">The state isn't possible on this field.</exception>
    public StripLedger(FieldLines lines, StripLedgerState state)
    {
        var whole = lines.Whole;
        (_lines, _newFrom) = (lines, state.NewFrom);
        if (_newFrom < whole.AcrossFrom || _newFrom > whole.AcrossTo) throw new InvalidDataException("A job's new ground isn't on its field.");
        foreach (var area in state.GivenBack)
        {
            if (area.AcrossFrom < whole.AcrossFrom || area.AcrossFrom >= area.AcrossTo || area.AcrossTo > _newFrom || area.AlongFrom < whole.AlongFrom || area.AlongFrom >= area.AlongTo || area.AlongTo > whole.AlongTo)
                throw new InvalidDataException("Ground given back to a job isn't on its field.");
            if (_givenBack.Count > 0 && (_givenBack[^1].AcrossFrom, _givenBack[^1].AlongFrom).CompareTo((area.AcrossFrom, area.AlongFrom)) >= 0)
                throw new InvalidDataException("Ground given back to a job isn't in order.");
            _givenBack.Add(area);
            PixelCount += PixelsIn(area);
        }
        PixelCount += lines.Between(_newFrom, whole.AcrossTo).Length;
    }

    public StripLedgerState ToState() => new(_newFrom, [.. _givenBack]);

    /// <summary>How many pixels there are to claim.</summary>
    public int PixelCount { get; private set; }

    /// <summary>How far across the first ground to claim starts, or <see cref="Everywhere"/> if there is none.</summary>
    public long FirstAcross => _givenBack.Count > 0 ? _givenBack[0].AcrossFrom : _newFrom < _lines.Whole.AcrossTo ? _newFrom : Everywhere;

    private StripArea New => _lines.Whole with { AcrossFrom = _newFrom };

    /// <summary>How far across the field reaches.</summary>
    public long AcrossTo => _lines.Whole.AcrossTo;

    /// <summary>Whether a point is on ground that is still to claim.</summary>
    public bool Has(double along, double across)
    {
        if (IsIn(New)) return true;
        foreach (var area in _givenBack)
            if (IsIn(area)) return true;
        return false;

        bool IsIn(StripArea area) => across >= area.AcrossFrom && across < area.AcrossTo && along >= area.AlongFrom && along < area.AlongTo;
    }

    /// <summary>How far across the strip reaches that a vehicle would get now, or null if nothing is left.</summary>
    public long? ReachOfNext(double widthMetres) => Next(widthMetres)?.AcrossTo;

    /// <summary>Leaves out the strip a vehicle would get now, to see what comes after it. Only for a copy, as its pixels still count.</summary>
    public void Skip(double widthMetres)
    {
        if (Next(widthMetres) is { } area) Take(area);
    }

    /// <summary>Hands out the next strip, as wide as the vehicle works or as wide as what is there. Null if nothing is left, or if it isn't ready.</summary>
    /// <param name="readyTo">How far across the ground may be claimed.</param>
    public Strip? Claim(PassSettings settings, VehiclePose from, long readyTo = Everywhere)
    {
        while (Next(settings.WidthMetres) is { } area && area.AcrossTo <= readyTo)
        {
            Take(area);
            // An area can lie between all pixel centres; there is nothing to work there.
            if (Strip.Over(area, _lines, settings, from) is not { } strip) continue;
            PixelCount -= strip.PixelCount;
            return strip;
        }
        return null;
    }

    /// <summary>Takes back what is left of a strip after some of its pieces were finished.</summary>
    public void GiveBack(Strip strip, int piecesDone)
    {
        var pixels = strip.Cells(piecesDone, strip.PieceCount).Length;
        if (pixels == 0) return;
        PixelCount += pixels;
        var area = strip.LeftAfter(piecesDone);
        // Nothing done on the last strip handed out: it is new ground again, for a vehicle of any width.
        if (area == New with { AcrossFrom = area.AcrossFrom, AcrossTo = _newFrom })
        {
            _newFrom = area.AcrossFrom;
            return;
        }
        var place = _givenBack.FindIndex(a => (a.AcrossFrom, a.AlongFrom).CompareTo((area.AcrossFrom, area.AlongFrom)) > 0);
        _givenBack.Insert(place < 0 ? _givenBack.Count : place, area);
    }

    /// <summary>Counts how many of the pixels to claim have each cover, indexed by cover.</summary>
    /// <param name="readyTo">Ground further across isn't counted.</param>
    public void CountCovers(GroundLayer ground, Span<int> counts, long readyTo)
    {
        counts.Clear();
        if (_newFrom < readyTo)
            foreach (var cell in _lines.Between(_newFrom, Math.Min(_lines.Whole.AcrossTo, readyTo))) counts[(int)ground.Cells[cell]]++;
        foreach (var area in _givenBack)
        {
            if (area.AcrossFrom >= readyTo) break;
            foreach (var cell in _lines.Between(area.AcrossFrom, Math.Min(area.AcrossTo, readyTo)))
                if (IsAlong(area, cell)) counts[(int)ground.Cells[cell]]++;
        }
    }

    public IEnumerable<long> StateToHash()
    {
        yield return _newFrom;
        foreach (var area in _givenBack)
        {
            yield return area.AcrossFrom;
            yield return area.AcrossTo;
            yield return area.AlongFrom;
            yield return area.AlongTo;
        }
    }

    /// <summary>The area a vehicle would get now, or null if nothing is left. There may be no pixel in it.</summary>
    private StripArea? Next(double widthMetres)
    {
        if (FirstAcross == Everywhere) return null;
        // Rounded down, so that the implement covers all of it.
        var width = Math.Max(1, (long)(widthMetres * _lines.UnitsPerMetre));
        var first = _givenBack.Count > 0 ? _givenBack[0] : New;
        return first with { AcrossTo = Math.Min(first.AcrossTo, first.AcrossFrom + width) };
    }

    /// <summary>Takes out the area <see cref="Next"/> gave.</summary>
    private void Take(StripArea area)
    {
        if (_givenBack.Count == 0)
        {
            _newFrom = area.AcrossTo;
            return;
        }
        var rest = _givenBack[0] with { AcrossFrom = area.AcrossTo };
        if (HasPixels(rest)) _givenBack[0] = rest;
        else _givenBack.RemoveAt(0);
    }

    private int PixelsIn(StripArea area)
    {
        var count = 0;
        foreach (var cell in _lines.Between(area.AcrossFrom, area.AcrossTo))
            if (IsAlong(area, cell)) count++;
        return count;
    }

    private bool HasPixels(StripArea area)
    {
        foreach (var cell in _lines.Between(area.AcrossFrom, area.AcrossTo))
            if (IsAlong(area, cell)) return true;
        return false;
    }

    private bool IsAlong(StripArea area, int cell) => _lines.Along(cell) is var along && along >= area.AlongFrom && along < area.AlongTo;
}
