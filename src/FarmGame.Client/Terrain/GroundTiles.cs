using System.Runtime.InteropServices;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using Godot;

namespace FarmGame.Client.Terrain;

/// <summary>
/// The ground layer as small textures, one per tile, for the shaders. Covers are sent again only for tiles that
/// changed; what belongs to the fields themselves is sent once. A border of one pixel around each tile lets the
/// shader blend across tiles.
/// </summary>
public sealed class GroundTiles
{
    private const int Border = 1;
    private const int Side = GroundLayer.TileSizePx + 2 * Border;

    /// <summary>More changed tiles than this wait for the next frames, so a busy moment doesn't cause a slow frame.</summary>
    private const int MaxSentPerFrame = 24;

    private readonly GroundLayer _ground;
    private readonly ImageTexture[] _covers;
    private readonly ImageTexture[] _fields;
    private readonly int[] _shown;
    private readonly byte[] _buffer = new byte[Side * Side];
    private readonly Image _image = Image.CreateEmpty(Side, Side, false, Image.Format.R8);
    private int _next;

    /// <param name="fieldEdges">From <see cref="FieldEdges.Distances"/>.</param>
    /// <param name="bareGround">From <see cref="BareGround.Mark"/>.</param>
    public GroundTiles(GroundLayer ground, FieldLayer fields, byte[] fieldEdges, byte[] bareGround)
    {
        _ground = ground;
        _covers = new ImageTexture[ground.TileColumns * ground.TileRows];
        _fields = new ImageTexture[_covers.Length];
        _shown = new int[_covers.Length];

        var directions = new byte[ground.WidthPx * ground.HeightPx];
        var shades = new byte[directions.Length];
        foreach (var field in fields.Fields) Mark(field, directions, shades);

        byte[][] channels = [directions, shades, fieldEdges, bareGround];
        var mixed = new byte[Side * Side * channels.Length];
        for (var i = 0; i < _covers.Length; i++)
        {
            for (var channel = 0; channel < channels.Length; channel++)
            {
                CopyTile(i, channels[channel], _buffer);
                for (var p = 0; p < _buffer.Length; p++) mixed[p * channels.Length + channel] = _buffer[p];
            }
            _fields[i] = ImageTexture.CreateFromImage(Image.CreateFromData(Side, Side, false, Image.Format.Rgba8, mixed));

            FillCovers(i);
            _covers[i] = ImageTexture.CreateFromImage(_image);
        }
    }

    /// <summary>Red holds each pixel's <see cref="GroundCover"/>.</summary>
    public ImageTexture Covers(int column, int row) => _covers[row * _ground.TileColumns + column];

    /// <summary>Red holds the field's work direction as a share of a half turn; green a shade that sets fields apart; blue the distance from its edge (<see cref="FieldEdges"/>); alpha where no grass grows (<see cref="BareGround"/>).</summary>
    public ImageTexture Fields(int column, int row) => _fields[row * _ground.TileColumns + column];

    /// <summary>How many tiles the last update sent.</summary>
    public int SentLastUpdate { get; private set; }

    /// <summary>Sends tiles that changed, taking turns when there are many; sets <see cref="SentLastUpdate"/>.</summary>
    public void Update()
    {
        SentLastUpdate = 0;
        for (var n = 0; n < _covers.Length && SentLastUpdate < MaxSentPerFrame; n++)
        {
            var i = _next;
            _next = (_next + 1) % _covers.Length;
            if (_shown[i] == Revision(i)) continue;
            FillCovers(i);
            _covers[i].Update(_image);
            SentLastUpdate++;
        }
    }

    private int Revision(int tile) => _ground.TileRevision(tile % _ground.TileColumns, tile / _ground.TileColumns);

    private void FillCovers(int tile)
    {
        _shown[tile] = Revision(tile);
        CopyTile(tile, MemoryMarshal.AsBytes(_ground.Cells), _buffer);
        _image.SetData(Side, Side, false, Image.Format.R8, _buffer);
    }

    /// <summary>Copies a tile and its border out of a whole-map layer. Outside the map the nearest pixel is repeated.</summary>
    private void CopyTile(int tile, ReadOnlySpan<byte> layer, Span<byte> output)
    {
        var left = tile % _ground.TileColumns * GroundLayer.TileSizePx - Border;
        var top = tile / _ground.TileColumns * GroundLayer.TileSizePx - Border;
        var from = Math.Max(left, 0);
        var to = Math.Min(left + Side, _ground.WidthPx);
        for (var y = 0; y < Side; y++)
        {
            var source = layer.Slice(Math.Clamp(top + y, 0, _ground.HeightPx - 1) * _ground.WidthPx, _ground.WidthPx);
            var row = output.Slice(y * Side, Side);
            source[from..to].CopyTo(row[(from - left)..]);
            row[..(from - left)].Fill(source[0]);
            row[(to - left)..].Fill(source[^1]);
        }
    }

    private void Mark(FieldPixels field, byte[] directions, byte[] shades)
    {
        var work = WorkDirection.For(field.Field);
        var direction = (byte)(Mathf.PosMod(Mathf.Atan2(work.Y, work.X), Mathf.Pi) / Mathf.Pi * 255);
        var shade = (byte)(field.Field.Id.Value * 97 % 256);
        var pixels = field.Pixels;
        for (var y = pixels.Top; y < pixels.Bottom; y++)
        {
            var row = pixels.Row(y);
            for (var i = 0; i < row.Length; i += 2)
            {
                directions.AsSpan(y * _ground.WidthPx + row[i], row[i + 1] - row[i]).Fill(direction);
                shades.AsSpan(y * _ground.WidthPx + row[i], row[i + 1] - row[i]).Fill(shade);
            }
        }
    }
}
