using System.Linq;
using Content.Server._Inferus.StationEvents;
using Content.Server.Administration.Logs;
using Content.Shared._Inferus.Implants;
using Content.Shared._Inferus.Sawians.Chip;
using Content.Shared._Shitmed.Surgery.Wounds.Components;
using Content.Shared._Shitmed.Surgery.Wounds.Systems;
using Content.Shared.Body;
using Content.Shared.Database;
using Content.Shared.Explosion.EntitySystems;
using Content.Shared.Implants.Components;
using Content.Shared.Medical.HealthAnalyzer;
using Content.Shared.MedicalScanner;
using Content.Shared.Popups;
using Content.Shared.Revolutionary.Components;
using Content.Shared.Zombies;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Inferus.Sawians.Chip;

/// <summary>
/// Knocks sawian chips offline during ion storms, and detonates them when their owner is converted
/// </summary>
public sealed partial class SawianChipSystem : SharedSawianChipSystem
{
    private static readonly ProtoId<OrganCategoryPrototype> HeadCategory = "Head";

    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private HealthAnalyzerSystem _analyzer = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedExplosionSystem _explosion = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private WoundSystem _wound = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<IonStormStartedEvent>(OnIonStorm);
        SubscribeLocalEvent<ChippedComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ChippedComponent, EntityZombifiedEvent>(OnZombified);
        SubscribeLocalEvent<SawianChipComponent, PermanentImplantDrawAttemptEvent>(OnDrawAttempt);
    }

    private void OnDrawAttempt(Entity<SawianChipComponent> ent, ref PermanentImplantDrawAttemptEvent args)
    {
        // Tampering always sets the chip off, no roll.
        if (TryComp<ChippedComponent>(args.Target, out var chipped))
            TryArm((args.Target, chipped), $"removal attempt by {ToPrettyString(args.User)}", roll: false);
    }

    private void OnStartup(Entity<ChippedComponent> ent, ref ComponentStartup args)
    {
        // Someone who was already a revolutionary when chipped hasn't just been converted.
        ent.Comp.WasRevolutionary = IsConvertedRevolutionary(ent);
    }

    private void OnIonStorm(ref IonStormStartedEvent args)
    {
        var query = EntityQueryEnumerator<ChippedComponent>();
        while (query.MoveNext(out var uid, out var chipped))
        {
            Disrupt((uid, chipped));
        }
    }

    /// <summary>
    /// Knocks the chip offline for a while. An armed chip loses its countdown.
    /// </summary>
    public void Disrupt(Entity<ChippedComponent> ent)
    {
        var duration = _random.Next(ent.Comp.MinDisruption, ent.Comp.MaxDisruption);
        var until = Timing.CurTime + duration;
        if (until > ent.Comp.DisruptedUntil)
            ent.Comp.DisruptedUntil = until;

        ent.Comp.DetonateAt = null;
        Dirty(ent);

        _audio.PlayPvs(ent.Comp.DisruptSound, ent);
        Popup.PopupEntity(Loc.GetString("sawian-chip-disrupted"), ent, ent, PopupType.MediumCaution);

        // Whatever the chip was scanning goes dark with it.
        foreach (var chip in GetChips(ent))
        {
            if (TryComp<HealthAnalyzerComponent>(chip, out var analyzer))
                _analyzer.StopScan((chip, analyzer));

            _ui.CloseUi(chip, HealthAnalyzerUiKey.Key);
        }
    }

    private void OnZombified(Entity<ChippedComponent> ent, ref EntityZombifiedEvent args)
    {
        TryArm(ent, "zombification");
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<ChippedComponent>();
        while (query.MoveNext(out var uid, out var chipped))
        {
            if (chipped.DetonateAt is { } detonateAt && now >= detonateAt)
            {
                chipped.DetonateAt = null;
                Detonate((uid, chipped));
                continue;
            }

            if (now < chipped.NextConversionCheck)
                continue;

            chipped.NextConversionCheck = now + chipped.ConversionCheckInterval;

            // Conversion has no event to hook, so watch for the revolutionary component turning up instead.
            var isRevolutionary = IsConvertedRevolutionary(uid);
            if (isRevolutionary && !chipped.WasRevolutionary)
                TryArm((uid, chipped), "revolutionary conversion");

            chipped.WasRevolutionary = isRevolutionary;
        }
    }

    private bool IsConvertedRevolutionary(EntityUid uid)
    {
        return HasComp<RevolutionaryComponent>(uid) && !HasComp<HeadRevolutionaryComponent>(uid);
    }

    /// <summary>
    /// Rolls whether the chip arms itself, and starts the countdown if it does.
    /// </summary>
    /// <param name="roll">Whether to roll <see cref="ChippedComponent.DetonationChance"/>, or always arm.</param>
    /// <returns>True if the chip armed.</returns>
    public bool TryArm(Entity<ChippedComponent> ent, string reason, bool roll = true)
    {
        if (ent.Comp.DetonateAt != null || !IsFunctional(ent.AsNullable()))
            return false;

        if (roll && !_random.Prob(ent.Comp.DetonationChance))
        {
            Popup.PopupEntity(Loc.GetString("sawian-chip-arm-failed"), ent, ent, PopupType.SmallCaution);
            return false;
        }

        Arm(ent, reason);
        return true;
    }

    /// <summary>
    /// Starts the chip's countdown, no roll.
    /// </summary>
    public void Arm(Entity<ChippedComponent> ent, string reason)
    {
        ent.Comp.DetonateAt = Timing.CurTime + ent.Comp.DetonationDelay;

        _audio.PlayPvs(ent.Comp.ArmSound, ent);
        Popup.PopupEntity(Loc.GetString("sawian-chip-armed"), ent, ent, PopupType.LargeCaution);
        Popup.PopupEntity(Loc.GetString("sawian-chip-armed-others", ("target", ent.Owner)), ent, Filter.PvsExcept(ent), true, PopupType.MediumCaution);

        _adminLog.Add(LogType.Explosion, LogImpact.High, $"{ToPrettyString(ent):player}'s sawian chip armed after {reason}");
    }

    /// <summary>
    /// Blows the chip: the head comes off and the body takes a weak blast.
    /// </summary>
    public void Detonate(Entity<ChippedComponent> ent)
    {
        if (!IsFunctional(ent.AsNullable()))
            return;

        _adminLog.Add(LogType.Explosion, LogImpact.High, $"{ToPrettyString(ent):player}'s sawian chip detonated");

        var chips = GetChips(ent).ToList();

        foreach (var limb in _body.EnumerateOrgans<WoundableComponent>(ent.Owner))
        {
            if (limb.Comp1.Category != HeadCategory)
                continue;

            _wound.TryAmputate(limb.Owner, force: true);
            break;
        }

        _explosion.QueueExplosion(ent,
            ent.Comp.ExplosionType,
            ent.Comp.ExplosionIntensity,
            ent.Comp.ExplosionSlope,
            ent.Comp.ExplosionMaxTileIntensity,
            tileBreakScale: 0f,
            maxTileBreak: 0,
            canCreateVacuum: false,
            user: ent);

        // The chip is spent. Removing the implant takes ChippedComponent with it.
        foreach (var chip in chips)
        {
            QueueDel(chip);
        }
    }

    private IEnumerable<EntityUid> GetChips(EntityUid uid)
    {
        if (!TryComp<ImplantedComponent>(uid, out var implanted))
            yield break;

        foreach (var implant in implanted.ImplantContainer.ContainedEntities)
        {
            if (HasComp<SawianChipComponent>(implant))
                yield return implant;
        }
    }
}
