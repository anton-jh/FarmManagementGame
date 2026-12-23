using FarmGame.Desktop.Input;
using FarmGame.Desktop.Screens;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Tests.Screens;

public class ScreenStackTests
{
    private sealed class FakeScreen(string name, List<string> log) : IScreen
    {
        public Point Viewport { get; private set; }
        public void SetViewport(Point viewportSizePx) => Viewport = viewportSizePx;
        public void Update(InputState input, float deltaSeconds, bool mouseActive) { }
        public void Draw(SpriteBatch spriteBatch) { }
        public void OnResumed() => log.Add($"resumed {name}");
        public void Dispose() => log.Add($"disposed {name}");
    }

    private readonly List<string> _log = [];
    private readonly ScreenStack _stack = new(new Point(800, 600));

    private FakeScreen Screen(string name) => new(name, _log);

    [Fact]
    public void Changes_wait_for_ApplyPending()
    {
        var root = Screen("root");
        _stack.Push(root);
        Assert.Equal(0, _stack.Count);

        _stack.ApplyPending();
        Assert.Same(root, _stack.Current);
        Assert.Equal(new Point(800, 600), root.Viewport);
    }

    [Fact]
    public void Pop_disposes_the_top_and_resumes_the_one_below()
    {
        var root = Screen("root");
        _stack.Push(root);
        _stack.Push(Screen("menu"));
        _stack.ApplyPending();

        _stack.Pop();
        _stack.ApplyPending();

        Assert.Same(root, _stack.Current);
        Assert.Equal(["disposed menu", "resumed root"], _log);
    }

    [Fact]
    public void Replace_disposes_the_top_without_resuming_anything()
    {
        _stack.Push(Screen("root"));
        _stack.Push(Screen("loading"));
        _stack.ApplyPending();

        var game = Screen("game");
        _stack.Replace(game);
        _stack.ApplyPending();

        Assert.Same(game, _stack.Current);
        Assert.Equal(2, _stack.Count);
        Assert.Equal(["disposed loading"], _log);
    }

    [Fact]
    public void PopToRoot_disposes_from_the_top_down()
    {
        var root = Screen("root");
        _stack.Push(root);
        _stack.Push(Screen("a"));
        _stack.Push(Screen("b"));
        _stack.ApplyPending();

        _stack.PopToRoot();
        _stack.ApplyPending();

        Assert.Same(root, _stack.Current);
        Assert.Equal(["disposed b", "disposed a", "resumed root"], _log);
    }

    [Fact]
    public void The_root_screen_cannot_be_popped()
    {
        _stack.Push(Screen("root"));
        _stack.ApplyPending();
        _stack.Pop();
        Assert.Throws<InvalidOperationException>(_stack.ApplyPending);
    }

    [Fact]
    public void Dispose_disposes_open_screens_and_screens_still_waiting_to_open()
    {
        _stack.Push(Screen("root"));
        _stack.ApplyPending();
        _stack.Push(Screen("waiting"));

        _stack.Dispose();

        Assert.Equal(["disposed waiting", "disposed root"], _log);
    }

    [Fact]
    public void New_viewport_reaches_every_open_screen()
    {
        var root = Screen("root");
        var top = Screen("top");
        _stack.Push(root);
        _stack.Push(top);
        _stack.ApplyPending();

        _stack.SetViewport(new Point(1024, 768));

        Assert.Equal(new Point(1024, 768), root.Viewport);
        Assert.Equal(new Point(1024, 768), top.Viewport);
    }
}
