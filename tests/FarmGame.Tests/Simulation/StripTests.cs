using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Simulation;

public sealed class StripTests
{
    private const int MapWidth = 200;

    private static readonly PassSettings Six = new(6, 10, 5, 18);
    private static readonly VehiclePose Corner = new(0, 0, 1, 0, false);

    public static TheoryData<string> Shapes => ["rectangle", "slanted", "with island", "one pixel"];

    private static Field Shape(string name) => name switch
    {
        "rectangle" => Field(1, name, Rect(20, 30, 150, 90)),
        "slanted" => Field(1, name, Ring((20, 60), (140, 10), (180, 90), (60, 150))),
        "with island" => Field(1, name, Part(Rect(20, 20, 160, 140), Rect(60, 50, 100, 90))),
        "one pixel" => Field(1, name, Rect(7, 9, 8, 10)),
        _ => throw new ArgumentException(name),
    };

    private static PixelSpans Pixels(string shape) => FieldRasteriser.Rasterise(Shape(shape), MapWidth, MapWidth);

    private static FieldLines Lines(string shape, double metresPerPixel = 1) => new(Pixels(shape), WorkDirection.For(Shape(shape)), metresPerPixel, MapWidth);

    /// <summary>All strips a single vehicle works, one after the other.</summary>
    private static List<Strip> Strips(FieldLines lines, PassSettings settings)
    {
        var ledger = new StripLedger(lines);
        var strips = new List<Strip>();
        while (ledger.Claim(settings, strips.Count == 0 ? Corner : strips[^1].End) is { } strip) strips.Add(strip);
        Assert.Equal(0, ledger.PixelCount);
        return strips;
    }

    private static int[] AllCells(Strip strip) => strip.Cells(0, strip.PieceCount).ToArray();

