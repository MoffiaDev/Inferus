// Starlight port (Inferus): new-life hooks for the game ticker. ServerGameTicker.Spawning calls
// StarlightSaveCharacterToUsed right before DoSpawn so the new-life system can mark the spawned
// character's slot used this round and spend a life.
using Content.Server._Starlight.NewLife;
using Content.Shared.Preferences;
using Robust.Shared.Player;

namespace Content.Server.GameTicking;

public sealed partial class ServerGameTicker
{
    [Dependency] private NewLifeSystem _newLifeSystem = default!;

    /// <summary>
    /// Starlight port: marks the spawning character's slot as used this round and spends one of
    /// the player's new lives. Characters that aren't in the player's preferences (randomized
    /// profiles) resolve to slot -1, which still consumes a life, matching Starlight. Uses the
    /// ticker's existing IServerPreferencesManager (_prefsManager) - one DI field per type.
    /// </summary>
    private void StarlightSaveCharacterToUsed(ICommonSession player, HumanoidCharacterProfile character)
    {
        var slot = _prefsManager.GetPreferencesOrNull(player.UserId)?.IndexOfCharacter(character) ?? -1;
        _newLifeSystem.SaveCharacterToUsed(player.UserId, slot);
    }
}
