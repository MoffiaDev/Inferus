using Robust.Shared.GameObjects;
using Robust.Shared.Player;
using Robust.Shared.Serialization;
using Content.Shared.Preferences;

namespace Content.Shared._Inferus.Antag;

/// <summary>
/// Sent to a player who was just assigned a ghost-role antagonist, prompting the client to open
/// the character choice window. Carries the antag's display data so the window can show the role
/// name, description, and a gear preview.
/// </summary>
[Serializable, NetSerializable]
public sealed class AntagCharacterChoiceEvent : EntityEventArgs
{
    public string Name = string.Empty;
    public string Description = string.Empty;
    public List<AntagGearEntry> Gear = new();
}

/// <summary>
/// One piece of the antag's starting gear: the inventory slot and the entity prototype to equip.
/// </summary>
[Serializable, NetSerializable]
public sealed class AntagGearEntry
{
    public string Slot = string.Empty;
    public string Prototype = string.Empty;
}

/// <summary>
/// Player's pick of which character slot their new antagonist body becomes.
/// </summary>
[Serializable, NetSerializable]
public sealed class AntagCharacterChoiceMessage(int characterSlot) : EntityEventArgs
{
    public readonly int CharacterSlot = characterSlot;
}

/// <summary>
/// Raised on a game rule when a ghost-role antagonist assignment is deferred until the player
/// picks which character to become; no body exists yet.
/// </summary>
public sealed class AntagCharacterChoicePromptEvent(ICommonSession session, string specifierId) : EntityEventArgs
{
    public readonly ICommonSession Session = session;
    public readonly string SpecifierId = specifierId;
}

/// <summary>
/// Sent to a ghost who requested a fixed-body ghost role: opens a preview-only window (no character
/// list) so the player can see what they are about to become before taking the role.
/// </summary>
[Serializable, NetSerializable]
public sealed class GhostRolePreviewEvent : EntityEventArgs
{
    public string MobPrototype = string.Empty;
    public string RoleName = string.Empty;
    public string RoleDescription = string.Empty;
}

/// <summary>
/// Player confirmed taking the ghost role shown in the preview window.
/// </summary>
[Serializable, NetSerializable]
public sealed class GhostRoleTakeConfirmMessage : EntityEventArgs
{
}

/// <summary>
/// Sent by the client right after it (re)connects so the server can resend any pending
/// ghost-role prompt or preview the player had open when it dropped.
/// </summary>
[Serializable, NetSerializable]
public sealed class AntagCharacterChoiceResendMessage : EntityEventArgs
{
}

/// <summary>
/// Raised on a game rule once the deferred antagonist body exists with the picked character.
/// Antags whose design masks the player's identity (the Pursuer) rename the body here.
/// </summary>
public sealed class AntagCharacterRenameEvent(ICommonSession session, HumanoidCharacterProfile profile, EntityUid body) : EntityEventArgs
{
    public readonly ICommonSession Session = session;
    public readonly HumanoidCharacterProfile Profile = profile;
    public readonly EntityUid Body = body;
}