// SPDX-License-Identifier: MIT

using Robust.Shared.Serialization;

namespace Content.Shared._Omu.ArmWrestling; // Inferus: was Content.Omu.Shared.ArmWrestling

[Serializable, NetSerializable]
public sealed class ArmWrestlingLeaveEvent : EntityEventArgs;
