using TradeBase.Identity.Domain.Customers;
using TradeBase.Identity.Domain.Employees;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Identity.Application.Abstractions;

/// <summary>Loads and stages <see cref="CustomerAccount"/>s. Loaded accounts are tracked: changes made through their methods are saved by the unit of work.</summary>
public interface ICustomerAccountRepository
{
    Task<CustomerAccount?> GetByIdAsync(CustomerId customerId, CancellationToken cancellationToken);

    void Add(CustomerAccount account);
}

public interface IEmployeeProfileRepository
{
    Task<EmployeeProfile?> GetByIdAsync(UserId userId, CancellationToken cancellationToken);

    void Add(EmployeeProfile profile);
}
