#nullable enable
using System.Linq;
using Content.IntegrationTests.Tests.Helpers;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Medical;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Medical;

/// <summary>
/// Tests for defibrilators.
/// </summary>
[TestOf(typeof(DefibrillatorComponent))]
public sealed class DefibrillatorTest : InteractionTest
{
    private sealed class SpeechListenerSystem : TestListenerSystem<EntitySpokeEvent>;

    // We need two hands to use a defbrillator.
    protected override string PlayerPrototype => "MobHuman";

    private static readonly EntProtoId DefibrillatorProtoId = "Defibrillator";
    private static readonly EntProtoId TargetProtoId = "MobHuman";
    private static readonly EntProtoId BedProtoId = "Bed";

    // Inferus - bodies keep their damage in wounds now. SetDamage on the Damageable is thrown away the next time the wound
    // system syncs the total (the first zap), and blunt damage lands on one limb and adds a lot of shock on top (200 blunt measured
    // as 520). Asphyxiation has no wound prototype, so it stays plain body damage and the total is exactly what was applied.
    private static readonly ProtoId<DamageTypePrototype> BodyDamageTypeId = "Asphyxiation";

    /// <summary>
    /// Brings the total damage of the target to the given amount by dealing or healing body damage
    /// </summary>
    private async Task SetTotalDamage(DamageableSystem damageableSystem, FixedPoint2 total)
    {
        await Server.WaitPost(() =>
        {
            var difference = total - damageableSystem.GetTotalDamage(STarget!.Value);
            var damage = new DamageSpecifier(ProtoMan.Index(BodyDamageTypeId), difference);
            damageableSystem.ChangeDamage(STarget.Value, damage, ignoreResistances: true);
        });
        await RunTicks(3);
    }
    // Inferus end

    /// <summary>
    /// Kills a target mob, heals them and then revives them with a defibrillator.
    /// </summary>
    [Test]
    public async Task KillAndReviveTest()
    {
        var damageableSystem = SEntMan.System<DamageableSystem>();
        var mobThresholdsSystem = SEntMan.System<MobThresholdSystem>();

        // Don't let the player and target suffocate.
        await AddAtmosphere();

        await SpawnTarget(TargetProtoId);

        var targetMobState = Comp<MobStateComponent>();

        // Check that the target has no damage and is not crit or dead.
        Assert.Multiple(() =>
        {
            Assert.That(targetMobState.CurrentState, Is.EqualTo(MobState.Alive), "Target mob was not alive when spawned.");
            Assert.That(damageableSystem.GetTotalDamage(STarget!.Value), Is.EqualTo(FixedPoint2.Zero), "Target mob was damaged when spawned.");
        });

        // Get the damage needed to kill or crit the target.
        var critThreshold = mobThresholdsSystem.GetThresholdForState(STarget.Value, MobState.SoftCritical);
        var deathThreshold = mobThresholdsSystem.GetThresholdForState(STarget.Value, MobState.Dead);

        // Inferus - well over the death threshold, so one zap's healing cannot bring the target back under it
        var deathTotal = deathThreshold + 100;

        // Inferus - a revivable amount, in the crit range even after the zap has healed some of it
        var critTotal = (critThreshold + 2 * deathThreshold) / 3;

        // Kill the target by dealing body damage.
        await SetTotalDamage(damageableSystem, deathTotal); // Inferus

        // Check that the target is dead.
        Assert.Multiple(() =>
        {
            Assert.That(targetMobState.CurrentState, Is.EqualTo(MobState.Dead), "Target mob did not die from deadly damage amount.");
            Assert.That(damageableSystem.GetTotalDamage(STarget!.Value), Is.EqualTo(deathTotal), "Target mob had the wrong total damage amount after being killed."); // Inferus
        });

        // Spawn a defib and activate it.
        var defib = await PlaceInHands(DefibrillatorProtoId, enableToggleable: true);
        var cooldown = Comp<DefibrillatorComponent>(defib).ZapDelay;

        // Wait for the cooldown.
        await RunSeconds((float)cooldown.TotalSeconds);

        // ZAP!
        await Interact();

        // Check that the target is still dead since it is over the death threshold.
        Assert.That(targetMobState.CurrentState, Is.EqualTo(MobState.Dead), "Target mob was revived despite being over the death damage threshold.");

        // Set the damage between the crit and death thresholds so that the target can be revived.
        await SetTotalDamage(damageableSystem, critTotal); // Inferus

        // Check that the target is still dead.
        Assert.That(targetMobState.CurrentState, Is.EqualTo(MobState.Dead), "Target mob revived on its own.");

        // ZAP!
        await RunSeconds((float)cooldown.TotalSeconds);
        await Interact();

        // Inferus: the target should be revived into a critical state, softcrit or hardcrit (ported from funky-station/forky-station#325)
        var mobStateSystem = SEntMan.System<MobStateSystem>();
        Assert.Multiple(() =>
        {
            Assert.That(mobStateSystem.IsCritical(STarget.Value, targetMobState), Is.True,
                $"Target mob was not in critical state after being defibrillated. State: {targetMobState.CurrentState}, total damage: {damageableSystem.GetTotalDamage(STarget.Value)}, crit threshold: {critThreshold}, death threshold: {deathThreshold}."); // Inferus - debug info
            Assert.That(mobStateSystem.IsDead(STarget.Value, targetMobState), Is.False, "Target mob was still dead after being defibrillated.");
        });

    }

