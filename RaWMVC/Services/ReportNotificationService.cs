using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Seeders.Content;
using System.Security.Cryptography;
using System.Text;
namespace RaWMVC.Services;
public sealed class ReportNotificationService(RaWDbContext db, UserManager<RaWMVCUser> users)
{
    public async Task AddAsync(Report report, RaWMVCUser admin, string recipientId,string message)
    {
        if(string.IsNullOrWhiteSpace(recipientId)||string.Equals(admin.Id,recipientId,StringComparison.OrdinalIgnoreCase)) return;
        var recipient=await users.FindByIdAsync(recipientId); if(recipient==null) return;
        var id=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"raw-report-review-v1|{report.ReportId:D}|{recipient.Id.ToLowerInvariant()}")).AsSpan(0,16));
        if(db.Notifications.Local.Any(n=>n.NotificationId==id)||await db.Notifications.AnyAsync(n=>n.NotificationId==id)) return;
        db.Notifications.Add(new Notification { NotificationId=id, UserId=recipient.Id, Username=admin.UserName??"RaW Admin", Message=NotificationContentFactory.LimitMessage(message), Link=$"/Story/Detail?idStory={report.StoryId:D}", CreatedDate=DateTime.Now, IsRead=false });
    }
}
