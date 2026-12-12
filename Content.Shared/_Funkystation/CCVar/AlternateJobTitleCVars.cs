// SPDX-FileCopyrightText: 2025 YaraaraY <158123176+YaraaraY@users.noreply.github.com>
// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Configuration;

namespace Content.Shared._Funkystation.CCVar;

[CVarDefs]
public sealed class AlternateJobTitleCVars
{
    /// <summary>
    /// Enables player-selectable cosmetic job titles.
    /// </summary>
    public static readonly CVarDef<bool> Enabled =
        CVarDef.Create("funkystation.alternate_job_titles.enabled", true, CVar.SERVER | CVar.REPLICATED);
}
