using Content.Client._Funkystation.VendingMachines.UI;
using Content.Client.VendingMachines;
using Content.Shared.Access.Systems;
using Content.Shared.VendingMachines;
using JetBrains.Annotations;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using System.Linq;
using Content.Shared._Funkystation.VendingMachines;
using Content.Shared.VendingMachines.Components;

namespace Content.Client._Funkystation.VendingMachines;

[UsedImplicitly]
public sealed class VendingMachineKeypadBoundUserInterface(EntityUid owner, Enum uiKey)
    : BoundUserInterface(owner, uiKey), IVendingMachineBoundUi
{
    [ViewVariables]
    private VendingMachineKeypadMenu? _menu;

    [ViewVariables]
    private List<VendingMachineInventoryEntry> _cachedInventory = new();

    // Inferus - economy: the buyer's last known balance, for skipping purchase feedback the
    // server would decline.
    private int _balance;

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindowCenteredLeft<VendingMachineKeypadMenu>();
        _menu.VendingMachineOwner = Owner;
        _menu.User = IoCManager.Resolve<IPlayerManager>().LocalSession?.AttachedEntity;
        _menu.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
        _menu.OnCodeEntered += OnCodeEntered;
        _menu.OnAudioPlayed += OnAudioPlayed;
        Refresh();
        // Inferus - economy: ask the server for the buyer's balance.
        SendPredictedMessage(new VendingMachineRequestBalanceMessage());
    }

    // Inferus - economy: keep the balance on the vending screen up to date.
    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
        if (message is VendingMachineBalanceUpdateMessage balanceMsg)
        {
            _balance = balanceMsg.Balance;
            _menu?.SetBalance(balanceMsg.Balance);
        }
    }

    public void Refresh()
    {
        var enabled = EntMan.TryGetComponent(Owner, out VendingMachineEjectComponent? bendy) && !bendy.Ejecting;

        var system = EntMan.System<VendingMachineSystem>();
        _cachedInventory = system.GetAllInventory(Owner);

        _menu?.Populate(_cachedInventory, enabled);
    }

    public void UpdateAmounts()
    {
        var enabled = EntMan.TryGetComponent(Owner, out VendingMachineEjectComponent? bendy) && !bendy.Ejecting;

        var system = EntMan.System<VendingMachineSystem>();
        _cachedInventory = system.GetAllInventory(Owner);
        _menu?.UpdateAmounts(_cachedInventory, enabled);
    }

    private void OnAudioPlayed(VendingMachineKeypadSound type, float pitch)
    {
        SendMessage(new VendingMachineKeypadAudioMessage(type, pitch));
    }

    private VendingMachineKeypadMenu.VendingMachineCodeOutcome OnCodeEntered(int slotIndex)
    {
        var selectedItem = _cachedInventory.ElementAtOrDefault(slotIndex);

        if (selectedItem == null)
            return VendingMachineKeypadMenu.VendingMachineCodeOutcome.Rejected;

        // check access
        var playerManager = IoCManager.Resolve<IPlayerManager>();
        if (playerManager.LocalSession?.AttachedEntity is { } player)
        {
            var accessSystem = EntMan.System<AccessReaderSystem>();
            if (!accessSystem.IsAllowed(player, Owner))
            {
                return VendingMachineKeypadMenu.VendingMachineCodeOutcome.NoAccess;
            }
        }

        // optimistic; skip the vend animation when the player clearly can't afford the item -
        // the request still goes to the server, which declines it with an insufficient-funds
        // popup instead of vending.
        if (selectedItem.Price <= 0 || _balance >= selectedItem.Price)
            _menu?.PlayVendAnimation(slotIndex);

        SendPredictedMessage(new VendingMachineEjectMessage(selectedItem.Type, selectedItem.ID));
        return VendingMachineKeypadMenu.VendingMachineCodeOutcome.Accepted;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
            return;

        if (_menu == null)
            return;

        _menu.OnCodeEntered -= OnCodeEntered;
        _menu.OnAudioPlayed -= OnAudioPlayed;
        _menu.OnClose -= Close;
        _menu.Close();
    }
}
