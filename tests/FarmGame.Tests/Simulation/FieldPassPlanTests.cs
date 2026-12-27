using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Simulation;

public sealed class FieldPassPlanTests
{
    private const int MapWidth = 200;

    private static readonly Implement Cultivator = new(new ImplementId("c"), "Cultivator", ImplementKind.Cultivator, 6, 10, 18, ValueList.Of(GroundCover.Stubble), GroundCover.Cultivated);

    public static TheoryData<string> Shapes => ["rectangle", "slanted", "with island", "one pixel"];

    private static Field Shape(string name) => name switch
    {
        "rectangle" => Field(1, name, Rect(20, 30, 150, 90)),
        "slanted" => Field(1, name, Ring((20, 60), (140, 10), (180, 90), (60, 150))),
        "with island" => Field(1, name, Part(Rect(20, 20, 160, 140), Rect(60, 50, 100, 90))),
        "one pixel" => Field(1, name, Rect(7, 9, 8, 10)),
        _ => throw new ArgumentException(name),
    };

    private static (PixelSpans Pixels, FieldPassPlan Plan) Plan(string shape, double metresPerPixel = 1)
    {
        var field = Shape(shape);
        var pixels = FieldRasteriser.Rasterise(field, MapWidth, MapWidth);
        return (pixels, new FieldPassPlan(pixels, WorkDirection.For(field), Cultivator, metresPerPixel, MapWidth));
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Works_every_pixel_of_the_field_exactly_once(string shape)
    {
        foreach (var metresPerPixel in new[] { 0.5, 1, 2 })
        {
            var (pixels, plan) = Plan(shape, metresPerPixel);
            var cells = plan.Cells(0, plan.PieceCount).ToArray();

            Assert.Equal(pixels.PixelCount, cells.Length);
            Assert.Equal(cells.Length, cells.Distinct().Count());
            Assert.All(cells, cell => Assert.True(pixels.Contains(cell % MapWidth, cell / MapWidth)));
        }
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Pieces_finish_in_order_and_the_last_one_ends_the_pass(string shape)
    {
        var (_, plan) = Plan(shape);
        for (var i = 1; i < plan.PieceCount; i++) Assert.True(plan.PieceEndMs(i) > plan.PieceEndMs(i - 1));
        Assert.Equal(plan.DurationMs, plan.PieceEndMs(plan.PieceCount - 1));
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void A_piece_is_worked_where_the_vehicle_is(string shape)
    {
        var (_, plan) = Plan(shape);
        for (var piece = 0; piece < plan.PieceCount; piece++)
        {
            var pose = plan.PoseAt(plan.PieceEndMs(piece));
            foreach (var cell in plan.Cells(piece, piece + 1))
            {
                double dx = cell % MapWidth + 0.5 - pose.XPx, dy = cell / MapWidth + 0.5 - pose.YPx;
                var along = dx * pose.DirectionX + dy * pose.DirectionY;
                var across = dy * pose.DirectionX - dx * pose.DirectionY;
                Assert.InRange(along, -FieldPassPlan.PieceLengthMetres - 0.01, 0.01);
                Assert.InRange(across, -Cultivator.WorkingWidthMetres / 2 - 0.01, Cultivator.WorkingWidthMetres / 2 + 0.01);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void The_vehicle_never_jumps(string shape)
    {
        var (_, plan) = Plan(shape);
        var previous = plan.PoseAt(0);
        for (long ms = 100; ms <= plan.DurationMs; ms += 100)
        {
            var pose = plan.PoseAt(ms);
            Assert.InRange(Math.Sqrt(Math.Pow(pose.XPx - previous.XPx, 2) + Math.Pow(pose.YPx - previous.YPx, 2)), 0, 2);
            Assert.Equal(1, pose.DirectionX * pose.DirectionX + pose.DirectionY * pose.DirectionY, 6);
            previous = pose;
        }
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Counts_the_pieces_finished_at_a_time(string shape)
    {
        var (_, plan) = Plan(shape);
        Assert.Equal(0, plan.PiecesDoneAt(0));
        Assert.Equal(plan.PieceCount, plan.PiecesDoneAt(plan.DurationMs));
        for (var piece = 0; piece < plan.PieceCount; piece++)
        {
            Assert.Equal(piece + 1, plan.PiecesDoneAt(plan.PieceEndMs(piece)));
            Assert.Equal(piece, plan.PiecesDoneAt(plan.PieceEndMs(piece) - 1));

            // The vehicle works from here to the end of the swath, and then turns or stops.
            var swathEndMs = plan.SwathEndMs(piece);
            Assert.True(swathEndMs >= plan.PieceEndMs(piece));
            Assert.True(plan.PoseAt(swathEndMs - 1).IsWorking);
            Assert.False(plan.PoseAt(swathEndMs + 1).IsWorking);
            Assert.Equal(plan.PoseAt(plan.PieceEndMs(piece) - 1).DirectionX, plan.PoseAt(swathEndMs - 1).DirectionX);
        }
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void The_path_ahead_starts_at_the_vehicle_and_ends_where_it_will_be(string shape)
    {
        var (_, plan) = Plan(shape);
        for (long ms = 0; ms <= plan.DurationMs; ms += Math.Max(1, plan.DurationMs / 40))
        {
            var path = new List<VehiclePose>();
            plan.AddPathAhead(ms, 1, path);
            Assert.Equal(plan.PoseAt(ms), path[0]);

            var all = new List<VehiclePose>();
            plan.AddPathAhead(ms, int.MaxValue / 2, all);
            Assert.Equal(plan.PoseAt(plan.DurationMs) with { IsWorking = true }, all[^1] with { IsWorking = true });
            Assert.Equal(path, all.Take(path.Count));
        }
    }

    [Fact]
    public void A_long_field_is_worked_lengthways() =>
        Assert.Equal(new WorkDirection(16, 0), WorkDirection.For(Shape("rectangle")));
}
