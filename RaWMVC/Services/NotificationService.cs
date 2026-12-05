using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Seeders.Content;
using System.Security.Cryptography;
using System.Text;

namespace RaWMVC.Services;

public sealed class NotificationService(RaWDbContext context, UserManager<RaWMVCUser> users)
{
    public async Task AddAsync(NotificationKind kind, Guid eventId, Guid targetId,
        RaWMVCUser sender, string recipientId, DateTime date,
        string? story = null, string? chapter = null, bool oncePerTarget = false)
    {
        if (eventId == Guid.Empty || targetId == Guid.Empty ||
            string.IsNullOrWhiteSpace(recipientId) ||
            string.Equals(sender.Id, recipientId, StringComparison.OrdinalIgnoreCase)) return;
        var recipient = await users.FindByIdAsync(recipientId);
        if (recipient == null) return;
        var name = sender.UserName ?? "A RaW member";
        var link = NotificationContentFactory.CreateLink(kind, targetId);
        var key = $"raw-notification-v1|{kind}|{eventId:D}|{recipient.Id.ToLowerInvariant()}";
        var id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0,16));
        if (context.Notifications.Local.Any(n => n.NotificationId == id) ||
            await context.Notifications.AnyAsync(n => n.NotificationId == id)) return;
        if (oncePerTarget)
        {
            var prior = await context.Notifications.AsNoTracking()
                .Where(n => n.UserId == recipient.Id && n.Username == name && n.Link == link)
                .ToListAsync();
            if (prior.Concat(context.Notifications.Local.Where(n => n.UserId == recipient.Id && n.Username == name && n.Link == link))
                .Any(n => NotificationContentFactory.DetectKind(n.Message,n.Username) == kind)) return;
        }
        context.Notifications.Add(new Notification { NotificationId = id, UserId = recipient.Id,
            Username = name, Message = NotificationContentFactory.CreateMessage(kind,name,story,chapter),
            Link = link, CreatedDate = date, IsRead = false });
    }

    public async Task NotifyFollowersAsync(NotificationKind kind, Guid eventId, Guid targetId,
        RaWMVCUser sender, DateTime date, string? story = null, string? chapter = null)
    {
        if (!Guid.TryParse(sender.Id,out var author)) return;
        var ids = await context.Follows.AsNoTracking().Where(f => f.FolloweeId == author && f.FollowerId != author)
            .Select(f => f.FollowerId).Distinct().ToListAsync();
        foreach (var id in ids) await AddAsync(kind,eventId,targetId,sender,id.ToString("D"),date,story,chapter);
    }

    // Only accept exact known local routes. Never return an untrusted URL.
    public async Task<string?> ResolveLinkAsync(string? link)
    {
        if (string.IsNullOrWhiteSpace(link)) return null;
        var parts = link.Split('?');
        if (parts.Length != 2) return null;
        var query = parts[1].Split('=');
        if (query.Length != 2 || !Guid.TryParse(query[1],out var id) || id == Guid.Empty) return null;
        var path = parts[0].ToLowerInvariant();
        switch (path, query[0].ToLowerInvariant())
        {
            case ("/chapter/detail","idchapter"):
                return await context.Chapters.AnyAsync(c => c.ChapterId == id && c.IsPublished && !c.IsDraft) ? $"/Chapter/Detail?idChapter={id:D}" : null;
            case ("/story/detail","idstory"):
                return await context.Stories.AnyAsync(s => s.StoryId == id) ? $"/Story/Detail?idStory={id:D}" : null;
            case ("/post/detail","idpost"):
                return await context.Posts.AnyAsync(p => p.PostId == id) ? $"/Post/Detail?idPost={id:D}" : null;
            case ("/profile/index","userid"):
                return await users.FindByIdAsync(id.ToString("D")) != null ? $"/Profile/Index?userId={id:D}" : null;
            default: return null;
        }
    }
}
