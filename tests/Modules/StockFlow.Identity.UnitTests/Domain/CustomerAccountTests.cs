using StockFlow.Identity.Domain.Customers;

namespace StockFlow.Identity.UnitTests.Domain;

public sealed class CustomerAccountTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Register_creates_an_active_account_with_a_trimmed_name()
    {
        var account = CustomerAccount.Register("  Acme Ltd  ", Now);

        Assert.Equal("Acme Ltd", account.CompanyName);
        Assert.Equal(CustomerAccountStatus.Active, account.Status);
        Assert.True(account.IsActive);
        Assert.Equal(Now, account.RegisteredAt);
        Assert.Null(account.SuspendedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Register_rejects_a_blank_name(string name) =>
        Assert.ThrowsAny<ArgumentException>(() => CustomerAccount.Register(name, Now));

    [Fact]
    public void Register_rejects_a_name_that_is_too_long() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CustomerAccount.Register(new string('x', CustomerAccount.CompanyNameMaxLength + 1), Now));

    [Fact]
    public void Suspend_twice_keeps_the_first_suspension_time()
    {
        var account = CustomerAccount.Register("Acme", Now);

        account.Suspend(Now.AddHours(1));
        account.Suspend(Now.AddHours(2));

        Assert.False(account.IsActive);
        Assert.Equal(Now.AddHours(1), account.SuspendedAt);
    }

    [Fact]
    public void Reactivate_clears_the_suspension()
    {
        var account = CustomerAccount.Register("Acme", Now);
        account.Suspend(Now);

        account.Reactivate();

        Assert.True(account.IsActive);
        Assert.Null(account.SuspendedAt);
    }

    [Fact]
    public void Rename_trims_and_validates()
    {
        var account = CustomerAccount.Register("Acme", Now);

        account.Rename(" Acme Group ");

        Assert.Equal("Acme Group", account.CompanyName);
        Assert.ThrowsAny<ArgumentException>(() => account.Rename(" "));
    }
}
