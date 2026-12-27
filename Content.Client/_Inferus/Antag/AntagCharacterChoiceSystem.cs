using System.Linq;
using Content.Client.Lobby;
using Content.Client.Lobby.UI.ProfileEditorControls;
using Content.Shared._Inferus.Antag;
using Content.Shared.Inventory;
using Content.Shared.Gravity;
using Content.Shared.Preferences;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Client._Inferus.Antag;

/// <summary>
/// Client half of the ghost-role antagonist character choice
/// </summary>
public sealed partial class AntagCharacterChoiceSystem : EntitySystem
{
    [Dependency] private IClientPreferencesManager _preferences = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private INetManager _netManager = default!;

    private List<AntagGearEntry> _gear = new();

    private AntagCharacterChoiceWindow? _openChoiceWindow;
    private AntagCharacterChoiceWindow? _openPreviewWindow;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<AntagCharacterChoiceEvent>(OnCharacterChoice);
        SubscribeNetworkEvent<GhostRolePreviewEvent>(OnGhostRolePreview);

        _netManager.Connected += OnNetConnected;
    }

    private void OnNetConnected(object? sender, NetChannelArgs args)
    {
        RaiseNetworkEvent(new AntagCharacterChoiceResendMessage());
    }

    private void OnCharacterChoice(AntagCharacterChoiceEvent args)
    {
        if (_preferences.Preferences is not { } state)
            return;

        var characters = state.Characters
            .OrderBy(pair => pair.Key)
            .Select(pair => new AntagCharacterChoiceWindow.Entry(pair.Key, pair.Value))
            .ToList();

        if (characters.Count == 0)
            return;

        _gear = args.Gear;

        var initial = characters.Any(character => character.Slot == state.SelectedCharacterIndex)
            ? state.SelectedCharacterIndex
            : characters[0].Slot;

        if (_openChoiceWindow is { })
        {
            _openChoiceWindow.Close();
            _openChoiceWindow = null;
        }

        AntagCharacterChoiceWindow window = new();
        _openChoiceWindow = window;
        var joined = false;
        window.Init(
            args.Name,
            args.Description,
            characters,
            initial,
            slot => LoadPreview(slot, window.Preview),
            slot =>
            {
                joined = true;
                RaiseNetworkEvent(new AntagCharacterChoiceMessage(slot));
                window.Close();
            });

        window.OnClose += () =>
        {
            _openChoiceWindow = null;

            if (!joined)
                RaiseNetworkEvent(new AntagCharacterChoiceMessage(initial));
        };

        LoadPreview(initial, window.Preview);
        window.OpenCentered();
    }

    /// <summary>
    /// Fixed-body ghost role (rat king, mouse, ...)
    /// Opens the window without the character list and previews the body the player is about to become
    /// </summary>
    private void OnGhostRolePreview(GhostRolePreviewEvent args)
    {
        if (!_prototypeManager.TryIndex<EntityPrototype>(args.MobPrototype, out _))
            return;

        if (_openPreviewWindow is { })
        {
            _openPreviewWindow.Close();
            _openPreviewWindow = null;
        }

        AntagCharacterChoiceWindow window = new();
        _openPreviewWindow = window;
        window.OnClose += () => _openPreviewWindow = null;
        window.InitPreviewOnly(
            Loc.GetString(args.RoleName),
            Loc.GetString(args.RoleDescription),
            () =>
            {
                RaiseNetworkEvent(new GhostRoleTakeConfirmMessage());
                window.Close();
            });

        var mob = EntityManager.SpawnEntity(args.MobPrototype, MapCoordinates.Nullspace);
        window.ShowPreviewEntity(mob);

        window.OpenCentered();
    }

    /// <summary>
    /// Loads the picked character onto the preview dummy and equips the antag's gear on top of it,
    /// so the player can see what they will look like as the antagonist
    /// </summary>
    private void LoadPreview(int slot, ProfilePreviewSpriteView preview)
    {
        if (_preferences.Preferences is not { } state
            || !state.Characters.TryGetValue(slot, out var profile))
            return;

        preview.LoadPreview(profile, null, false);

        if (!HasComp<GravityAffectedComponent>(preview.PreviewDummy))
            EnsureComp<GravityAffectedComponent>(preview.PreviewDummy).Weightless = false;

        var inventory = EntityManager.System<InventorySystem>();
        foreach (var gear in _gear)
        {
            var item = EntityManager.SpawnEntity(gear.Prototype, MapCoordinates.Nullspace);
            inventory.TryEquip(preview.PreviewDummy, item, gear.Slot, true, true);
        }
    }

}
