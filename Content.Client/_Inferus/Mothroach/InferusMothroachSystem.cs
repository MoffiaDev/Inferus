using System.Numerics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Utility;

namespace Content.Client._Inferus.Mothroach;

public sealed partial class InferusMothroachSystem : EntitySystem
{
    [Dependency] private InferusMothroachManager _manager = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private IEyeManager _eyes = default!;

    /// <summary>The wait between conversions is randomized within this range, in seconds.</summary>
    private const float MinInterval = 0.025f;
    private const float MaxInterval = 0.25f;

    /// <summary>How close to the camera eye (in tiles) an entity must be to count as "on screen".</summary>
    private const float OnScreenRange = 10f;

    internal static readonly ResPath[] MothroachRsis =
    [
        new("Mobs/Animals/Insects/mothroach/mothroach.rsi"),
        new("_Goobstation/Mobs/Animals/mustard_mothroach.rsi"),
        new("_Goobstation/Mobs/Animals/cecropia_mothroach.rsi"),
        new("_Goobstation/Mobs/Animals/lunar_mothroach.rsi"),
        new("_Goobstation/Mobs/Animals/leopard_mothroach.rsi"),
    ];

    /// <summary>Squeaks and chitters played from each converted object.</summary>
    internal static readonly SoundPathSpecifier[] MothroachSounds =
    [
        new("/Audio/Voice/Moth/moth_squeak.ogg"),
        new("/Audio/Voice/Moth/moth_chitter.ogg"),
        new("/Audio/Voice/Moth/moth_scream.ogg"),
        new("/Audio/_Inferus/Voice/Blips/Moth/speak1.ogg"),
        new("/Audio/_Inferus/Voice/Blips/Moth/speak2.ogg"),
        new("/Audio/_Inferus/Voice/Blips/Moth/speak3.ogg"),
        new("/Audio/_Inferus/Voice/Blips/Moth/speak4.ogg"),
        new("/Audio/_Inferus/Voice/Blips/Moth/speak5.ogg"),
        new("/Audio/_Inferus/Voice/Blips/Moth/speak6.ogg"),
        new("/Audio/_Inferus/Voice/Blips/Moth/speak7.ogg"),
        new("/Audio/_Inferus/Voice/Blips/Moth/speak8.ogg"),
        new("/Audio/_Inferus/Voice/Blips/Moth/speak9.ogg"),
        new("/Audio/_MACRO/Voice/Moth/mothcough.ogg"),
        new("/Audio/_MACRO/Voice/Moth/mothcry.ogg"),
        new("/Audio/_MACRO/Voice/Moth/mothgasp.ogg"),
        new("/Audio/_MACRO/Voice/Moth/mothsigh.ogg"),
        new("/Audio/_MACRO/Voice/Moth/mothyawn.ogg"),
    ];

    private float _timer;
    private float _nextInterval = MinInterval;
    private int _seenGeneration = -1;
    private int _cursor;

    /// <summary>Converted entities, with the roach look to re-apply if a visuals system overrides it.</summary>
    private readonly Dictionary<EntityUid, (ResPath Rsi, Vector2 Scale)> _converted = new();

