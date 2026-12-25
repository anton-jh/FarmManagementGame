using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Map.Overlays;

/// <summary>
/// One <see cref="PixelMesh"/> per field, coloured by field ID. <see cref="Update"/> rebuilds only the meshes whose
/// pixels changed, so the editor can refresh after every edit.
/// </summary>
public sealed class FieldFills(GraphicsDevice device) : IDisposable
{
    private readonly Dictionary<FieldId, PixelMesh> _byField = [];
    private readonly List<PixelMesh> _meshes = [];

    public IReadOnlyList<PixelMesh> Meshes => _meshes;

    public void Update(FieldLayer fields)
    {
        var kept = new Dictionary<FieldId, PixelMesh>();
        _meshes.Clear();
        foreach (var (field, pixels) in fields.Fields)
        {
            if (pixels.IsEmpty || kept.ContainsKey(field.Id)) continue;
            if (!_byField.Remove(field.Id, out var mesh) || !ReferenceEquals(mesh.Pixels, pixels))
            {
                mesh?.Dispose();
                mesh = new PixelMesh(device, pixels, OverlayStyle.FieldFillColour(field.Id));
            }
            kept[field.Id] = mesh;
            _meshes.Add(mesh);
        }
        foreach (var stale in _byField.Values) stale.Dispose();
        _byField.Clear();
        foreach (var (id, mesh) in kept) _byField[id] = mesh;
    }

    public void Dispose()
    {
        foreach (var mesh in _byField.Values) mesh.Dispose();
        _byField.Clear();
        _meshes.Clear();
    }
}
