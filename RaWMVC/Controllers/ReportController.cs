using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Services;
using System.Data;
namespace RaWMVC.Controllers;
[Authorize, AutoValidateAntiforgeryToken]
public class ReportController(RaWDbContext db, UserManager<RaWMVCUser> users) : Controller
{
    private static readonly string[] Reasons = ["Inappropriate Content", "Copyright Infringement", "Spam or Misleading Content", "Harassment", "Other"];
    [HttpGet]
    public async Task<IActionResult> ReportStory(Guid storyId)
    {
        var story = await db.Stories.AsNoTracking().FirstOrDefaultAsync(s => s.StoryId == storyId);
        if (story == null) return NotFound();
        if (string.Equals(story.UserId, users.GetUserId(User), StringComparison.OrdinalIgnoreCase)) return Forbid();
        return PartialView(new Report { StoryId = storyId, Story = story });
    }
    [HttpPost]
    public async Task<IActionResult> ReportStory(Guid storyId, string? reason, string? description)
    {
        reason = reason?.Trim(); description = description?.Trim();
        if (!ModelState.IsValid || storyId == Guid.Empty || !Reasons.Contains(reason) || description?.Length > 500) return BadRequest("Invalid report.");
        var user = await users.GetUserAsync(User); if (user == null) return Challenge();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var story = await db.Stories.FindAsync(storyId); if (story == null) return NotFound();
        if (string.Equals(story.UserId,user.Id,StringComparison.OrdinalIgnoreCase)) return Forbid();
        if (await db.Reports.AnyAsync(r => r.StoryId == storyId && r.UserId == user.Id)) return Conflict("You have already reported this story.");
        db.Reports.Add(new Report { ReportId = Guid.NewGuid(), StoryId = storyId, AuthorId = story.UserId, AuthorName = story.Username, UserId = user.Id, Username = user.UserName ?? "RaW member", Reason = reason!, Description = description, ReportDate = DateTime.Now });
        await db.SaveChangesAsync(); await tx.CommitAsync();
        TempData["MessageSuccess"] = "Your report has been submitted successfully.";
        return RedirectToAction("Detail", "Story", new { idStory = storyId });
    }
    [HttpGet, Authorize(Roles="Admintrator")]
    public async Task<IActionResult> ManageReports(string? search, string status="pending", int page=1)
    {
        var q = db.Reports.AsNoTracking().Include(r => r.Story).AsQueryable();
        search = search?.Trim(); if (search?.Length > 100) return BadRequest();
        if (!string.IsNullOrEmpty(search)) q=q.Where(r=>r.Story.StoryTitle.Contains(search)||r.Username.Contains(search)||r.Reason.Contains(search));
        q = status switch { "pending"=>q.Where(r=>!r.IsReviewed), "approved"=>q.Where(r=>r.IsReviewed&&r.IsApproved), "rejected"=>q.Where(r=>r.IsReviewed&&!r.IsApproved), _=>q };
        var total=await q.CountAsync(); page=Math.Clamp(page,1,Math.Max(1,(total+19)/20));
        ViewBag.Total=total; ViewBag.Page=page; ViewBag.TotalPages=Math.Max(1,(total+19)/20); ViewBag.Search=search; ViewBag.Status=status;
        return View(await q.OrderByDescending(r=>r.ReportDate).ThenBy(r=>r.ReportId).Skip((page-1)*20).Take(20).ToListAsync());
    }
    [HttpPost, Authorize(Roles="Admintrator")]
    public Task<IActionResult> ApproveReport(Guid reportId,string? adminComments) => Review(reportId,true,adminComments);
    [HttpPost, Authorize(Roles="Admintrator")]
    public Task<IActionResult> RejectReport(Guid reportId,string? adminComments) => Review(reportId,false,adminComments);
    private async Task<IActionResult> Review(Guid id,bool approve,string? comments)
    {
        comments=comments?.Trim(); if (!ModelState.IsValid || id==Guid.Empty || comments?.Length>500) return BadRequest();
        var admin=await users.GetUserAsync(User); if(admin==null) return Challenge();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var report=await db.Reports.Include(r=>r.Story).SingleOrDefaultAsync(r=>r.ReportId==id);
        if(report==null) return NotFound(); if(report.IsReviewed) return Conflict("Report already reviewed.");
        report.IsReviewed=true; report.IsApproved=approve; report.AdminComments=comments;
        var service=new ReportNotificationService(db,users);
        await service.AddAsync(report,admin,report.UserId,$"Your report on '{report.Story.StoryTitle}' was {(approve?"approved":"rejected")}.");
        if(approve) await service.AddAsync(report,admin,report.AuthorId,$"A report on your story '{report.Story.StoryTitle}' was approved. No automatic deletion is scheduled.");
        await db.SaveChangesAsync(); await tx.CommitAsync();
        TempData["Message"]="Report reviewed successfully."; return RedirectToAction(nameof(ManageReports));
    }
}
