using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Robust.Shared.Network;

namespace Content.Server.Database;

// Inferus: data access for the per-character economy balances (credits).
public abstract partial class ServerDbBase
{
    public async Task<int?> GetCharacterProfileIdAsync(NetUserId userId, int slot, CancellationToken cancel = default)
    {
        await using var db = await GetDb(cancel);

        return await db.DbContext.Profile
            .Where(p => p.Slot == slot)
            .Where(p => p.Preference!.UserId == userId.UserId)
            .Select(p => (int?)p.Id)
            .FirstOrDefaultAsync(cancel);
    }

    public async Task<int?> GetCharacterBalanceAsync(int profileId, CancellationToken cancel = default)
    {
        await using var db = await GetDb(cancel);

        return await db.DbContext.InferusCharacterBalance
            .Where(b => b.ProfileId == profileId)
            .Select(b => (int?)b.Balance)
            .FirstOrDefaultAsync(cancel);
    }

    public async Task SetCharacterBalanceAsync(int profileId, int balance, CancellationToken cancel = default)
    {
        await using var db = await GetDb(cancel);

        var row = await db.DbContext.InferusCharacterBalance
            .SingleOrDefaultAsync(b => b.ProfileId == profileId, cancel);

        if (row == null)
        {
            // The character may have been deleted in the meantime; the FK just refuses the insert
            // and the balance dies with the character, which is the intended behavior.
            db.DbContext.InferusCharacterBalance.Add(new InferusEconomyModel.InferusCharacterBalance
            {
                ProfileId = profileId,
                Balance = balance
            });
        }
        else
        {
            row.Balance = balance;
        }

        try
        {
            await db.DbContext.SaveChangesAsync(cancel);
        }
        catch (DbUpdateException)
        {
            // Character deleted concurrently: drop the balance instead of crashing the server.
        }
    }
}

// Inferus: facade methods on ServerDbManager for the per-character economy balances.
public sealed partial class ServerDbManager
{
    public Task<int?> GetCharacterProfileIdAsync(NetUserId userId, int slot, CancellationToken cancel = default)
    {
        DbReadOpsMetric.Inc();
        return RunDbCommand(() => _db.GetCharacterProfileIdAsync(userId, slot, cancel));
    }

    public Task<int?> GetCharacterBalanceAsync(int profileId, CancellationToken cancel = default)
    {
        DbReadOpsMetric.Inc();
        return RunDbCommand(() => _db.GetCharacterBalanceAsync(profileId, cancel));
    }

    public Task SetCharacterBalanceAsync(int profileId, int balance, CancellationToken cancel = default)
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.SetCharacterBalanceAsync(profileId, balance, cancel));
    }
}