using Content.Server.Antag;
using Content.Server.GameTicking.Rules.Components;
using Content.Server.Preferences.Managers;
using Content.Shared.Antag;
using Content.Shared.Body;
using Content.Shared.GameTicking.Rules;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Robust.Shared.Prototypes;
using Robust.Shared.Network; // Inferus - deferred ghost-role antagonist character choice
using Content.Shared._Starlight.Character.Info; // Inferus: Starlight character info port

namespace Content.Server.GameTicking.Rules;

public sealed partial class AntagLoadProfileRuleSystem : GameRuleSystem<AntagLoadProfileRuleComponent>
{
    [Dependency] private HumanoidProfileSystem _humanoidProfile = default!;
    [Dependency] private IServerPreferencesManager _prefs = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private SLSharedCharacterInfoSystem _slCharacterInfo = default!; // Inferus: Starlight character info port

    // Inferus - character choice override for deferred ghost-role antagonist spawns
    private readonly Dictionary<NetUserId, HumanoidCharacterProfile> _profileOverrides = new();

    public void SetProfileOverride(NetUserId userId, HumanoidCharacterProfile profile) => _profileOverrides[userId] = profile;

    public void ClearProfileOverride(NetUserId userId) => _profileOverrides.Remove(userId);
    // End Inferus

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AntagLoadProfileRuleComponent, AntagSelectEntityEvent>(OnSelectEntity);
    }

    private void OnSelectEntity(Entity<AntagLoadProfileRuleComponent> ent, ref AntagSelectEntityEvent args)
    {
        if (args.Handled)
            return;

        // Inferus: a deferred character choice overrides the lobby-selected character
        HumanoidCharacterProfile? profile;
        if (args.Session != null && _profileOverrides.TryGetValue(args.Session.UserId, out var overrideProfile))
            profile = overrideProfile;
        else
            profile = args.Session != null
                ? _prefs.GetPreferences(args.Session.UserId).SelectedCharacter as HumanoidCharacterProfile
                : HumanoidCharacterProfile.RandomWithSpecies();
        // End Inferus


        if (profile?.Species is not { } speciesId || !ProtoMan.Resolve(speciesId, out var species))
        {
            species = ProtoMan.Index(HumanoidCharacterProfile.DefaultSpecies);
        }

        if (ent.Comp.SpeciesOverride != null
            && (ent.Comp.SpeciesOverrideBlacklist?.Contains(new ProtoId<SpeciesPrototype>(species.ID)) ?? false))
        {
            species = ProtoMan.Index(ent.Comp.SpeciesOverride.Value);
        }

        args.Entity = Spawn(species.Prototype, args.Coords);
        if (profile?.WithSpecies(species.ID) is { } humanoidProfile)
        {
            _visualBody.ApplyProfileTo(args.Entity.Value, humanoidProfile);
            _humanoidProfile.ApplyProfileTo(args.Entity.Value, humanoidProfile);
            _slCharacterInfo.ApplyCharacterInfo(args.Entity.Value, humanoidProfile); // Inferus: Starlight character info port
        }
    }
}
