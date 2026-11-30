using System.Numerics;
using Content.Client.Resources;
using Content.Shared.Humanoid;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.Utility;
using Robust.Shared.Maths;
using Robust.Shared.Utility;
using SixLabors.ImageSharp.PixelFormats;
using Color = Robust.Shared.Maths.Color;
using Image = SixLabors.ImageSharp.Image;

namespace Content.Client._Inferus.Treatment;

/// <summary>
/// The arm every treatment minigame shares. The palm sits on the hand position, the arm hangs below it and sways as it moves,
/// fading out toward its end and toward the bottom of the screen. An open hand normally, a fist while the mouse is held.
/// Put one in a minigame's XAML as the last child of its layout container, the base control stretches it over the field and moves it.
/// </summary>
public sealed partial class MinigameHand : Control
{
    private const string TexturePath = "/Textures/_Inferus/Interface/Treatment/";

    /// <summary>Strips the arm is cut into, so the fade can run down its length</summary>
    private const int Strips = 24;

    /// <summary>The middle of the palm in each sprite, in sprite pixels. This is the point that sits on the cursor</summary>
    private static readonly Dictionary<string, Vector2> Palms = new()
    {
        ["human_hand"] = new Vector2(75f, 95f),
        ["human_fist"] = new Vector2(70f, 88f),
        ["moth_hand"] = new Vector2(65f, 105f),
        ["moth_fist"] = new Vector2(66f, 100f),
    };

    /// <summary>Species with their own arm sprites, everyone else gets the human ones</summary>
    private static readonly Dictionary<string, string> SpeciesSprites = new()
    {
        ["Moth"] = "moth",
    };

    [Dependency] private IResourceCache _cache = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IEntityManager _entMan = default!;

    private readonly DrawVertexUV2DColor[] _verts = new DrawVertexUV2DColor[Strips * 6];

    private Texture? _open;
    private Texture? _fist;
    private Vector2 _openPalm;
    private Vector2 _fistPalm;
    private float _openSwayX;
    private float _fistSwayX;

    private Vector2 _palm;
    private Vector2 _lastPalm;
    private Vector2 _speed;
    private bool _hasPalm;
    private float _sway;
    private float _swayVelocity;
    private float _time;
    private bool _pressing;
    private float _pain;

    /// <summary>The most opaque the arm gets. It is capped at 0.55 so what is behind it always shows through</summary>
    public float MaxOpacity
    {
        get => _maxOpacity;
        set => _maxOpacity = Math.Clamp(value, 0f, 0.55f);
    }

    private float _maxOpacity = 0.55f;

    /// <summary>How big the sprite is drawn, 1 is one sprite pixel per UI unit</summary>
    public float HandScale { get; set; } = 1.4f;

    /// <summary>How far down the sprite the fade starts, from 0 at the top to 1 at the bottom</summary>
    public float FadeStart { get; set; } = 0.4f;

    /// <summary>How close to the bottom of the screen the arm starts fading, in UI units</summary>
    public float BottomFade { get; set; } = 160f;

    /// <summary>
    /// Where the arm swings around, as a fraction of the way down the sprite. It sits on the middle of the arm at that height
    /// </summary>
    public float SwayPivot { get; set; } = 0.25f;

    /// <summary>How far the arm leans per unit of sideways speed, in radians</summary>
    public float SwayPerSpeed { get; set; } = 0.0007f;

    /// <summary>The furthest the arm leans either way, in radians</summary>
    public float MaxSway { get; set; } = 0.35f;

    /// <summary>How stiff the sway is, higher swings back faster</summary>
    public float SwayStiffness { get; set; } = 38f;

    /// <summary>How quickly the sway settles, lower overshoots and swings more. 1 settles without swinging past upright</summary>
    public float SwayDamping { get; set; } = 0.45f;

    /// <summary>Whether the hand closes into a fist while the mouse is held, minigames that rub or press with the palm turn it off</summary>
    public bool FistOnPress { get; set; } = true;

    public Color IdleColor { get; set; } = Color.White;
    public Color PainColor { get; set; } = Color.FromHex("#ff0c0c");

    /// <summary>How far toward the pain color the arm goes at full pain</summary>
    public float PainTint { get; set; } = 0.6f;

    public MinigameHand()
    {
        IoCManager.InjectDependencies(this);
        MouseFilter = MouseFilterMode.Ignore;
    }

