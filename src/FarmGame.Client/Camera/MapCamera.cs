using FarmGame.Client.Terrain;
using Godot;

namespace FarmGame.Client.Camera;

/// <summary>
/// The view over the map: slight perspective from a fixed direction. It moves over the ground and closer or further,
/// never so close that single map pixels get large.
/// </summary>
public sealed partial class MapCamera : Camera3D
{
    private const float FieldOfViewDegrees = 25;
    private const float YawDegrees = 30;
    private const float PitchDegrees = 48;

    /// <summary>The least ground shown from top to bottom of the view: 8 screen pixels per metre in a 1080-pixel window.</summary>
    private const float MinViewHeightMetres = 135;
    private const float ZoomStep = 1.15f;
    private const float PanViewsPerSecond = 0.9f;
    private const float Smoothing = 14;

    private readonly MapSurface _surface;
    private readonly float _maxDistance;
    private Vector3 _target;
    private float _targetDistance;
    private Vector3 _focus;

    public MapCamera(MapSurface surface)
    {
        _surface = surface;
        // Before everything placed by where the camera is this frame.
        ProcessPriority = -1;
        Fov = FieldOfViewDegrees;
        Rotation = new Vector3(Mathf.DegToRad(-PitchDegrees), Mathf.DegToRad(YawDegrees), 0);
        var size = (float)Math.Max(surface.World.WidthMetres, surface.World.HeightMetres);
        _maxDistance = Math.Max(MinDistance, size * 1.5f / ViewHeightPerDistance);
        JumpTo(surface.At(surface.World.WidthPx / 2.0, surface.World.HeightPx / 2.0), _maxDistance);
    }

    private static float ViewHeightPerDistance { get; } = 2 * Mathf.Tan(Mathf.DegToRad(FieldOfViewDegrees) / 2);

    private static float MinDistance => MinViewHeightMetres / ViewHeightPerDistance;

    public float Distance { get; private set; }

    /// <summary>How much the view shows from top to bottom at the point it looks at, seen straight on.</summary>
    public float ViewHeightMetres => Distance * ViewHeightPerDistance;

    /// <summary>Whether it is about as close as it gets.</summary>
    public bool IsClosest => ViewHeightMetres < 1.4f * MinViewHeightMetres;

    public void JumpTo(Vector3 focus, float distance)
    {
        GlideTo(focus, distance);
        (_focus, Distance) = (_target, _targetDistance);
        Place();
    }

    public void GlideTo(Vector3 focus, float? distance = null)
    {
        _targetDistance = Mathf.Clamp(distance ?? _targetDistance, MinDistance, _maxDistance);
        _target = OnMap(focus);
    }

    public void ShowWholeMap() => GlideTo(_surface.At(_surface.World.WidthPx / 2.0, _surface.World.HeightPx / 2.0), _maxDistance);

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true } wheel:
                ZoomAt(wheel.Position, 1 / ZoomStep);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true } wheel:
                ZoomAt(wheel.Position, ZoomStep);
                break;
            case InputEventMouseMotion motion when (motion.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0:
                _target = OnMap(_target + GroundAt(motion.Position - motion.Relative) - GroundAt(motion.Position));
                break;
        }
    }

    public override void _Process(double delta)
    {
        var move = Vector2.Zero;
        if (Pressed(Key.W, Key.Up)) move.Y -= 1;
        if (Pressed(Key.S, Key.Down)) move.Y += 1;
        if (Pressed(Key.A, Key.Left)) move.X -= 1;
        if (Pressed(Key.D, Key.Right)) move.X += 1;
        if (move != Vector2.Zero)
        {
            var step = move.Normalized() * _targetDistance * ViewHeightPerDistance * PanViewsPerSecond * (float)delta * (Input.IsPhysicalKeyPressed(Key.Shift) ? 2.5f : 1);
            _target = OnMap(_target + new Vector3(step.X, 0, step.Y).Rotated(Vector3.Up, Mathf.DegToRad(YawDegrees)));
        }

        var share = 1 - Mathf.Exp(-Smoothing * (float)delta);
        _focus = _focus.Lerp(_target, share);
        Distance = Mathf.Lerp(Distance, _targetDistance, share);
        Place();
    }

    private static bool Pressed(Key a, Key b) => Input.IsPhysicalKeyPressed(a) || Input.IsPhysicalKeyPressed(b);

    /// <summary>Zooms so that the ground under the pointer stays under it.</summary>
    private void ZoomAt(Vector2 pointer, float factor)
    {
        var distance = Mathf.Clamp(_targetDistance * factor, MinDistance, _maxDistance);
        var under = GroundAt(pointer);
        _target = OnMap(under + (_target - under) * (distance / _targetDistance));
        _targetDistance = distance;
    }

    /// <summary>The ground seen at a screen position, or null when it isn't on the map.</summary>
    public Vector3? MapPointAt(Vector2 screen)
    {
        const int steps = 256;
        Vector3 from = ProjectRayOrigin(screen), along = ProjectRayNormal(screen);
        var near = (_surface.Heights.MaxMetres + 1 - from.Y) / along.Y;
        var far = (_surface.Heights.MinMetres - 1 - from.Y) / along.Y;

        // Walk down through the heights the ground can have, then close in on the first crossing.
        for (var i = 1; i <= steps; i++)
        {
            var below = near + (far - near) * i / steps;
            if (AboveGround(from + along * below) > 0) continue;
            var above = near + (far - near) * (i - 1) / steps;
            for (var halving = 0; halving < 16; halving++)
            {
                var middle = (above + below) / 2;
                if (AboveGround(from + along * middle) > 0) above = middle; else below = middle;
            }
            var at = from + along * below;
            return at.X >= 0 && at.Z >= 0 && at.X < _surface.World.WidthMetres && at.Z < _surface.World.HeightMetres ? at : null;
        }
        return null;
    }

    private float AboveGround(Vector3 at) => at.Y - _surface.HeightAt(at.X, at.Z);

    /// <summary>Where the pointer meets the level the camera looks at.</summary>
    private Vector3 GroundAt(Vector2 pointer)
    {
        Vector3 from = ProjectRayOrigin(pointer), along = ProjectRayNormal(pointer);
        return from + along * ((_focus.Y - from.Y) / along.Y);
    }

    private Vector3 OnMap(Vector3 at)
    {
        at.X = Mathf.Clamp(at.X, 0, (float)_surface.World.WidthMetres);
        at.Z = Mathf.Clamp(at.Z, 0, (float)_surface.World.HeightMetres);
        at.Y = _surface.HeightAt(at.X, at.Z);
        return at;
    }

    private void Place()
    {
        Position = _focus + Basis.Z * Distance;
        Near = Distance * 0.3f;
        Far = Distance * 2.5f + 500;
    }
}
