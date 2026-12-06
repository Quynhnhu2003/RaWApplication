using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using RaWMVC.Areas.Identity.Data;
namespace RaWMVC.Areas.Identity.Pages.Account;
[AllowAnonymous]
public class ConfirmEmailModel(UserManager<RaWMVCUser> users) : PageModel
{
    public string StatusMessage { get; private set; } = "Invalid or expired confirmation link.";
    public async Task OnGetAsync(string? userId, string? code)
    {
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(code)) return;
        var user = await users.FindByIdAsync(userId);
        if (user == null) return;
        try { var result = await users.ConfirmEmailAsync(user, Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code))); if (result.Succeeded) StatusMessage = "Email confirmed. You can now sign in."; }
        catch (FormatException) { }
    }
}