    /// <summary>
    /// Revives a target mob that is strapped to a bed. The bed gets caught in the zap chain, but the defibrillator
    /// should only report on the patient, not complain that the bed is an inanimate object.
    /// </summary>
    [Test]
    public async Task ReviveBuckledTest()
    {
        var damageableSystem = SEntMan.System<DamageableSystem>();
        var mobThresholdsSystem = SEntMan.System<MobThresholdSystem>();
        var buckleSystem = SEntMan.System<SharedBuckleSystem>();
        var loc = Server.ResolveDependency<ILocalizationManager>();

        // Don't let the player and target suffocate.
        await AddAtmosphere();

        await SpawnTarget(TargetProtoId);
        var bed = ToServer(await Spawn(BedProtoId));

        var targetMobState = Comp<MobStateComponent>();
        var targetBuckle = Comp<BuckleComponent>();

        await Server.WaitPost(() => buckleSystem.TryBuckle(STarget.Value, null, bed));
        await RunTicks(3);
        Assert.That(targetBuckle.BuckledTo, Is.EqualTo(bed), "Target mob was not buckled to the bed.");

        // Kill the target, then bring the damage back down to a revivable level.
        var critThreshold = mobThresholdsSystem.GetThresholdForState(STarget.Value, MobState.SoftCritical);
        var deathThreshold = mobThresholdsSystem.GetThresholdForState(STarget.Value, MobState.Dead);
        var deathTotal = deathThreshold + 100; // Inferus - see KillAndReviveTest
        var critTotal = (critThreshold + 2 * deathThreshold) / 3; // Inferus

        await SetTotalDamage(damageableSystem, deathTotal); // Inferus
        await SetTotalDamage(damageableSystem, critTotal); // Inferus
        Assert.That(targetMobState.CurrentState, Is.EqualTo(MobState.Dead), "Target mob was not dead before being defibrillated.");

        // Spawn a defib, activate it and record everything it says.
        var defib = await PlaceInHands(DefibrillatorProtoId, enableToggleable: true);
        var sDefib = ToServer(defib);
        await Server.WaitPost(() => SEntMan.EnsureComponent<TestListenerComponent>(sDefib));
        var cooldown = Comp<DefibrillatorComponent>(defib).ZapDelay;
        await RunSeconds((float)cooldown.TotalSeconds);

        // ZAP!
        await Interact();

        Assert.That(SEntMan.System<MobStateSystem>().IsCritical(STarget.Value, targetMobState), Is.True,
            $"Buckled target mob was not revived from being defibrillated. State: {targetMobState.CurrentState}, total damage: {damageableSystem.GetTotalDamage(STarget.Value)}, crit threshold: {critThreshold}, death threshold: {deathThreshold}."); // Inferus: softcrit or hardcrit, debug info

        // The dummy has no mind, so the defib complains about that. It must not also complain about the bed.
        var spoken = GetEvents<EntitySpokeEvent>(sDefib).Select(ev => ev.Message).ToList();
        Assert.That(spoken, Is.Not.Empty, "Defibrillator did not report on the patient.");
        Assert.That(spoken, Does.Not.Contain(loc.GetString("defibrillator-not-living")), "Defibrillator reported on the bed instead of the patient.");
    }

    /// <summary>
    /// A glued defibrillator cannot be dropped when its user shocks themself, so it must keep both hands occupied.
    /// </summary>
    [Test]
    public async Task GluedDefibrillatorSelfZapKeepsBothHandsTest()
    {
        await AddAtmosphere();

        var defib = await PlaceInHands(DefibrillatorProtoId, enableToggleable: true);
        var sDefib = ToServer(defib);

        // Applying glue makes the held item unremoveable. Add the resulting component after pickup without depending
        // on the chemistry interaction in this integration test.
        await Server.WaitPost(() =>
        {
            var unremoveable = SEntMan.EnsureComponent<UnremoveableComponent>(sDefib);
            unremoveable.DeleteOnDrop = false;
            SEntMan.Dirty(sDefib, unremoveable);
        });

        var hands = SEntMan.System<SharedHandsSystem>();
        await RunTicks(1);
        Assert.Multiple(() =>
        {
            Assert.That(hands.EnumerateHeld(SPlayer).Count(), Is.EqualTo(2));
            Assert.That(hands.EnumerateHeld(SPlayer).Count(uid => SEntMan.HasComponent<VirtualItemComponent>(uid)), Is.EqualTo(1));
        });

        var cooldown = Comp<DefibrillatorComponent>(defib).ZapDelay;
        await RunSeconds((float) cooldown.TotalSeconds);

        // Shock the user with the defibrillator.
        await Interact(ToServer(Player), ToServer(PlayerCoords));

        Assert.Multiple(() =>
        {
            Assert.That(hands.EnumerateHeld(SPlayer).Count(), Is.EqualTo(2));
            Assert.That(hands.EnumerateHeld(SPlayer).Count(uid => SEntMan.HasComponent<VirtualItemComponent>(uid)), Is.EqualTo(1));
        });
    }
}
