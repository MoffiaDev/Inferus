using Content.Client._Funkystation.Explosion;
using Content.Client._Starlight.Overlay;
using Content.Shared._Starlight.NullSpace;
using System.Numerics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Map;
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
        SubscribeNetworkEvent<NullSpacePhaseEffectEvent>(OnPhaseEffect);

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
    }

    /// <summary>
    /// Triggers a client-side shockwave at the phase position when an entity phases in or out.
    /// </summary>
    private void TriggerShockwave(Vector2 worldPosition, MapId mapId)
    {
        var overlay = _overlayMan.GetOverlay<ExplosionShockWaveOverlay>();
        overlay.AddWave(worldPosition, mapId);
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
    /// Plays the phase effect for a phasee relayed by the server: a shader-treated duplicate of the
    /// phasing entity at its exact position, inverting the sprite's colors and then breaking into
    /// chunks that fall and fade away over <see cref="AfterimageLifetime"/>, plus a shockwave.
    /// The phasee's own sprite is copied when this client has it in view; culled clients duplicate
    /// the phasee's prototype instead, since there is no live sprite to copy.
    /// </summary>
    private void OnPhaseEffect(NullSpacePhaseEffectEvent args)
    {
        // Entity coordinates keep subtile precision, so the effect sits on the character
        // rather than snapping to a tile.
        var coords = new EntityCoordinates(EntityManager.GetEntity(args.CoordinatesParent), args.LocalPosition);

        EntityUid ghost;
        SpriteComponent? ghostSprite;
        if (EntityManager.TryGetEntity(args.Phasee, out var phasee) && phasee is { } phaseeUid && TryComp<SpriteComponent>(phaseeUid, out var sourceSprite))
        {
            ghost = Spawn(AfterimagePrototype, coords);
            if (!TryComp<SpriteComponent>(ghost, out ghostSprite))
            {
                Del(ghost);
                return;
            }

            // Duplicate the phasee's own sprite onto the afterimage.
            _sprite.CopySprite((phaseeUid, sourceSprite), (ghost, ghostSprite));
        }
        else if (args.Prototype is { } prototype && _prototypeManager.HasIndex(new ProtoId<EntityPrototype>(prototype.Id)))
        {
            // The phasee is culled from this client's view (phased entities are invisible to
            // realspace eyes); duplicate its prototype at the phase position instead.
            ghost = Spawn(prototype, coords);
            if (!TryComp<SpriteComponent>(ghost, out ghostSprite))
            {
                Del(ghost);
                return;
            }
        }
        else
            return;

        // Sprite direction is derived from the transform's rotation when rendering, so face the
        // same way as the phasee did.
        _transform.SetLocalRotationNoLerp(ghost, (Angle)args.Rotation);

        // The copy inherits the source's post-shaders (e.g. the stealth cloak); the afterimage is
        // a transient effect and should only render through its own dissolve shader.
        _sprite.ClearPostShaders((ghost, ghostSprite));

        // Render the duplicate through the phase dissolve shader. Each afterimage gets its own
        // shader instance so several can dissolve on independent schedules.
        var shader = _prototypeManager.Index(PhaseShader).Instance().Duplicate();
        shader.SetParameter("dissolve", 0f);
        _sprite.SetPostShader((ghost, ghostSprite), new SpriteComponent.PostShaderArgs(PhasePostShaderId, shader)
        {
            GetScreenTexture = false,
            RaiseShaderEvent = false,
        });

        // Whatever the source's or prototype's draw depth, effects belong in the effect layer.
        _sprite.SetDrawDepth((ghost, ghostSprite), (int)DrawDepth.Effects);

        _afterimages.Add((ghost, shader, _timing.CurTime + AfterimageLifetime));

        TriggerShockwave(args.WorldPosition, _transform.GetMapId(coords));
    }
}
