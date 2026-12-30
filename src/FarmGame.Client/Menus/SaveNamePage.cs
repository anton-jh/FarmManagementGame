using FarmGame.Client.Hud;
using FarmGame.Core.Files;
using FarmGame.Core.Saves;
using Godot;

namespace FarmGame.Client.Menus;

/// <summary>Asks for a save's name.</summary>
public sealed partial class SaveNamePage : Control
{
    private readonly LineEdit _name = new() { MaxLength = PortableFileName.MaxLength };
    private readonly Label _problem = new() { ThemeTypeVariation = HudTheme.Problem, AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private readonly Button _save;
    private readonly Action<SaveName> _chosen;

    public SaveNamePage(Action<SaveName> chosen, Action back)
    {
        _chosen = chosen;
        SetAnchorsPreset(LayoutPreset.FullRect);
        _save = MenuPanel.Button("Save (Enter)", Submit);
        AddChild(new MenuPanel("Save as", _name, _problem, _save, MenuPanel.Button("Back (Esc)", back)));
        _name.TextChanged += _ => Check();
        _name.TextSubmitted += _ => Submit();
        // Otherwise the first press only stops the typing.
        _name.GuiInput += @event =>
        {
            if (@event is not InputEventKey { Pressed: true, PhysicalKeycode: Key.Escape }) return;
            _name.AcceptEvent();
            back();
        };
    }

    /// <summary>Shows the page with a name to keep or type over.</summary>
    public void Suggest(string name)
    {
        _name.Text = name;
        _name.GrabFocus();
        _name.SelectAll();
        Check();
    }

    private void Check()
    {
        var problem = SaveName.ProblemWith(_name.Text.Trim());
        _save.Disabled = problem is not null;
        // An empty name needs no explaining.
        _problem.Text = _name.Text.Length > 0 ? problem ?? "" : "";
    }

    private void Submit()
    {
        if (SaveName.ProblemWith(_name.Text.Trim()) is null) _chosen(new SaveName(_name.Text.Trim()));
    }
}
