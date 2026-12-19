using StockFlow.Identity.Domain.Employees;
using StockFlow.Identity.Domain.Users;

namespace StockFlow.Identity.UnitTests.Domain;

public sealed class EmployeeProfileTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_makes_an_active_profile_with_the_users_id()
    {
        var userId = UserId.New();

        var profile = EmployeeProfile.Create(userId, " Sam Picker ", Now);

        Assert.Equal(userId, profile.Id);
        Assert.Equal("Sam Picker", profile.FullName);
        Assert.True(profile.IsActive);
        Assert.Equal(Now, profile.CreatedAt);
    }

    [Fact]
    public void Deactivate_twice_keeps_the_first_time_and_reactivate_clears_it()
    {
        var profile = EmployeeProfile.Create(UserId.New(), "Sam", Now);

        profile.Deactivate(Now.AddDays(1));
        profile.Deactivate(Now.AddDays(2));
        Assert.False(profile.IsActive);
        Assert.Equal(Now.AddDays(1), profile.DeactivatedAt);

        profile.Reactivate();
        Assert.True(profile.IsActive);
        Assert.Null(profile.DeactivatedAt);
    }

    [Fact]
    public void A_user_id_cannot_be_empty() =>
        Assert.Throws<ArgumentException>(() => new UserId(Guid.Empty));
}
