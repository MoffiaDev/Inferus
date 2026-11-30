// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;

namespace Content.Shared._Goobstation.MartialArts.Components;

/// <summary>
/// Inferus - status effect that blurs the affected entity's vision while it is active.
/// Replaces the legacy BlurryVision status effect used by Corporate Judo.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class MartialArtsBlurryVisionStatusEffectComponent : Component
{
    /// <summary>
    /// Amount of blur added to the target's vision.
    /// </summary>
    [DataField]
    public float Magnitude = 4f;
}
