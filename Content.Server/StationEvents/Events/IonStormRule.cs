using Content.Server._CD.Traits; // CD - synth trait
using Content.Server._Inferus.StationEvents; // Inferus
using Content.Server.Silicons.Laws;
using Content.Server.StationEvents.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Station.Components;
// CD - start synth trait
using Content.Server.Chat.Managers;
using Content.Server.Electrocution; // DV - added for synth trait
using Content.Shared.Chat;
using Robust.Shared.Player;
using Robust.Shared.Random; // DV - synth trait
using Content.Shared._ES.Sparks; // Delta-V change - added for synth trait (where they get affected by ion storms)
using Timer = Robust.Shared.Timing.Timer; // DV - used for synth trait delayed damage
// CD - end synth trait

namespace Content.Server.StationEvents.Events;

/// <summary>
/// Handler for events that alter the laws of silicon entities (e.g. cyborgs, AI) on the affected station.
/// </summary>
/// <seealso cref="IonStormRuleComponent"/>
public sealed partial class IonStormRule : StationEventSystem<IonStormRuleComponent>
{
    [Dependency] private IonStormSystem _ionStorm = default!;
    [Dependency] private IChatManager _chatManager = default!; // CD - Used for synth trait
    [Dependency] private ElectrocutionSystem _electrocution = default!; // DV - used for synth trait
    [Dependency] private ESSparksSystem _esSparks = default!; // DV - used for synth trait

    protected override void Started(Entity<IonStormRuleComponent, GameRuleComponent> ent, ref GameRuleStartedEvent args)
    {
        base.Started(ent, ref args);

        if (!Station.TryGetRandomStation<StationEventEligibleComponent>(out var chosenStation))
            return;

        // CD - Go through everyone with the SynthComponent and inform them a storm is happening.
        // DV - buuuuuut only if IonStormAffected is present so that not all synthetics are affected by this
        //      but they are still notified about incoming ion storms regardless.
        var comp = ent.Comp1; // Inferus: Started takes the rule entity here
        var synthQuery = EntityQueryEnumerator<SynthComponent>();
        while (synthQuery.MoveNext(out var synth, out var synthComp)) // Inferus: was ent, which is the rule here
        {
            if (!TryComp<ActorComponent>(synth, out var actor))
                continue;

            if (RobustRandom.Prob(synthComp.AlertChance))
            {
                var msg = Loc.GetString("station-event-ion-storm-synth");
                var wrappedMessage = Loc.GetString("chat-manager-server-wrap-message", ("message", msg));
                _chatManager.ChatMessageToOne(ChatChannel.Server, msg, wrappedMessage, default, false, actor.PlayerSession.Channel, colorOverride: Color.Yellow);
            }

            // DV start - super duper fucked up thing for synths
            if (synthComp.IonStormAffected && RobustRandom.Prob(comp.SynthElectrocutionChance))
            {
                var delay = RobustRandom.Next(TimeSpan.FromSeconds(comp.SynthElectrocutionDelayMin), TimeSpan.FromSeconds(comp.SynthElectrocutionDelayMax)); // they'll never know when it'll hit them
                Timer.Spawn(delay, () =>
                {
                    if (Deleted(synth)) // Inferus: the synth may be gone by the time the shock lands
                        return;

                    _electrocution.TryDoElectrocution(synth, null, RobustRandom.Next(comp.SynthElectrocutionDamageMin, comp.SynthElectrocutionDamageMax), TimeSpan.FromSeconds(comp.SynthElectrocutionStunDuration), true, ignoreInsulation: true);
                    _esSparks.DoSparks(synth);
                });
            }
            // DV end
        }
        // CD - End of synth trait

        // Inferus: lets other systems, like sawian chips, react to the storm
        var stormEv = new IonStormStartedEvent(chosenStation.Value.Owner);
        RaiseLocalEvent(ref stormEv);

        var query = EntityQueryEnumerator<SiliconLawBoundComponent, TransformComponent, IonStormTargetComponent>();
        while (query.MoveNext(out var borgUid, out var lawBound, out var xform, out var target))
        {
            // only affect law holders on the station
            if (CompOrNull<StationMemberComponent>(xform.GridUid)?.Station != chosenStation.Value.Owner)
                continue;

            _ionStorm.IonStormTarget((borgUid, lawBound, target));
        }
    }
}
