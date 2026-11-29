using System.Numerics;
using Content.Client.UserInterface.Controls;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Client._Inferus.Treatment;

/// <summary>
/// The heart of every minigame!
/// It puts itself exactly over the game viewport, so the XAML of a minigame is laid out relative to the viewport.
/// It owns the hand every minigame shares. Right-click leaves the minigame. I really need to make it so pressing any key does the same.
/// All positions are in UI units.
/// </summary>
public class ViewportMinigameControl : Control
{
    /// <summary>Draws a thin red outline around the viewport area, to check it is where it should be</summary>
    private const bool ShowBounds = false;

    [Dependency] private IUserInterfaceManager _uiManager = default!;

    public event Action? CloseRequested;

    /// <summary>The middle of this control, which is the middle of the game viewport</summary>
    protected Vector2 Center;

    /// <summary>The size of the game viewport</summary>
    protected Vector2 ViewportSize;

    /// <summary>Where the hand is drawn, with the spring, the shake and any anchor in it</summary>
    protected Vector2 HandPos;

    /// <summary>
    /// Where the hand follows the cursor and shakes, without any anchor. This is what minigames judge the player by
    /// </summary>
    protected Vector2 FreeHandPos;

    /// <summary>
    /// A minigame sets this to pin the visible hand to something, like gauze that is being dragged. The hand blends onto it and back
    /// </summary>
    protected Vector2? HandAnchor;

    /// <summary>Whether the mouse button is held down</summary>
    protected bool Pressing;

    private readonly Random _random = new();
    private Vector2 _cursor;
    private bool _hasCursor;
    private Vector2 _hand;
    private Vector2 _handVelocity;
    private bool _handReady;
    private Vector2 _shakeOffset;
    private Vector2 _shakeGoal;
    private float _shakeTimer;
    private float _shake = 3f;
    private float _pain;
    private float _alertness = 1f;
    private Vector2 _lastAnchor;
    private float _anchorBlend;

    protected ViewportMinigameControl()
    {
        IoCManager.InjectDependencies(this);
        MouseFilter = MouseFilterMode.Stop;
    }

    /// <summary>The hand of the minigame, a MinigameHand in its XAML, it has to be a child of a LayoutContainer</summary>
    protected virtual MinigameHand? HandControl => null;

    /// <summary>How far the hand drifts</summary>
    public void SetShake(float shake)
    {
        _shake = shake;
    }

    /// <summary>How much pain the user is in from 0 to 1</summary>
    public void SetPain(float pain)
    {
        _pain = Math.Clamp(pain, 0f, 1f);
    }

    /// <summary>How awake the user is from 0 to 1</summary>
    public void SetAlertness(float alertness)
    {
        _alertness = Math.Clamp(alertness, 0f, 1f);
    }

    /// <summary>Puts a control in a LayoutContainer so it is a circle of the given size around the given middle</summary>
    protected static void Place(Control control, Vector2 center, float diameter)
    {
        LayoutContainer.SetPosition(control, center - new Vector2(diameter / 2f));
        control.SetSize = new Vector2(diameter);
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        _cursor = args.RelativePosition;
        _hasCursor = true;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Function == EngineKeyFunctions.UIRightClick)
        {
            CloseRequested?.Invoke();
            args.Handle();
        }
        else if (args.Function == EngineKeyFunctions.UIClick)
        {
            Pressing = true;
            OnPressed();
            args.Handle();
        }
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);

        if (args.Function != EngineKeyFunctions.UIClick || !Pressing)
            return;

        Pressing = false;
        OnReleased();
        args.Handle();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        FitToViewport();
        ViewportSize = Size;
        Center = Size / 2f;

        var dt = args.DeltaSeconds;
        var cursor = _hasCursor ? _cursor : Center;
        if (!_handReady)
        {
            _hand = cursor;
            _handReady = true;
        }

        // The hand is on a loose spring, y'know, for *realism*!!
        var stiffness = 170f * (0.25f + 0.75f * _alertness);
        var damping = 0.66f * MathF.Sqrt(stiffness);        var steps = Math.Max(1, (int) MathF.Ceiling(dt / 0.008f));
        var step = dt / steps;
        for (var i = 0; i < steps; i++)
        {
            _handVelocity += ((cursor - _hand) * stiffness - _handVelocity * damping) * step;
            _hand += _handVelocity * step;
        }

        _shakeTimer -= dt;
        if (_shakeTimer <= 0f)
        {
            _shakeTimer = 0.05f;
            _shakeGoal = new Vector2(Noise(), Noise()) * _shake;
        }

        _shakeOffset += (_shakeGoal - _shakeOffset) * Math.Min(1f, dt * 16f);
        FreeHandPos = _hand + _shakeOffset;

        if (HandAnchor is { } anchor)
            _lastAnchor = anchor;

        var blendTarget = HandAnchor.HasValue ? 1f : 0f;
        _anchorBlend += (blendTarget - _anchorBlend) * Math.Min(1f, dt * 20f);
        HandPos = Vector2.Lerp(FreeHandPos, _lastAnchor + _shakeOffset, _anchorBlend);

        if (HandControl is { } hand)
        {
            hand.Refresh(Pressing, _pain);
            LayoutContainer.SetPosition(hand, HandPos - hand.MinSize / 2f);
        }

        UpdateMinigame(dt);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (ShowBounds)
            handle.DrawRect(new UIBox2(0f, 0f, PixelWidth - 1f, PixelHeight - 1f), Color.Red.WithAlpha(0.6f), false);
    }

    private void FitToViewport()
    {
        var viewport = _uiManager.ActiveScreen?.GetWidget<MainViewport>();
        var scale = UIScale;

        if (viewport == null || !viewport.Visible)
        {
            LayoutContainer.SetPosition(this, Vector2.Zero);
            SetSize = _uiManager.WindowRoot.Size;
            return;
        }

        var position = new Vector2(viewport.GlobalPixelPosition.X, viewport.GlobalPixelPosition.Y);
        LayoutContainer.SetPosition(this, position / scale);
        SetSize = new Vector2(viewport.PixelWidth, viewport.PixelHeight) / scale;
    }

    private float Noise() => (float) _random.NextDouble() * 2f - 1f;

    protected virtual void OnPressed()
    {
    }

    protected virtual void OnReleased()
    {
    }

    /// <summary>Runs every frame after the hand has moved, it places the parts of the minigame</summary>
    protected virtual void UpdateMinigame(float deltaSeconds)
    {
    }
}
