using System.Globalization;
using FarmGame.Client.Camera;
using FarmGame.Client.Overlays;
using FarmGame.Client.Time;
using Godot;

namespace FarmGame.Client.Dev;

/// <summary>Development options, given after <c>--</c> on the command line.</summary>
/// <param name="MapPath">A <c>map.json</c> to open instead of the placeholder map.</param>
/// <param name="SavePath">A save to open instead of a new farm.</param>
/// <param name="CapturePath">Saves a picture of the first settled view here, then quits.</param>
/// <param name="ConfigPath">A prototype farm config to use instead of the game's.</param>
/// <param name="FillQueues">Gives every vehicle this many fields to work before the game starts.</param>
/// <param name="Direction">Which way to look, as <c>yaw,pitch</c> in degrees.</param>
/// <param name="At">The map pixel to look at, as <c>x,y</c>, instead of a vehicle.</param>
/// <param name="Lens">Keeps the round window onto the ground open at this screen position, as <c>x,y</c>.</param>
/// <param name="Hover">Marks what is at this screen position, as <c>x,y</c>, as if the pointer were there.</param>
/// <param name="Input">What to click and press before the picture is taken, as for <see cref="DevInput"/>.</param>
/// <param name="OpenField">Opens the window of the field with this number.</param>
/// <param name="OpenVehicle">Opens the window of the vehicle with this number, counted from 0 like <paramref name="Vehicle"/>.</param>
/// <param name="OpenFarmyard">Opens the window of the farmyard with this number.</param>
/// <param name="Speed">What the clock starts with, in simulated seconds per second. 0 is paused.</param>
/// <param name="SkipHours">Starts with a skip this far ahead. 0 for none.</param>
/// <param name="BenchmarkSeconds">Measures frames for this long without pausing for alerts, prints the result, then quits. 0 for a normal run.</param>
public sealed record DevOptions(
    string? MapPath, string? SavePath, string? CapturePath, string? ConfigPath, double BenchmarkSeconds, double Hours, int FillQueues, float? ViewHeightMetres, ViewDirection? Direction, Vector2? At, int? Vehicle, Overlay Overlay, int? Speed, Vector2? Lens, Vector2? Hover, string? Input, int? OpenField, int? OpenVehicle, int? OpenFarmyard, double SkipHours)
{
    /// <summary>For a normal run.</summary>
    public static DevOptions None { get; } = new(null, null, null, null, 0, 0, 0, null, null, null, null, Overlay.None, null, null, null, null, null, null, null, 0);

    /// <summary>Whether the game quits once it has done what the options ask for.</summary>
    public bool QuitsByItself => CapturePath is not null || BenchmarkSeconds > 0;

    public static DevOptions Parse(string[] args)
    {
        var options = None;
        for (var i = 0; i < args.Length; i++)
        {
            var name = args[i];
            if (i + 1 >= args.Length) throw new ArgumentException($"'{name}' needs a value.");
            var value = args[++i];
            options = name switch
            {
                "--map" => options with { MapPath = value },
                "--load" => options with { SavePath = value },
                "--capture" => options with { CapturePath = value },
                "--config" => options with { ConfigPath = value },
                "--benchmark" => options with { BenchmarkSeconds = Number(value) },
                "--hours" => options with { Hours = Number(value) },
                "--fill-queues" => options with { FillQueues = (int)Number(value) },
                "--view" => options with { ViewHeightMetres = (float)Number(value) },
                "--direction" => options with { Direction = DirectionOf(Point(value)) },
                "--at" => options with { At = Point(value) },
                "--vehicle" => options with { Vehicle = (int)Number(value) },
                "--overlay" => options with { Overlay = Enum.Parse<Overlay>(value) },
                "--lens" => options with { Lens = Point(value) },
                "--hover" => options with { Hover = Point(value) },
                "--input" => options with { Input = value },
                "--open-field" => options with { OpenField = (int)Number(value) },
                "--open-vehicle" => options with { OpenVehicle = (int)Number(value) },
                "--open-farmyard" => options with { OpenFarmyard = (int)Number(value) },
                "--speed" => options with { Speed = SpeedOf(value) },
                "--skip" => options with { SkipHours = Number(value) },
                _ => throw new ArgumentException($"Unknown option '{name}'."),
            };
        }
        return options;
    }

    public static Vector2 Point(string value)
    {
        var parts = value.Split(',');
        if (parts.Length != 2) throw new FormatException($"'{value}' isn't a position such as 100,200.");
        return new Vector2((float)Number(parts[0]), (float)Number(parts[1]));
    }

    private static int SpeedOf(string value) =>
        Number(value) is >= 0 and <= GameClock.FastestSpeed and var speed ? (int)speed : throw new ArgumentException($"--speed has to be from 0 to {GameClock.FastestSpeed}, not '{value}'. Use --skip for more.");

    private static ViewDirection DirectionOf(Vector2 yawAndPitch) => new(yawAndPitch.X, yawAndPitch.Y);

    private static double Number(string value) => double.Parse(value, CultureInfo.InvariantCulture);
}
