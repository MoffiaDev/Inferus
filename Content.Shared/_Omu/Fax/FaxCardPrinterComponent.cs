// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Prototypes;

namespace Content.Shared._Omu.Fax;

/// <summary>
/// Marks a fax machine that can print a business card as a fax printout.
/// </summary>
[RegisterComponent]
public sealed partial class FaxCardPrinterComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Card;
}
