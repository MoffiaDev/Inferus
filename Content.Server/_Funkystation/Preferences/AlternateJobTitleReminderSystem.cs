// SPDX-FileCopyrightText: 2025 YaraaraY <158123176+YaraaraY@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Chat.Managers;
using Content.Shared._Funkystation.CCVar;
using Content.Shared._Funkystation.Roles;
using Content.Shared.Chat;
using Content.Shared.GameTicking;
using Content.Shared.Roles;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Server._Funkystation.Preferences;

/// <summary>
/// Reminds players that cosmetic job titles do not change the duties of their assigned job.
/// </summary>
public sealed partial class AlternateJobTitleReminderSystem : EntitySystem
{
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IConfigurationManager _configuration = default!;
    [Dependency] private ILocalizationManager _localization = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawn);
    }

    private void OnPlayerSpawn(PlayerSpawnCompleteEvent ev)
    {
        if (!_configuration.GetCVar(AlternateJobTitleCVars.Enabled) || string.IsNullOrEmpty(ev.JobId) ||
            !_prototypes.TryIndex<JobPrototype>(ev.JobId, out var job) ||
            !ev.Profile.JobAlternateTitles.TryGetValue(job.ID, out var titleId) ||
            !job.AlternateTitles.Contains(titleId) ||
            !_prototypes.TryIndex(titleId, out JobAlternateTitlePrototype? title))
            return;

        var message = _localization.GetString("job-alt-title-reminder",
            ("altTitle", title.LocalizedName),
            ("jobName", job.LocalizedName));
        var wrappedMessage = _localization.GetString("chat-manager-server-wrap-message", ("message", message));
        _chat.ChatMessageToOne(ChatChannel.Server, message, wrappedMessage, default, false, ev.Player.Channel);
    }
}
