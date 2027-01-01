// SPDX-License-Identifier: MIT

using Robust.Shared.Serialization;

namespace Content.Shared._Omu.Billiards; // Inferus: was Content.Omu.Shared.Billiards

[Serializable, NetSerializable]
public enum BilliardsTableLayers : byte
{
    Balls,
}
