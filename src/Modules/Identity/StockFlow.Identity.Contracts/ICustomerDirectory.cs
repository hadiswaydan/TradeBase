using StockFlow.SharedKernel.Ids;

namespace StockFlow.Identity.Contracts;

/// <summary>
/// What other modules may ask Identity about a customer: who to write to. Notifications uses it
/// to email the people of a customer business (N3).
/// </summary>
public interface ICustomerDirectory
{
    /// <summary>The customer's name and its users' email addresses, or null if no such customer exists.</summary>
    Task<CustomerContact?> GetContactAsync(CustomerId customerId, CancellationToken cancellationToken);
}

/// <param name="Emails">Every user of the account, ordered. Today an account has exactly one.</param>
public sealed record CustomerContact(Guid CustomerId, string CompanyName, IReadOnlyList<string> Emails);
