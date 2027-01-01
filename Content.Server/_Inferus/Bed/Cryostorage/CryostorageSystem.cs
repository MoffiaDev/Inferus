using Content.Server._Inferus.Economy;

namespace Content.Server.Bed.Cryostorage;

public sealed partial class CryostorageSystem
{
    [Dependency] private CharacterBalanceSystem _characterBalance = default!;

    private void InferusPurgeBankAccountOnCryo(EntityUid mob)
    {
        _characterBalance.RemoveAccountForCryostorage(mob);
    }
}
