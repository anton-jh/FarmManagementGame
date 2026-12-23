using Microsoft.Xna.Framework;

namespace FarmGame.Desktop.Screens;

/// <summary>
/// The open screens; only the top one is updated and drawn. Changes requested during a frame take effect in
/// <see cref="ApplyPending"/>, so a screen is never disposed while its own Update is still running.
/// Removed screens are disposed.
/// </summary>
public sealed class ScreenStack(Point viewportSizePx) : IDisposable
{
    private enum Change { Push, Pop, Replace, PopToRoot }

    private readonly List<IScreen> _screens = [];
    private readonly List<(Change Change, IScreen? Screen)> _pending = [];
    private Point _viewportSizePx = viewportSizePx;

    public IScreen Current => _screens.Count > 0 ? _screens[^1] : throw new InvalidOperationException("No screen is open.");

    public int Count => _screens.Count;

    public bool QuitRequested { get; private set; }

    public void Push(IScreen screen) => _pending.Add((Change.Push, screen));

    /// <summary>Closes the top screen. The root screen can't be closed; use <see cref="Quit"/>.</summary>
    public void Pop() => _pending.Add((Change.Pop, null));

    /// <summary>Closes the top screen and opens <paramref name="screen"/> in its place.</summary>
    public void Replace(IScreen screen) => _pending.Add((Change.Replace, screen));

    /// <summary>Closes every screen except the root.</summary>
    public void PopToRoot() => _pending.Add((Change.PopToRoot, null));

    public void Quit() => QuitRequested = true;

    public void SetViewport(Point viewportSizePx)
    {
        _viewportSizePx = viewportSizePx;
        foreach (var screen in _screens) screen.SetViewport(viewportSizePx);
    }

    public void ApplyPending()
    {
        // A resumed or added screen may queue more changes; they run in the same pass.
        for (var i = 0; i < _pending.Count; i++)
        {
            var (change, screen) = _pending[i];
            switch (change)
            {
                case Change.Push:
                    Add(screen!);
                    break;
                case Change.Pop:
                    if (_screens.Count < 2) throw new InvalidOperationException("The root screen can't be closed.");
                    RemoveTop();
                    _screens[^1].OnResumed();
                    break;
                case Change.Replace:
                    RemoveTop();
                    Add(screen!);
                    break;
                case Change.PopToRoot:
                    if (_screens.Count < 2) break;
                    while (_screens.Count > 1) RemoveTop();
                    _screens[0].OnResumed();
                    break;
            }
        }
        _pending.Clear();
    }

    public void Dispose()
    {
        foreach (var (_, screen) in _pending) screen?.Dispose();
        _pending.Clear();
        while (_screens.Count > 0) RemoveTop();
    }

    private void Add(IScreen screen)
    {
        _screens.Add(screen);
        screen.SetViewport(_viewportSizePx);
    }

    private void RemoveTop()
    {
        var top = _screens[^1];
        _screens.RemoveAt(_screens.Count - 1);
        top.Dispose();
    }
}
