using Microsoft.AspNetCore.Identity;
using RaWMVC.Areas.Identity.Data;
namespace RaWMVC.Services;
public sealed class RawEmailConfirmation : IUserConfirmation<RaWMVCUser>
{
    public const string ClaimType = "raw:verify-email";
    public async Task<bool> IsConfirmedAsync(UserManager<RaWMVCUser> manager, RaWMVCUser user)
        => await manager.IsEmailConfirmedAsync(user) || !(await manager.GetClaimsAsync(user)).Any(c => c.Type == ClaimType);
}
