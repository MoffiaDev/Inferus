using Content.Shared._Inferus.Sawians.Chip;
using Content.Shared.Mindshield.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Inferus.Sawians.Chip;

/// <summary>
/// Draws mindshielded people as static for the local player while their sawian chip is working
/// </summary>
public sealed partial class SawianChipSystem : SharedSawianChipSystem
{
    private const string PostShaderId = "sawian-chip-static";
    private const string StrengthParam = "strength";

    private const float FadeTime = 0.5f;

    private static readonly ProtoId<ShaderPrototype> Shader = "InferusSawianChipStatic";

    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private const bool DebugForceFull = false;

    [Dependency] private IGameTiming _timing = default!;
    private TimeSpan _nextDebugLog;

    private ShaderInstance _shader = default!;
    private readonly Dictionary<EntityUid, (ShaderInstance Shader, float Strength)> _fading = new();
    private readonly List<EntityUid> _done = new();

    public override void Initialize()
    {
        base.Initialize();

        _shader = _proto.Index(Shader).Instance();
    }

    public override void Shutdown()
    {
        base.Shutdown();

        ClearAll();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var local = _player.LocalEntity;
        var active = local != null && IsFunctional(local.Value);

        // Start tracking anyone newly mindshielded
        if (active)
        {
            var query = EntityQueryEnumerator<MindShieldStatusComponent, SpriteComponent>(); // Inferus: the person carries MindShieldStatusComponent, the plain one is on the implant
            while (query.MoveNext(out var uid, out _, out var sprite))
            {
                if (uid == local || _fading.ContainsKey(uid) || !IsObscured(uid)) // Inferus
                    continue;

                var shader = _shader.Duplicate();
                _fading[uid] = (shader, DebugForceFull ? 1f : 0f);
                _sprite.SetPostShader((uid, sprite), new SpriteComponent.PostShaderArgs(PostShaderId, shader));
            }
        }

        // Move everyone tracked toward fully obscured, or back to normal if they lost their mindshield
        var step = frameTime / FadeTime;
        _done.Clear();
        foreach (var uid in _fading.Keys)
        {
            if (Deleted(uid))
            {
                _done.Add(uid);
                continue;
            }

            var (shader, strength) = _fading[uid];
            var target = active && IsObscured(uid) ? 1f : 0f; // Inferus
            var next = target > strength
                ? MathF.Min(target, strength + step)
                : MathF.Max(target, strength - step);

            if (next <= 0f && target <= 0f)
            {
                _done.Add(uid);
                continue;
            }

            shader.SetParameter(StrengthParam, next);
            _fading[uid] = (shader, next);
        }

        foreach (var uid in _done)
        {
            Unobscure(uid);
            _fading.Remove(uid);
        }
    }

    private void ClearAll()
    {
        foreach (var uid in _fading.Keys)
        {
            Unobscure(uid);
        }

        _fading.Clear();
    }

    private void Unobscure(EntityUid uid)
    {
        if (!Deleted(uid))
            _sprite.RemovePostShader(uid, PostShaderId);
    }
}
