using Microsoft.EntityFrameworkCore;
using MIS.Application.DTOs.Accounting;
using MIS.Domain.Constants;

namespace MIS.Infrastructure.Services;

public sealed partial class AccountingBookService
{
    public async Task<AccountingProfitLossDto> ProfitLossAsync(DateOnly from, DateOnly to, CancellationToken token)
    {
        EnsureAccess();
        CheckDates(from, to);

        // Claims has no separate approval workflow: PENDING includes unpaid/partially paid
        // registered claims; RECEIVED includes fully paid claims. Explicitly allow only these
        // active states. This is management reporting, independent of journal recognition.
        var claims = await db.FinanceClaims.AsNoTracking()
            .Where(x => x.DeletedAt == null && (x.Status == "PENDING" || x.Status == "RECEIVED")
                && x.ClaimDate >= from && x.ClaimDate <= to)
            .OrderBy(x => x.ClaimDate).ThenBy(x => x.Serial).ThenBy(x => x.Id)
            .Select(x => new AccountingProfitLossTransactionDto(
                x.ClaimDate, x.Serial ?? x.Id.ToString(),
                x.BankName + " · " + x.ClaimType + " · " + x.Month, x.Total))
            .ToListAsync(token);
        IReadOnlyList<AccountingProfitLossCategoryDto> claimCategories = claims.Count == 0
            ? [] : [new("CLAIMS", claims.Sum(x => x.Amount), claims)];
        var expenseCategories = await ExpenseCategoriesAsync(from, to, token);
        var totalClaims = claimCategories.Sum(x => x.Amount);
        var expenses = expenseCategories.Sum(x => x.Amount);
        return new(from, to, totalClaims, expenses, totalClaims - expenses, claimCategories, expenseCategories);
    }

}
