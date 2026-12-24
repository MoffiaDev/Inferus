using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Funkystation.Explosion;

/// <summary>
/// Renders shockwave distortions triggered directly by gameplay code instead of by
/// server entities, so effects like the shadekin phase can be shown the instant the
/// player acts (client prediction) rather than waiting for a spawned entity to sync.
/// </summary>
public sealed partial class ExplosionShockWaveOverlay : Overlay
{
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly ProtoId<ShaderPrototype> ShockWaveShaderId = "ShockWave";

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;

    private readonly ShaderInstance _shader;

    public const int MaxCount = 10;

    /// <summary>How long a single shockwave takes to expand and fade out.</summary>
    public const float WaveLifetime = 0.6f;

    private readonly List<(Vector2 Position, MapId MapId, TimeSpan Spawned)> _waves = new();

    private readonly Vector2[] _positions = new Vector2[MaxCount];
    private readonly float[] _progress = new float[MaxCount];
    private int _count;

    public ExplosionShockWaveOverlay()
    {
        IoCManager.InjectDependencies(this);
        _shader = _prototypeManager.Index(ShockWaveShaderId).Instance().Duplicate();
    }

    /// <summary>
    /// Starts a shockwave at the given world position. It expands and fades over
    /// <see cref="WaveLifetime"/> seconds.
    /// </summary>
    public void AddWave(Vector2 worldPosition, MapId mapId)
    {
        if (_waves.Count >= MaxCount)
            _waves.RemoveAt(0); // evict the oldest wave to make room

        _waves.Add((worldPosition, mapId, _timing.CurTime));
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (args.Viewport.Eye == null)
            return false;

        _count = 0;

        for (var i = _waves.Count - 1; i >= 0; i--)
        {
            var wave = _waves[i];
            var age = _timing.CurTime - wave.Spawned;

            if (age.TotalSeconds >= WaveLifetime)
            {
                _waves.RemoveAt(i);
                continue;
            }

            if (wave.MapId != args.MapId || _count == MaxCount)
                continue;

            var screenPos = args.Viewport.WorldToLocal(wave.Position);
            screenPos.Y = 1 - (screenPos.Y / args.Viewport.Size.Y);
            screenPos.X /= args.Viewport.Size.X;

            _positions[_count] = screenPos;
            _progress[_count] = (float)(age.TotalSeconds / WaveLifetime);
            _count++;
        }

        return _count > 0;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null || args.Viewport.Eye == null)
            return;

        _shader.SetParameter("count", _count);
        _shader.SetParameter("position", _positions);
        _shader.SetParameter("progress", _progress);
        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);

        var worldHandle = args.WorldHandle;
        worldHandle.UseShader(_shader);
        worldHandle.DrawRect(args.WorldBounds, Color.White);
        worldHandle.UseShader(null);
    }
}