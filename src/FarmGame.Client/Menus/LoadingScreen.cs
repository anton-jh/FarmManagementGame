using FarmGame.Client.Hud;
using FarmGame.Client.Saves;
using FarmGame.Client.Style;
using FarmGame.Core.Maps;
using FarmGame.Core.Saves;
using Godot;

namespace FarmGame.Client.Menus;

/// <summary>Shown while a farm is loaded in the background.</summary>
public sealed partial class LoadingScreen : Control
{
    private readonly Action<LoadedFarm> _loaded;
    private readonly Action<string> _failed;
    private Task<LoadedFarm>? _loading;

    /// <param name="failed">Gets why the farm can't be opened, in plain words.</param>
    public LoadingScreen(Func<LoadedFarm> load, Action<LoadedFarm> loaded, Action<string> failed)
    {
        (_loaded, _failed) = (loaded, failed);
        Theme = HudTheme.Create();
        SetAnchorsPreset(LayoutPreset.FullRect);
        var background = new ColorRect { Color = Palette.Background };
        var message = new Label { Text = "Loading the farm…", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        foreach (var layer in (ReadOnlySpan<Control>)[background, message])
        {
            layer.SetAnchorsPreset(LayoutPreset.FullRect);
            AddChild(layer);
        }
        _loading = Task.Run(load);
    }

    public override void _Process(double delta)
    {
        if (_loading is not { IsCompleted: true } done) return;
        _loading = null;
        if (done.IsCompletedSuccessfully)
        {
            _loaded(done.Result);
            return;
        }
        GD.PushError($"A farm couldn't be loaded: {done.Exception}");
        _failed(done.Exception?.InnerException switch
        {
            MapLoadException map => $"The map couldn't be opened. {map.Reason}",
            SaveLoadException save => $"The save couldn't be opened. {save.Reason}",
            _ => "The farm couldn't be opened. The log has the details.",
        });
    }
}