    /// <summary>Moves the palm to a point in this control, in UI units, and moves the sway along</summary>
    public void Update(Vector2 palm, bool pressing, float pain, float deltaSeconds)
    {
        _pressing = pressing;
        _pain = Math.Clamp(pain, 0f, 1f);
        _palm = palm;

        if (!_hasPalm)
        {
            _lastPalm = palm;
            _hasPalm = true;
        }

        if (deltaSeconds <= 0f)
            return;

        _time += deltaSeconds;

        var speed = (palm - _lastPalm) / deltaSeconds;
        _lastPalm = palm;

        // Moving right leans the arm so its end trails to the left, like it hangs off the hand
        // Held down, the arm is steady. The sway drops out quickly and the speed is forgotten, so letting go does not jolt it
        if (pressing)
        {
            _sway *= MathF.Exp(-30f * deltaSeconds);
            _swayVelocity = 0f;
            _speed = Vector2.Zero;
            return;
        }

        // The speed is smoothed so the shake does not make the arm flicker
        _speed += (speed - _speed) * (1f - MathF.Exp(-10f * deltaSeconds));

        // The hand trails behind the way it moves, so moving left tips it right around the pivot.
        // tanh eases into the limit instead of stopping dead against it
        var target = -MaxSway * MathF.Tanh(_speed.X * SwayPerSpeed / MathF.Max(0.001f, MaxSway));
        var damping = 2f * SwayDamping * MathF.Sqrt(SwayStiffness);
        var steps = Math.Max(1, (int) MathF.Ceiling(deltaSeconds / 0.008f));
        var step = deltaSeconds / steps;
        for (var i = 0; i < steps; i++)
        {
            _swayVelocity += ((target - _sway) * SwayStiffness - _swayVelocity * damping) * step;
            _sway += _swayVelocity * step;
        }
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (!_hasPalm)
            return;

        EnsureTextures();

        var fist = _pressing && FistOnPress;
        var texture = fist ? _fist : _open;
        if (texture == null)
            return;

        var pivot = fist ? _fistPalm : _openPalm;
        var size = (Vector2) texture.Size;
        var swayPivot = new Vector2(fist ? _fistSwayX : _openSwayX, Math.Clamp(SwayPivot, 0f, 1f) * size.Y);
        var scale = HandScale * UIScale;
        var palm = _palm * UIScale;
        var bottom = PixelHeight;
        var bottomFade = MathF.Max(1f, BottomFade * UIScale);

        // a little idle drift so a still hand is not frozen
        var angle = _sway + MathF.Sin(_time * 1.3f) * 0.012f;
        var (sin, cos) = MathF.SinCos(angle);

        var tint = Color.InterpolateBetween(IdleColor, PainColor, _pain * PainTint) * ActualModulateSelf;
        var linear = Color.FromSrgb(tint);

        // The palm is on the hand position when the arm is straight, and the arm swings around the sway pivot below it
        var swayAt = palm + (swayPivot - pivot) * scale;

        Vector2 Place(float x, float y)
        {
            var local = (new Vector2(x, y) - swayPivot) * scale;
            return swayAt + new Vector2(local.X * cos - local.Y * sin, local.X * sin + local.Y * cos);
        }

        float Alpha(float v, Vector2 at)
        {
            var t = Math.Clamp((v - FadeStart) / MathF.Max(0.001f, 1f - FadeStart), 0f, 1f);
            var alongArm = 1f - t * t * (3f - 2f * t);
            var toBottom = Math.Clamp((bottom - at.Y) / bottomFade, 0f, 1f);
            return MaxOpacity * tint.A * alongArm * toBottom;
        }

        DrawVertexUV2DColor Vertex(float u, float v)
        {
            var at = Place(u * size.X, v * size.Y);
            // Texture coordinates run from the bottom of the image up, so v is flipped to keep the hand at the top
            return new DrawVertexUV2DColor(at, new Vector2(u, 1f - v), linear.WithAlpha(Alpha(v, at)));
        }

        for (var i = 0; i < Strips; i++)
        {
            var v0 = i / (float) Strips;
            var v1 = (i + 1) / (float) Strips;
            var topLeft = Vertex(0f, v0);
            var topRight = Vertex(1f, v0);
            var bottomLeft = Vertex(0f, v1);
            var bottomRight = Vertex(1f, v1);

            var j = i * 6;
            _verts[j] = topLeft;
            _verts[j + 1] = topRight;
            _verts[j + 2] = bottomRight;
            _verts[j + 3] = topLeft;
            _verts[j + 4] = bottomRight;
            _verts[j + 5] = bottomLeft;
        }

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, texture, _verts);
    }

    /// <summary>Picks the arm sprites of whoever is playing, the first time the hand is drawn</summary>
    private void EnsureTextures()
    {
        if (_open != null)
            return;

        var prefix = "human";
        if (_entMan.TryGetComponent<HumanoidProfileComponent>(_player.LocalEntity, out var profile)
            && SpeciesSprites.TryGetValue(profile.Species, out var speciesPrefix))
        {
            prefix = speciesPrefix;
        }

        _open = _cache.GetTexture($"{TexturePath}{prefix}_hand.png");
        _fist = _cache.GetTexture($"{TexturePath}{prefix}_fist.png");
        _openPalm = Palms[$"{prefix}_hand"];
        _fistPalm = Palms[$"{prefix}_fist"];
        _openSwayX = FindArmMiddle($"{TexturePath}{prefix}_hand.png", _openPalm.X);
        _fistSwayX = FindArmMiddle($"{TexturePath}{prefix}_fist.png", _fistPalm.X);
    }

    /// <summary>The middle of the arm across the row at the sway pivot, so the pivot sits on the arm whatever the sprite</summary>
    private float FindArmMiddle(string path, float fallback)
    {
        if (!_cache.TryContentFileRead(new ResPath(path), out var stream))
            return fallback;

        using (stream)
        {
            using var image = Image.Load<Rgba32>(stream);
            var y = Math.Clamp((int) (Math.Clamp(SwayPivot, 0f, 1f) * image.Height), 0, image.Height - 1);
            // The pixel indexer is not allowed in content, so the row is read out of the pixel span
            var row = image.GetPixelSpan().Slice(y * image.Width, image.Width);
            var left = -1;
            var right = -1;
            for (var x = 0; x < row.Length; x++)
            {
                if (row[x].A == 0)
                    continue;

                if (left < 0)
                    left = x;
                right = x;
            }

            return left < 0 ? fallback : (left + right) / 2f;
        }
    }
}
