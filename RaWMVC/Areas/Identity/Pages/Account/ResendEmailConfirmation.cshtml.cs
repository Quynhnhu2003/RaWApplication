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
public class ResendEmailConfirmationModel(UserManager<RaWMVCUser> users, IEmailSender sender, ILogger<ResendEmailConfirmationModel> logger) : PageModel
{
    [BindProperty, Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var user = await users.FindByEmailAsync(Email.Trim());
        if (user != null && (!await users.IsEmailConfirmedAsync(user)))
        {
            var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GenerateEmailConfirmationTokenAsync(user)));
            var link = "http://localhost:5080" + Url.Page("/Account/ConfirmEmail", null, new { area = "Identity", userId = user.Id, code }, null);
            try { await sender.SendEmailAsync(Email.Trim(), "RaW - ConfirmEmail", $"<p>RaW account request</p><a href='{HtmlEncoder.Default.Encode(link)}'>Continue</a>"); }
            catch (Exception) { logger.LogWarning("Account email could not be sent."); }
        }
        return RedirectToPage("./RegisterConfirmation");
    }
}
