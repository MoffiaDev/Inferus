using Content.Client._Funkystation.Explosion;
using Content.Client._Starlight.Overlay;
using Content.Shared._Starlight.NullSpace;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client._Starlight.NullSpace;

public sealed partial class NullSpaceSystem : SharedNullSpaceSystem
{
    [Dependency] private IOverlayManager _overlayMan = default!;
    [Dependency] private IPlayerManager _playerMan = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private NullSpaceOverlay _overlay = default!;

    private static readonly ProtoId<ShaderPrototype> NullSpaceShader = "NullSpaceShader";
    private static readonly ProtoId<ShaderPrototype> PhaseShader = "ShadekinPhaseShader";

    // Stable post-shader id so we only ever add/remove our own entry.
    private const string PhasePostShaderId = "shadekin-phase-afterimage";

    // A duplicate of the phasing entity, left behind for a moment; it renders as an inverted
    // copy of the sprite that breaks into chunks which fall and fade away.
    private static readonly EntProtoId AfterimagePrototype = "ShadekinPhaseAfterimage";
    private static readonly TimeSpan AfterimageLifetime = TimeSpan.FromSeconds(0.5);

    // Original sprite draw depths of phased entities, restored when they phase back in.
    private readonly Dictionary<EntityUid, int> _originalDrawDepths = new();

    // Afterimages awaiting deletion, each with its own dissolve shader instance.
    private readonly List<(EntityUid Uid, ShaderInstance Shader, TimeSpan Expiry)> _afterimages = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NullSpaceComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<NullSpaceComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<NullSpaceComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<NullSpaceComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<NullSpaceComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);

        _overlay = new(_prototypeManager.Index(NullSpaceShader));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        for (var i = _afterimages.Count - 1; i >= 0; i--)
        {
            var (uid, shader, expiry) = _afterimages[i];

            if (_timing.CurTime < expiry)
            {
                // Drive the dissolve: 0 when the afterimage spawns, 1 when it expires.
                var remaining = (float)((expiry - _timing.CurTime).TotalSeconds / AfterimageLifetime.TotalSeconds);
                shader.SetParameter("dissolve", Math.Clamp(1f - remaining, 0f, 1f));
                continue;
            }

            if (!TerminatingOrDeleted(uid))
                Del(uid);

            shader.Dispose();
            _afterimages.RemoveAt(i);
        }
    }

    private void OnInit(EntityUid uid, NullSpaceComponent component, ComponentInit args)
    {
        if (uid != _playerMan.LocalSession?.AttachedEntity)
            return;

        _overlayMan.AddOverlay(_overlay);
    }

    private void OnStartup(EntityUid uid, NullSpaceComponent component, ComponentStartup args)
    {
        // Phased entities render above walls and other occluders.
        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;

        if (!_originalDrawDepths.ContainsKey(uid))
            _originalDrawDepths[uid] = sprite.DrawDepth;

        _sprite.SetDrawDepth((uid, sprite), (int)DrawDepth.Ghosts);

        SpawnAfterimage(uid);
        TriggerShockwave(uid);
    }

    private void OnShutdown(EntityUid uid, NullSpaceComponent component, ComponentShutdown args)
    {
        if (uid == _playerMan.LocalSession?.AttachedEntity)
            _overlayMan.RemoveOverlay(_overlay);

        if (_originalDrawDepths.TryGetValue(uid, out var drawDepth) && TryComp<SpriteComponent>(uid, out var sprite))
        {
            _sprite.SetDrawDepth((uid, sprite), drawDepth);
            _originalDrawDepths.Remove(uid);
        }

        SpawnAfterimage(uid);
        TriggerShockwave(uid);
    }

    /// <summary>
    /// Triggers a client-side shockwave at the entity's position when it phases in or out.
    /// </summary>
    private void TriggerShockwave(EntityUid uid)
    {
        var overlay = _overlayMan.GetOverlay<ExplosionShockWaveOverlay>();
        overlay.AddWave(_transform.GetWorldPosition(uid), Transform(uid).MapID);
    }

    private void OnPlayerAttached(EntityUid uid, NullSpaceComponent component, LocalPlayerAttachedEvent args)
    {
        _overlayMan.AddOverlay(_overlay);
    }

    private void OnPlayerDetached(EntityUid uid, NullSpaceComponent component, LocalPlayerDetachedEvent args)
    {
        _overlayMan.RemoveOverlay(_overlay);
    }

    /// <summary>
    /// Leaves behind a shader-treated duplicate of the entity as it phases in or out of nullspace.
    /// The duplicate inverts the sprite's colors, then breaks into chunks that fall and fade
    /// away over <see cref="AfterimageLifetime"/>.
    /// </summary>
    private void SpawnAfterimage(EntityUid uid)
    {
        if (!TryComp<SpriteComponent>(uid, out var sourceSprite))
            return;

        // Spawn at the entity's exact position; entity coordinates keep subtile precision,
        // so the afterimage sits on the character rather than snapping to a tile.
        var afterimage = Spawn(AfterimagePrototype, Transform(uid).Coordinates);
        if (!TryComp<SpriteComponent>(afterimage, out var afterSprite))
        {
            Del(afterimage);
            return;
        }

        // Duplicate the entity's own sprite onto the afterimage.
        _sprite.CopySprite((uid, sourceSprite), (afterimage, afterSprite));

        // CopySprite only duplicates the sprite component, and sprite direction is derived from
        // the transform's rotation when rendering, so face the same way as the source entity.
        _transform.SetLocalRotationNoLerp(afterimage, Transform(uid).LocalRotation);

        // The copy inherits the source's post-shaders (e.g. the stealth cloak); the afterimage is
        // a transient effect and should only render through its own dissolve shader.
        _sprite.ClearPostShaders((afterimage, afterSprite));

        // Render the duplicate through the phase dissolve shader. Each afterimage gets its own
        // shader instance so several can dissolve on independent schedules.
        var shader = _prototypeManager.Index(PhaseShader).Instance().Duplicate();
        shader.SetParameter("dissolve", 0f);
        _sprite.SetPostShader((afterimage, afterSprite), new SpriteComponent.PostShaderArgs(PhasePostShaderId, shader)
        {
            GetScreenTexture = false,
            RaiseShaderEvent = false,
        });

        // CopySprite overwrites the draw depth with the source's; effects belong in the effect layer.
        _sprite.SetDrawDepth((afterimage, afterSprite), (int)DrawDepth.Effects);

        _afterimages.Add((afterimage, shader, _timing.CurTime + AfterimageLifetime));
    }
}
