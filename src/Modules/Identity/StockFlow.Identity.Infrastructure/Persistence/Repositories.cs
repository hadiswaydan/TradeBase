using Microsoft.EntityFrameworkCore;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Domain.Customers;
using StockFlow.Identity.Domain.Employees;
using StockFlow.Identity.Domain.Users;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Identity.Infrastructure.Persistence;

internal sealed class CustomerAccountRepository(IdentityModuleDbContext db) : ICustomerAccountRepository
{
    public Task<CustomerAccount?> GetByIdAsync(CustomerId customerId, CancellationToken cancellationToken) =>
        db.CustomerAccounts.FirstOrDefaultAsync(account => account.Id == customerId, cancellationToken);

    public void Add(CustomerAccount account) => db.CustomerAccounts.Add(account);
}

internal sealed class EmployeeProfileRepository(IdentityModuleDbContext db) : IEmployeeProfileRepository
{
    public Task<EmployeeProfile?> GetByIdAsync(UserId userId, CancellationToken cancellationToken) =>
        db.EmployeeProfiles.FirstOrDefaultAsync(profile => profile.Id == userId, cancellationToken);

    public void Add(EmployeeProfile profile) => db.EmployeeProfiles.Add(profile);
}
