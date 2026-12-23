using System.Diagnostics;
using System.Runtime.ExceptionServices;
using FarmGame.Core.World;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Map;

/// <summary>
/// Main-thread half of map loading: uploads the tiles a <see cref="MapTileProducer"/> prepares, a few per frame
/// within a time budget, so the game keeps drawing while a large map loads.
/// </summary>
public sealed class MapImageryLoader(GraphicsDevice device, string definitionPath) : IDisposable
{
    private readonly MapTileProducer _producer = new(definitionPath);
    private readonly List<MapTile> _uploaded = [];
    private readonly Stopwatch _budgetClock = new();
    private bool _resultTaken;

    /// <summary>Share of the tiles uploaded, or null while the image is still being read.</summary>
    public float? Fraction => _producer.World is null ? null : (float)_uploaded.Count / Math.Max(1, _producer.TileCount);

    public bool IsReadingImage => _producer.World is null;

    /// <summary>Uploads ready tiles until <paramref name="budget"/> is used up. True once every tile is uploaded.</summary>
    /// <exception cref="FarmGame.Core.Maps.MapLoadException">The map's files can't be used.</exception>
    public bool Pump(TimeSpan budget)
    {
        _budgetClock.Restart();
        while (_budgetClock.Elapsed < budget && _producer.Tiles.TryRead(out var tile))
            _uploaded.Add(tile.Upload(device));

        if (!_producer.IsFinished || _producer.Tiles.TryPeek(out _)) return false;
        if (_producer.Failure is { } failure) ExceptionDispatchInfo.Throw(failure);
        return true;
    }

    /// <summary>The loaded map. The caller owns the renderer from here on.</summary>
    public (WorldMap World, MapRenderer Renderer) TakeResult()
    {
        if (_resultTaken) throw new InvalidOperationException("The result has already been taken.");
        if (_producer.World is not { } world || _uploaded.Count != _producer.TileCount || !_producer.IsFinished)
            throw new InvalidOperationException("The map hasn't finished loading.");
        _resultTaken = true;
        return (world, new MapRenderer(_uploaded.ToArray()));
    }

    public void Dispose()
    {
        _producer.Dispose();
        if (_resultTaken) return;
        foreach (var tile in _uploaded) tile.Texture.Dispose();
        _uploaded.Clear();
    }
}
