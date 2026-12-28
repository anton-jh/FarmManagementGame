using FarmGame.Core.Ground;

namespace FarmGame.Core.FieldWork;

/// <summary>
/// The ground of a job that no vehicle has claimed (07, Claiming ground). It is handed out strip by strip across the
/// field: first what vehicles gave back, then new ground. Ground is always in one place: here, or with one vehicle.
/// </summary>
internal sealed class StripLedger
{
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

    /// <summary>How many pixels there are to claim.</summary>
    public int PixelCount { get; private set; }

    private StripArea New => _lines.Whole with { AcrossFrom = _newFrom };

    /// <summary>Hands out the next strip, as wide as the vehicle works or as wide as what is there. Null if nothing is left.</summary>
    public Strip? Claim(PassSettings settings, VehiclePose from)
    {
        // Rounded down, so that the implement covers all of it.
        var width = Math.Max(1, (long)(settings.WidthMetres * _lines.UnitsPerMetre));
        while (PixelCount > 0)
        {
            StripArea area;
            if (_givenBack.Count > 0)
            {
                area = _givenBack[0];
                if (area.AcrossTo - area.AcrossFrom <= width) _givenBack.RemoveAt(0);
                else
                {
                    _givenBack[0] = area with { AcrossFrom = area.AcrossFrom + width };
                    area = area with { AcrossTo = area.AcrossFrom + width };
                }
            }
            else
            {
                area = New with { AcrossTo = Math.Min(_lines.Whole.AcrossTo, _newFrom + width) };
                _newFrom = area.AcrossTo;
            }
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
    public void CountCovers(GroundLayer ground, Span<int> counts)
    {
        counts.Clear();
        foreach (var cell in _lines.Between(_newFrom, _lines.Whole.AcrossTo)) counts[(int)ground.Cells[cell]]++;
        foreach (var area in _givenBack)
        foreach (var cell in _lines.Between(area.AcrossFrom, area.AcrossTo))
            if (_lines.Along(cell) is var along && along >= area.AlongFrom && along < area.AlongTo) counts[(int)ground.Cells[cell]]++;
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
}