    private static readonly RSI.StateId MothroachState = new("mothroach");

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_manager.Generation != _seenGeneration)
        {
            _seenGeneration = _manager.Generation;
            _cursor = 0;
            _converted.Clear();
            _timer = MaxInterval; // convert the first one promptly
            _nextInterval = MinInterval + (float)System.Random.Shared.NextDouble() * (MaxInterval - MinInterval);
        }

        // Nothing happens until the runner actually uses /mothroach.
        if (!_manager.IsActive)
            return;

        _timer += frameTime;
        if (_timer < _nextInterval)
            return;

        _timer = 0f;
        _nextInterval = MinInterval + (float)System.Random.Shared.NextDouble() * (MaxInterval - MinInterval);

        // Some visuals systems (IconSmooth, door and machine states, pipe layers) re-set base
        // sprite states; put the roach back on anything that got overridden.
        ReapplyConverted();

        // Convert the next sprite entity that is on the runner's screen, if there is one.
        TryConvertEntity();
    }

    /// <summary>
    /// Converts the next sprite entity that is not converted yet. Entities actually visible in
    /// the camera viewport take priority; ones that are merely in range only convert when
    /// nothing visible is left, so the effect keeps trickling along.
    /// </summary>
    private bool TryConvertEntity()
    {
        var queue = _manager.Queue;
        if (queue.Count == 0)
            return false;

        // The world rectangle the main viewport actually looks at, computed once per tick.
        var viewBounds = _eyes.GetWorldViewbounds();

        for (var pass = 0; pass < 2; pass++)
        {
            for (var i = 0; i < queue.Count; i++)
            {
                var index = (_cursor + i) % queue.Count;
                var uid = queue[index];
                if (_converted.ContainsKey(uid))
                    continue;

                if (pass == 0)
                {
                    if (!IsInView(uid, viewBounds))
                        continue;
                }
                else if (!IsOnScreen(uid))
                    continue;

                _cursor = (index + 1) % queue.Count;
                Convert(uid);
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the entity's position lies inside the world rectangle the viewport looks at.</summary>
    private bool IsInView(EntityUid uid, Box2Rotated viewBounds)
    {
        if (!TryComp<TransformComponent>(uid, out var xform))
            return false;

        return xform.MapID == _eyes.CurrentEye.Position.MapId
            && viewBounds.Contains(_transform.GetWorldPosition(uid));
    }

    private bool IsOnScreen(EntityUid uid)
    {
        if (!TryComp<TransformComponent>(uid, out var xform))
            return false;

        var eye = _eyes.CurrentEye;
        if (eye.Position.MapId != xform.MapID)
            return false;

        var world = _transform.GetWorldPosition(uid);
        var eyeWorld = new Vector2(eye.Position.X, eye.Position.Y);
        return Vector2.DistanceSquared(world, eyeWorld) <= OnScreenRange * OnScreenRange;
    }

    private void Convert(EntityUid uid)
    {
        if (!EntityManager.EntityExists(uid) || !TryComp<SpriteComponent>(uid, out var sprite))
            return;

        // Measure what the entity used to look like so the mothroach scales to it
        var extent = _sprite.GetLocalBounds((uid, sprite)).Size;
        var compScale = sprite.Scale;
        var scaleX = Math.Abs(compScale.X) > 0.01f ? extent.X / Math.Abs(compScale.X) : extent.X;
        var scaleY = Math.Abs(compScale.Y) > 0.01f ? extent.Y / Math.Abs(compScale.Y) : extent.Y;
        if (scaleX < 0.05f) scaleX = scaleY;
        if (scaleY < 0.05f) scaleY = scaleX;
        if (scaleX < 0.05f) scaleX = scaleY = 1f;

        var rsi = MothroachRsis[System.Random.Shared.Next(MothroachRsis.Length)];
        var scale = new Vector2(scaleX, scaleY);

        // Hide the entity's own layers instead of touching them: their RSIs, states, and layer
        // map keys all stay valid, so visuals systems (IconSmooth, VisualBodySystem, doors,
        // machines, pipe layers) can keep writing to them without errors or flicker.
        var layerCount = 0;
        foreach (var _ in sprite.AllLayers)
            layerCount++;
        for (var i = 0; i < layerCount; i++)
            _sprite.LayerSetVisible((uid, sprite), i, false);

        // The roach goes on a fresh keyless layer on top; nothing addresses it by key, so no
        // system can overwrite or hide it by accident.
        var roachIndex = _sprite.AddLayer((uid, sprite), new SpriteSpecifier.Rsi(rsi, "mothroach"));
        _sprite.LayerSetScale((uid, sprite), roachIndex, scale);

        // The roach icons are 4-directional and cardinal snapping asserts on those, so make sure
        // neither the sprite nor the roach layer snaps.
        _sprite.SetSnapCardinals((uid, sprite), false);
        _sprite.LayerSetRenderingStrategy((uid, sprite), roachIndex, LayerRenderingStrategy.Default);

        _converted[uid] = (rsi, scale);

        // Squeak or chitter from where the object was
        var sound = MothroachSounds[System.Random.Shared.Next(MothroachSounds.Length)];
        var pitch = 0.9f + (float)System.Random.Shared.NextDouble() * 0.3f;
        _audio.PlayPredicted(sound, uid, null, new AudioParams().WithPitchScale(pitch));
    }

    /// <summary>
    /// Keeps converted entities roach-shaped: re-hides layers a clothing or body visuals system
    /// may have re-shown, re-adds the roach layer if something removed it, and re-asserts the
    /// no-snap rendering the 4-directional roach icons need.
    /// </summary>
    private void ReapplyConverted()
    {
        List<EntityUid>? dead = null;
        foreach (var (uid, conversion) in _converted)
        {
            if (!EntityManager.EntityExists(uid) || !TryComp<SpriteComponent>(uid, out var sprite))
            {
                (dead ??= []).Add(uid);
                continue;
            }

            // Find the roach layer and hide anything else that popped back.
            var roachIndex = -1;
            var index = 0;
            foreach (var _ in sprite.AllLayers)
            {
                if (_sprite.LayerGetRsiState((uid, sprite), index) == MothroachState)
                    roachIndex = index;
                else
                    _sprite.LayerSetVisible((uid, sprite), index, false);
                index++;
            }

            if (roachIndex == -1)
            {
                // Something removed the roach layer itself; put it back on top.
                roachIndex = _sprite.AddLayer((uid, sprite), new SpriteSpecifier.Rsi(conversion.Rsi, "mothroach"));
                _sprite.LayerSetScale((uid, sprite), roachIndex, conversion.Scale);
            }

            _sprite.LayerSetVisible((uid, sprite), roachIndex, true);

            // Keep the roach un-snapped: pipe and body visuals systems may re-apply their own
            // strategy or snapping later.
            _sprite.SetSnapCardinals((uid, sprite), false);
            _sprite.LayerSetRenderingStrategy((uid, sprite), roachIndex, LayerRenderingStrategy.Default);
        }

        if (dead != null)
            foreach (var uid in dead)
                _converted.Remove(uid);
    }
}
