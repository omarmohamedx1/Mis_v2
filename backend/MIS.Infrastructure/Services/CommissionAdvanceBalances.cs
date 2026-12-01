using MIS.Domain.Entities;
using MIS.Infrastructure.Persistence;

namespace MIS.Infrastructure.Services;

internal static class CommissionAdvanceBalances
{
    // Historical balances follow the actual journal posting/reversal dates.
    internal static IQueryable<CommissionAdvanceUse> Settled(ApplicationDbContext db, DateOnly? asOf = null)
        => db.CommissionAdvanceUses.Where(x => x.Record.JournalId != null && x.Record.PaidOn != null
            && (asOf == null || x.Record.PaidOn <= asOf)
            && db.JournalEntries.Any(j => j.Id == x.Record.JournalId && (j.Status == "POSTED" || j.Status == "REVERSED"))
            && !db.JournalEntries.Any(j => j.ReversalOfJournalId == x.Record.JournalId && (j.Status == "POSTED" || j.Status == "REVERSED") && (asOf == null || j.PostingDate <= asOf)));
}
