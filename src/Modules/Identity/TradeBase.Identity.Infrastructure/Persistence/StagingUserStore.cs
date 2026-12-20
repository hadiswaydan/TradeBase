using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace TradeBase.Identity.Infrastructure.Persistence;

/// <summary>
/// ASP.NET Core Identity's EF Core user store, changed to <em>stage</em> instead of save (ID5).
/// </summary>
/// <remarks>
/// <para>
/// <b>The problem.</b> Out of the box, every <c>UserManager</c> call saves at once: creating a
/// user is its own transaction. Registration must create the user <em>and</em> the customer
/// account atomically, and every other module commits through the unit of work (F5).
/// </para>
/// <para>
/// <b>The fix, part 1.</b> <see cref="UserStoreBase{TUser, TKey, TUserClaim, TUserLogin, TUserToken}"/>
/// has a switch for this: with <c>AutoSaveChanges = false</c> it only changes the DbContext, and
/// the unit of work saves it with everything else.
/// </para>
/// <para>
/// <b>The fix, part 2.</b> Adding a role to a brand-new user makes <c>UserManager</c> call
/// <see cref="UpdateAsync"/>, which marks the user <em>Modified</em>. For a user that isn't in
/// the database yet, EF would then send an UPDATE for a row that doesn't exist, instead of the
/// INSERT. A user still waiting to be inserted needs no update, so it is left alone.
/// </para>
/// </remarks>
internal sealed class StagingUserStore
    : UserStore<ApplicationUser, IdentityRole<Guid>, IdentityModuleDbContext, Guid>
{
    public StagingUserStore(IdentityModuleDbContext context, IdentityErrorDescriber? describer = null)
        : base(context, describer)
    {
        AutoSaveChanges = false;
    }

    public override Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (Context.Entry(user).State == EntityState.Added)
        {
            return Task.FromResult(IdentityResult.Success);
        }

        return base.UpdateAsync(user, cancellationToken);
    }
}
