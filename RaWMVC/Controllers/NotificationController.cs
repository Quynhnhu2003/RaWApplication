using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Services;
using RaWMVC.Seeders.Content;
using RaWMVC.ViewModels;

namespace RaWMVC.Controllers;
[Authorize]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NotificationController(RaWDbContext context, UserManager<RaWMVCUser> users, NotificationService service) : Controller
{
    private IQueryable<Notification> Owned(string id) => context.Notifications.Where(n => n.UserId == id);
    private async Task<NotificationPageViewModel> LoadAsync(string id,string? filter,int page,int size)
    {
        filter = filter?.ToLowerInvariant() ?? "all";
        if (filter is not ("all" or "unread" or "reading" or "social" or "community" or "other")) filter = "all";
        var rows = await Owned(id).AsNoTracking().OrderByDescending(n => n.CreatedDate).ThenByDescending(n => n.NotificationId).ToListAsync();
        var filtered = rows.Where(n => filter == "all" || (filter == "unread" ? !n.IsRead : NotificationContentFactory.GetCategory(NotificationContentFactory.DetectKind(n.Message,n.Username)) == filter)).ToList();
        var model = new NotificationPageViewModel { TotalNotifications = rows.Count, UnreadCount = rows.Count(n => !n.IsRead), TotalFiltered = filtered.Count, Filter = filter, PageSize = size };
        model.CurrentPage = Math.Clamp(page,1,model.TotalPages);
        foreach (var n in filtered.Skip((model.CurrentPage-1)*size).Take(size))
        {
            var kind = NotificationContentFactory.DetectKind(n.Message,n.Username);
            var sender = string.IsNullOrWhiteSpace(n.Username) ? null : await users.FindByNameAsync(n.Username);
            var avatar = sender?.ProfilePicture;
            // Restrict avatar to a local path; do not render arbitrary external URLs.
            if (string.IsNullOrWhiteSpace(avatar) || !avatar.StartsWith('/') || avatar.StartsWith("//") || avatar.Contains('\\')) avatar = "/assets/img/default_avatar.jpg";
            model.Notifications.Add(new NotificationViewModel { NotificationId = n.NotificationId, Username = n.Username, Message = n.Message, CreatedDate = n.CreatedDate, IsRead = n.IsRead, Kind = kind.ToString(), Category = NotificationContentFactory.GetCategory(kind), ProfilePicture = avatar, Link = await service.ResolveLinkAsync(n.Link) });
        }
        return model;
    }
    [HttpGet] public async Task<IActionResult> Index(string? filter = "all",int page = 1)
    { var user = await users.GetUserAsync(User); return user == null ? Challenge() : View(await LoadAsync(user.Id,filter,page,20)); }
    [HttpGet] public async Task<IActionResult> Recent(string? filter = "all")
    { var user = await users.GetUserAsync(User); if (user == null) return Unauthorized(); var m = await LoadAsync(user.Id,filter,1,8); return Ok(new { success = true, notifications = m.Notifications, unreadCount = m.UnreadCount, totalNotifications = m.TotalNotifications }); }
    [HttpGet] public async Task<IActionResult> UnreadCount()
    { var user = await users.GetUserAsync(User); if (user == null) return Unauthorized(); return Ok(new { success = true, unreadCount = await Owned(user.Id).CountAsync(n => !n.IsRead) }); }
    [HttpPost] public Task<IActionResult> MarkAsRead(Guid notificationId) => ChangeAsync(notificationId,true,false);
    [HttpPost] public Task<IActionResult> MarkAsUnread(Guid notificationId) => ChangeAsync(notificationId,false,false);
    [HttpPost] public Task<IActionResult> Delete(Guid notificationId) => ChangeAsync(notificationId,false,true);
    private async Task<IActionResult> ChangeAsync(Guid id,bool read,bool delete)
    {
        var user = await users.GetUserAsync(User); if (user == null) return Unauthorized();
        if (id == Guid.Empty) return BadRequest(new { success = false, message = "Invalid notification." });
        var query = Owned(user.Id).Where(n => n.NotificationId == id);
        var changed = delete ? await query.ExecuteDeleteAsync() : await query.ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead,read));
        if (changed == 0) return NotFound(new { success = false, message = "Notification not found." });
        return Ok(new { success = true, notificationId = id, isRead = read, unreadCount = await Owned(user.Id).CountAsync(n => !n.IsRead) });
    }
    [HttpPost] public async Task<IActionResult> MarkAllAsRead()
    { var user = await users.GetUserAsync(User); if (user == null) return Unauthorized(); var changed = await Owned(user.Id).Where(n => !n.IsRead).ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead,true)); return Ok(new { success = true, changed, unreadCount = await Owned(user.Id).CountAsync(n => !n.IsRead) }); }
}