    [Theory]
    [MemberData(nameof(Shapes))]
    public void The_strips_cover_every_pixel_of_the_field_exactly_once(string shape)
    {
        var expected = new List<int>();
        var pixels = Pixels(shape);
        for (var y = 0; y < MapWidth; y++)
        for (var x = 0; x < MapWidth; x++)
            if (pixels.Contains(x, y)) expected.Add(y * MapWidth + x);

        foreach (var metresPerPixel in new[] { 0.5, 1, 2 })
        foreach (var width in new[] { 0.3, 3, 6, 7.7 })
            Assert.Equal(expected, Strips(Lines(shape, metresPerPixel), new PassSettings(width, 10, 5, 18)).SelectMany(AllCells).Order());
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Ground_given_back_by_vehicles_of_different_widths_is_handed_out_once_more_and_nothing_twice(string shape)
    {
        var lines = Lines(shape);
        for (var seed = 0; seed < 30; seed++)
        {
            var random = new Random(seed);
            var ledger = new StripLedger(lines);
            var worked = new List<int>();
            var claimed = new List<Strip>();
            while (ledger.PixelCount > 0 || claimed.Count > 0)
            {
                if (claimed.Count < 4 && ledger.Claim(new PassSettings(random.Next(1, 12), 10, 5, 18), new VehiclePose(random.Next(MapWidth), random.Next(MapWidth), 1, 0, false)) is { } strip)
                {
                    claimed.Add(strip);
                    if (random.Next(3) > 0) continue;
                }
                var ended = claimed[random.Next(claimed.Count)];
                claimed.Remove(ended);
                var pieces = random.Next(2) == 0 ? ended.PieceCount : random.Next(ended.PieceCount);
                worked.AddRange(ended.Cells(0, pieces));
                ledger.GiveBack(ended, pieces);
                Assert.Equal(lines.Cells.Length, worked.Count + ledger.PixelCount + claimed.Sum(s => s.PixelCount));
            }
            Assert.Equal(lines.Cells.ToArray().Order(), worked.Order());
        }
    }

    [Fact]
    public void Ground_given_back_comes_before_new_ground_and_the_rest_of_a_wide_strip_stays()
    {
        var ledger = new StripLedger(Lines("rectangle"));
        var wide = ledger.Claim(Six, Corner)!;
        Assert.NotNull(ledger.Claim(Six, Corner));
        ledger.GiveBack(wide, 50);

        // Two narrow vehicles share what the wide one left.
        var narrow = new[] { ledger.Claim(new PassSettings(3, 10, 5, 18), Corner)!, ledger.Claim(new PassSettings(3, 10, 5, 18), Corner)! };
        Assert.Equal(wide.Cells(50, wide.PieceCount).ToArray().Order(), narrow.SelectMany(AllCells).Order());
        Assert.Equal(wide.Area.AcrossFrom, narrow[0].Area.AcrossFrom);
        Assert.Equal(wide.Area.AcrossTo, narrow[1].Area.AcrossTo);
    }

    [Fact]
    public void A_strip_given_back_untouched_is_new_ground_for_any_width()
    {
        var ledger = new StripLedger(Lines("rectangle"));
        ledger.GiveBack(ledger.Claim(new PassSettings(3, 10, 5, 18), Corner)!, 0);
        Assert.Equal(6 * 130, ledger.Claim(Six, Corner)!.PixelCount);
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Starts_at_the_nearer_end_and_strips_lie_side_by_side(string shape)
    {
        var strips = Strips(Lines(shape), Six);
        for (var i = 1; i < strips.Count; i++)
        {
            Assert.Equal(strips[i - 1].Area.AcrossTo, strips[i].Area.AcrossFrom);
            Assert.True(Distance(strips[i - 1].End, strips[i].Start) <= Distance(strips[i - 1].End, strips[i].End) + 1);
        }
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void A_piece_is_worked_where_the_vehicle_is(string shape)
    {
        foreach (var strip in Strips(Lines(shape), Six))
            for (var piece = 0; piece < strip.PieceCount; piece++)
            {
                var pose = strip.PoseAt(strip.PieceEndMs(piece));
                foreach (var cell in strip.Cells(piece, piece + 1))
                {
                    double dx = cell % MapWidth + 0.5 - pose.XPx, dy = cell / MapWidth + 0.5 - pose.YPx;
                    Assert.InRange(dx * pose.DirectionX + dy * pose.DirectionY, -Strip.PieceLengthMetres - 0.03, 0.01);
                    Assert.InRange(dy * pose.DirectionX - dx * pose.DirectionY, -Six.WidthMetres / 2 - 0.01, Six.WidthMetres / 2 + 0.01);
                }
            }
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Counts_the_pieces_finished_at_a_time(string shape)
    {
        foreach (var strip in Strips(Lines(shape), Six))
        {
            Assert.Equal(0, strip.PiecesDoneAt(-1));
            Assert.Equal(0, strip.PiecesDoneAt(0));
            Assert.Equal(strip.PieceCount, strip.PiecesDoneAt(strip.DurationMs));
            for (var piece = 0; piece < strip.PieceCount; piece++)
            {
                Assert.Equal(piece + 1, strip.PiecesDoneAt(strip.PieceEndMs(piece)));
                Assert.Equal(piece, strip.PiecesDoneAt(strip.PieceEndMs(piece) - 1));
            }
            Assert.True(strip.PoseAt(strip.DurationMs - 1).IsWorking);
            Assert.False(strip.PoseAt(strip.DurationMs).IsWorking);
        }
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void The_vehicle_never_jumps(string shape)
    {
        var strips = Strips(Lines(shape), Six);
        var poses = new List<VehiclePose>();
        for (var i = 0; i < strips.Count; i++)
        {
            for (long ms = 0; ms <= strips[i].DurationMs; ms += 100) poses.Add(strips[i].PoseAt(ms));
            if (i + 1 == strips.Count) break;
            var turn = new Turn(strips[i].End, strips[i + 1].Start, Six, 15, 1);
            for (long ms = 0; ms <= turn.DurationMs; ms += 100) poses.Add(turn.PoseAt(ms));
            Assert.Equal(strips[i + 1].Start, turn.PoseAt(turn.DurationMs));
        }
        for (var i = 1; i < poses.Count; i++)
        {
            Assert.InRange(Distance(poses[i - 1], poses[i]), 0, 2);
            Assert.Equal(1, poses[i].DirectionX * poses[i].DirectionX + poses[i].DirectionY * poses[i].DirectionY, 6);
        }
    }

    [Fact]
    public void A_turn_to_a_strip_further_away_takes_longer()
    {
        VehiclePose from = new(0, 0, 1, 0, false), beside = new(0, 6, -1, 0, false), further = new(0, 36, -1, 0, false);
        Assert.Equal(18_000, new Turn(from, beside, Six, 15, 1).DurationMs);
        // 30 m more at 15 km/h.
        Assert.Equal(18_000 + 7_200, new Turn(from, further, Six, 15, 1).DurationMs);
    }

    [Fact]
    public void A_long_field_is_worked_lengthways() =>
        Assert.Equal(new WorkDirection(16, 0), WorkDirection.For(Shape("rectangle")));

    private static double Distance(VehiclePose a, VehiclePose b) => Math.Sqrt(Math.Pow(a.XPx - b.XPx, 2) + Math.Pow(a.YPx - b.YPx, 2));
}
