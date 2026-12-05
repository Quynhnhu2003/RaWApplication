using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;

namespace RaWMVC.Seeders;

public static class ReportSeeder
{
    private static readonly Guid ExcludedStoryId = Guid.Parse("E16D5EA6-FE0C-4457-8992-7B956D1EA7B0");
    private static readonly (string Name, int Target, string Description)[] Reasons =
    {
        ("Inappropriate Content", 15, "Demo report: please review whether the content needs a reader advisory."),
        ("Copyright Infringement", 12, "Demo report: please review the attribution and originality of this fictional sample."),
        ("Spam or Misleading Content", 10, "Demo report: please review whether the story description accurately represents its content."),
        ("Harassment", 8, "Demo report: please review the fictional content against community guidelines."),
        ("Other", 5, "Demo report: a reader has requested a general moderation review.")
    };
    private static string Status(Report r) => !r.IsReviewed ? "Pending" : r.IsApproved ? "Approved" : "Rejected";
    private static string Pair(string userId, Guid storyId) => $"{userId.ToLowerInvariant()}|{storyId:D}";
    private static Guid StableId(string pair) => new Guid(SHA256.HashData(Encoding.UTF8.GetBytes("raw-report-v1|" + pair)).AsSpan(0, 16));

    public static async Task SeedAsync(RaWDbContext context, UserManager<RaWMVCUser> userManager, SeedOptions options)
    {
        if (options.ReportCount != 50 || options.HistoryMonths <= 0)
            throw new InvalidOperationException("Report seeding requires target 50 and positive history months.");
        var now = DateTime.Now;
        var start = now.AddMonths(-options.HistoryMonths);
        var random = new Random(options.RandomSeed + 18);
        var users = await userManager.Users.AsNoTracking().ToListAsync();
        if (users.Count != options.UserCount)
            throw new InvalidOperationException("Unexpected user count. Report seeding aborted.");
        var byId = users.ToDictionary(u => u.Id, StringComparer.OrdinalIgnoreCase);
        var admins = (await userManager.GetUsersInRoleAsync(RoleSeeder.AdminRole)).Select(u => u.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var existing = await context.Reports.AsNoTracking().ToListAsync();
        var stories = await context.Stories.AsNoTracking().ToListAsync();
        var storyById = stories.ToDictionary(s => s.StoryId);
        var published = await context.Chapters.AsNoTracking().Where(c => c.IsPublished && !c.IsDraft)
            .GroupBy(c => c.StoryId).Select(g => new { StoryId = g.Key, FirstDate = g.Min(c => c.PublishDate) }).ToListAsync();
        var firstDates = published.ToDictionary(x => x.StoryId, x => x.FirstDate);
        var pairs = existing.Where(r => !string.IsNullOrWhiteSpace(r.UserId)).Select(r => Pair(r.UserId, r.StoryId)).ToHashSet();
        var ids = existing.Select(r => r.ReportId).ToHashSet();
        var statusTargets = new Dictionary<string,int> { ["Pending"] = 25, ["Approved"] = 15, ["Rejected"] = 10 };
        var statusCounts = statusTargets.Keys.ToDictionary(k => k, k => existing.Count(r => Status(r) == k));
        var reasonCounts = Reasons.ToDictionary(r => r.Name, r => existing.Count(e => string.Equals(e.Reason, r.Name, StringComparison.OrdinalIgnoreCase)));
        var candidates = new List<(Story Story, RaWMVCUser Reporter, RaWMVCUser Author, DateTime Earliest, string Key, Guid Id)>();
        foreach (var story in stories.OrderBy(s => s.StoryId))
        {
            if (story.StoryId == ExcludedStoryId || string.IsNullOrWhiteSpace(story.UserId) || !byId.TryGetValue(story.UserId, out var author) || string.IsNullOrWhiteSpace(author.UserName) || author.JoinedDate == default || story.PublishDate == default || !firstDates.TryGetValue(story.StoryId, out var firstDate) || firstDate == default) continue;
            foreach (var reporter in users.OrderBy(u => u.Id, StringComparer.Ordinal))
            {
                if (admins.Contains(reporter.Id) || string.Equals(reporter.Id, author.Id, StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(reporter.UserName) || reporter.JoinedDate == default) continue;
                var earliest = new[] { start, story.PublishDate, firstDate, author.JoinedDate, reporter.JoinedDate }.Max();
                if (earliest > now) continue;
                var key = Pair(reporter.Id, story.StoryId);
                var id = StableId(key);
                if (!pairs.Contains(key) && !ids.Contains(id)) candidates.Add((story, reporter, author, earliest, key, id));
            }
        }
        var needed = Math.Max(0, options.ReportCount - existing.Count);
        if (candidates.Count < needed) throw new InvalidOperationException("Insufficient eligible report candidates.");
        var added = new List<Report>();
        for (int i = 0; i < needed; i++)
        {
            var index = random.Next(candidates.Count);
            var c = candidates[index];
            candidates.RemoveAt(index);
            var status = statusTargets.Keys.OrderByDescending(k => statusTargets[k] - statusCounts[k]).First();
            var reason = Reasons.OrderByDescending(r => r.Target - reasonCounts[r.Name]).First();
            var date = c.Earliest.AddTicks((long)((now - c.Earliest).Ticks * random.NextDouble()));
            added.Add(new Report
            {
                ReportId = c.Id, StoryId = c.Story.StoryId,
                AuthorId = c.Author.Id, AuthorName = c.Author.UserName!,
                UserId = c.Reporter.Id, Username = c.Reporter.UserName!,
                Reason = reason.Name, Description = reason.Description,
                ReportDate = date, IsReviewed = status != "Pending", IsApproved = status == "Approved",
                AdminComments = status == "Pending" ? null : status == "Approved"
                    ? "Demo review: concern accepted for moderation follow-up; no deletion scheduled."
                    : "Demo review: insufficient evidence to support the concern."
            });
            statusCounts[status]++;
            reasonCounts[reason.Name]++;
        }
        if (added.Count > 0)
        {
            context.Reports.AddRange(added);
            await context.SaveChangesAsync();
        }
        var total = await context.Reports.CountAsync();
        if (total != existing.Count + needed) throw new InvalidOperationException("Unexpected report count; transaction aborted.");
        await tx.CommitAsync();
        Console.WriteLine("========================================");
        Console.WriteLine("REPORT SEEDING SUMMARY");
        Console.WriteLine($"Existing reports: {existing.Count:N0}");
        Console.WriteLine($"New reports: {added.Count:N0}");
        Console.WriteLine($"Total reports: {total:N0}");
        foreach (var item in statusCounts) Console.WriteLine($"{item.Key}: {item.Value:N0}");
        foreach (var item in reasonCounts) Console.WriteLine($"{item.Key}: {item.Value:N0}");
        Console.WriteLine("Scheduled deletes and notifications: not created by this seeder.");
        Console.WriteLine("Report seeding completed successfully.");
    }
}
