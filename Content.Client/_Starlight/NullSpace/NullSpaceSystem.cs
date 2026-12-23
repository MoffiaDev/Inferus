using Content.Client._Starlight.Overlay;
using Content.Shared._Starlight.NullSpace;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Animations;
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
    [Dependency] private AnimationPlayerSystem _animationPlayer = default!;
    [Dependency] private IGameTiming _timing = default!;

    private NullSpaceOverlay _overlay = default!;

    private static readonly ProtoId<ShaderPrototype> NullSpaceShader = "NullSpaceShader";
    private const string PhaseShader = "ShadekinPhaseShader";

    // A duplicate of the phasing entity, left behind for a moment as a shader-treated afterimage.
    private static readonly EntProtoId AfterimagePrototype = "ShadekinPhaseAfterimage";
    private static readonly TimeSpan AfterimageLifetime = TimeSpan.FromSeconds(0.5);

    // Original sprite draw depths of phased entities, restored when they phase back in.
    private readonly Dictionary<EntityUid, int> _originalDrawDepths = new();

    // Afterimages awaiting deletion.
    private readonly List<(EntityUid Uid, TimeSpan Expiry)> _afterimages = new();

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
            if (_timing.CurTime < _afterimages[i].Expiry)
                continue;

            Del(_afterimages[i].Uid);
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
    /// </summary>
    private void SpawnAfterimage(EntityUid uid)
    {
        if (!TryComp<SpriteComponent>(uid, out var sourceSprite))
            return;

        var afterimage = Spawn(AfterimagePrototype, Transform(uid).Coordinates);
        if (!TryComp<SpriteComponent>(afterimage, out var afterSprite))
            return;

        // Duplicate the entity's own sprite onto the afterimage.
        _sprite.CopySprite((uid, sourceSprite), (afterimage, afterSprite));

        // Render it through the phase shader and fade it away.
        for (var i = 0; i < afterSprite.LayerData.Count; i++)
            afterSprite.LayerSetShader(i, PhaseShader);

        var animation = new Animation
        {
            Length = AfterimageLifetime,
            AnimationTracks =
            {
                new AnimationTrackComponentProperty
                {
                    Property = nameof(SpriteComponent.Color),
                    ComponentType = typeof(SpriteComponent),
                    InterpolationMode = AnimationInterpolationMode.Linear,
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(afterSprite.Color, 0f),
                        new AnimationTrackProperty.KeyFrame(afterSprite.Color.WithAlpha(0f),
                            (float)AfterimageLifetime.TotalSeconds, Easings.OutSine),
                    },
                },
            },
        };

        _animationPlayer.Play(afterimage, animation, "phase-afterimage");
        _afterimages.Add((afterimage, _timing.CurTime + AfterimageLifetime));
    }
}