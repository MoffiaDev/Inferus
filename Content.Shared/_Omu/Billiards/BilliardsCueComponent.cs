// SPDX-License-Identifier: MIT

using Robust.Shared.GameStates;

namespace Content.Shared._Omu.Billiards; // Inferus: was Content.Omu.Shared.Billiards

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BilliardsCueComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool DrawStick;

    [DataField, AutoNetworkedField]
    public Angle Tip;
}
