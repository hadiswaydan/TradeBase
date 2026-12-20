using Microsoft.EntityFrameworkCore;
using StockFlow.Identity.Contracts;
using StockFlow.Identity.Infrastructure.Persistence;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Identity.Infrastructure.Contracts;

/// <summary>Identity's answer to "who do I write to about this customer?" Read-only.</summary>
internal sealed class CustomerDirectory(IdentityModuleDbContext db) : ICustomerDirectory
{
    public async Task<CustomerContact?> GetContactAsync(CustomerId customerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(customerId);

        var account = await db.CustomerAccounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == customerId, cancellationToken);
        if (account is null)
        {
            return null;
        }

        var users = await db.Users.AsNoTracking()
            .Where(user => user.CustomerId == customerId)
            .OrderBy(user => user.Email)
            .ToListAsync(cancellationToken);

        var emails = new List<string>();
        foreach (var user in users)
        {
            if (!string.IsNullOrWhiteSpace(user.Email))
            {
                emails.Add(user.Email);
            }
        }

        return new CustomerContact(account.Id.Value, account.CompanyName, emails);
    }
}
