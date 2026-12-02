using Content.Shared._Inferus.Sawians.Chip;
using Content.Shared.Mindshield.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Prototypes;

namespace Content.Client._Inferus.Sawians.Chip;

/// <summary>
/// Draws mindshielded people as static for the local player while their sawian chip is working
/// </summary>
public sealed partial class SawianChipSystem : SharedSawianChipSystem
{
    private const string PostShaderId = "sawian-chip-static";
    private static readonly ProtoId<ShaderPrototype> Shader = "InferusSawianChipStatic";

    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private ShaderInstance _shader = default!;
    private readonly HashSet<EntityUid> _obscured = new();
    private readonly HashSet<EntityUid> _seen = new();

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
        if (local == null || !IsFunctional(local.Value))
        {
            ClearAll();
            return;
        }

        _seen.Clear();
        var query = EntityQueryEnumerator<MindShieldComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out _, out var sprite))
        {
            if (uid == local)
                continue;

            _seen.Add(uid);
            if (_obscured.Add(uid))
                _sprite.SetPostShader((uid, sprite), new SpriteComponent.PostShaderArgs(PostShaderId, _shader));
        }

        // Anyone who lost their mindshield, or left view, goes back to normal
        _obscured.RemoveWhere(uid =>
        {
            if (_seen.Contains(uid))
                return false;

            Unobscure(uid);
            return true;
        });
    }

    private void ClearAll()
    {
        foreach (var uid in _obscured)
        {
            Unobscure(uid);
        }

        _obscured.Clear();
    }

    private void Unobscure(EntityUid uid)
    {
        if (!Deleted(uid))
            _sprite.RemovePostShader(uid, PostShaderId);
    }
}
