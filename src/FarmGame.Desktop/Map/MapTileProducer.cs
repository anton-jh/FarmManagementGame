using System.Threading.Channels;
using FarmGame.Core.Maps;

namespace FarmGame.Desktop.Map;

/// <summary>
/// Loads a map on a background thread: decodes the image and checks the map, then prepares its tiles one by one into a small
/// bounded queue that the main thread drains. Every failure is caught and kept in <see cref="Failure"/> for the
/// main thread to handle; nothing escapes the background task.
/// </summary>
public sealed class MapTileProducer : IDisposable
{
    /// <summary>Tiles waiting for upload. A full-size tile with mips is about 5.6 MB.</summary>
    private const int QueueCapacity = 4;

    private readonly Channel<MapTileData> _channel = Channel.CreateBounded<MapTileData>(
        new BoundedChannelOptions(QueueCapacity) { SingleReader = true, SingleWriter = true });

    // Not disposed: it has no timer or linked tokens, and the task may still be checking it after Dispose.
    private readonly CancellationTokenSource _cancellation = new();
    private readonly Task _task;

    private CheckedMap? _map;
    private int _tileCount;
    private Exception? _failure;

    public MapTileProducer(string definitionPath, MapRules rules)
    {
        _task = Task.Run(() => ProduceAsync(definitionPath, rules, _cancellation.Token));
    }

    /// <summary>Known once the image is decoded and the map checked; null until then.</summary>
    public CheckedMap? Map => Volatile.Read(ref _map);

    /// <summary>The number of tiles the map has; valid once <see cref="Map"/> is set.</summary>
    public int TileCount => Volatile.Read(ref _tileCount);

    /// <summary>Prepared tiles, in <see cref="MapTileData.TileBounds"/> order.</summary>
    public ChannelReader<MapTileData> Tiles => _channel.Reader;

    /// <summary>True once the background work has ended, successfully or not. Every tile it made is in <see cref="Tiles"/> by then.</summary>
    public bool IsFinished => _task.IsCompleted;

    /// <summary>Why loading stopped; null if it succeeded or hasn't finished. Read it once <see cref="IsFinished"/> is true.</summary>
    public Exception? Failure => IsFinished ? Volatile.Read(ref _failure) : null;

    /// <summary>Asks the background work to stop. It stops at the next tile; decoding the image can't be interrupted.</summary>
    public void Dispose() => _cancellation.Cancel();

    private async Task ProduceAsync(string definitionPath, MapRules rules, CancellationToken cancellation)
    {
        try
        {
            var loaded = MapLoader.Load(definitionPath, rules);
            cancellation.ThrowIfCancellationRequested();

            var bounds = MapTileData.TileBounds(loaded.Imagery.Width, loaded.Imagery.Height);
            Volatile.Write(ref _tileCount, bounds.Count);
            Volatile.Write(ref _map, loaded.Map);

            foreach (var tileBounds in bounds)
            {
                cancellation.ThrowIfCancellationRequested();
                await _channel.Writer.WriteAsync(MapTileData.Prepare(loaded.Imagery, tileBounds), cancellation);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // Stopped on request: the reader has gone away.
        }
        catch (Exception ex)
        {
            // Handed to the main thread through Failure, which reports or rethrows it there.
            Volatile.Write(ref _failure, ex);
        }
        finally
        {
            _channel.Writer.TryComplete();
        }
    }
}
