using System.Linq;
using Content.Server.Radio;
using Content.Server.Radio.EntitySystems;
using Content.Shared._Starlight.Language;
using Content.Shared._Starlight.Language.Components;
using Content.Shared._Starlight.Language.Events;
using Content.Shared._Starlight.Language.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.Chat;
using Content.Shared.GameTicking;
using Content.Shared.Ghost.Components;
using Content.Shared.Radio;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Language;

public sealed partial class LanguageSystem : SharedLanguageSystem
{
    [Dependency] private RadioSystem _radioSystem = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LanguageSpeakerComponent, MapInitEvent>(OnInitLanguageSpeaker);
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
        SubscribeLocalEvent<UniversalLanguageSpeakerComponent, DetermineEntityLanguagesEvent>(OnDetermineUniversalLanguages);
        SubscribeLocalEvent<GhostComponent, DetermineEntityLanguagesEvent>(OnDetermineGhostLanguages); // Inferus - observers and aghosts are universal
        SubscribeNetworkEvent<LanguagesSetMessage>(OnClientSetLanguage);

        SubscribeLocalEvent<UniversalLanguageSpeakerComponent, MapInitEvent>((uid, _, _) => UpdateEntityLanguages(uid));
        SubscribeLocalEvent<UniversalLanguageSpeakerComponent, ComponentRemove>((uid, _, _) => UpdateEntityLanguages(uid));
    }

    #region event handling

    private void OnInitLanguageSpeaker(Entity<LanguageSpeakerComponent> ent, ref MapInitEvent args)
    {
        UpdateEntityLanguages(ent!);

        if (string.IsNullOrEmpty(ent.Comp.CurrentLanguage))
        {
            ent.Comp.CurrentLanguage = ent.Comp.SpokenLanguages.FirstOrDefault(UniversalPrototype);
            Dirty(ent);
        }
    }

    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        if (CanSpeak(args.Mob, FallbackLanguagePrototype))
            SetLanguage(args.Mob, FallbackLanguagePrototype);
    }

    private void OnDetermineUniversalLanguages(Entity<UniversalLanguageSpeakerComponent> entity, ref DetermineEntityLanguagesEvent ev)
        => ev.SpokenLanguages.Add(UniversalPrototype);

    // Inferus - the universal language is an actual speaker language for ghosts, not just a hearing override.
    private void OnDetermineGhostLanguages(Entity<GhostComponent> ent, ref DetermineEntityLanguagesEvent ev)
        => ev.SpokenLanguages.Add(UniversalPrototype);

    private void OnClientSetLanguage(LanguagesSetMessage message, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { Valid: true } uid)
            return;

        var language = GetLanguagePrototype(message.CurrentLanguage);
        if (language == null || !CanSpeak(uid, language.ID))
            return;

        SetLanguage(uid, language.ID);
    }

    /// <summary>
    /// Used to relay info via Language -> Radio, checks if Language also need to speak, hands, ect...
    /// </summary>
    /// <param name="source"></param>
    /// <param name="message"></param>
    /// <param name="channel"></param>
    /// <param name="language"></param>
    public void SendEntityRadioLanguage(EntityUid source, string message, ProtoId<RadioChannelPrototype> channel, LanguagePrototype language)
    {
        if (!_actionBlocker.CanSpeak(source) || (language.Speech.RequireHands && !_actionBlocker.CanInteract(source, null)))
            return;

        _radioSystem.SendRadioMessage(source, message, channel, source);
    }

    #endregion
}
