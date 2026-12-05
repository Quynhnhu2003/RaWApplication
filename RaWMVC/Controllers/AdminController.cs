using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.ViewModels;
namespace RaWMVC.Controllers;
[Authorize(Roles="Admintrator"), AutoValidateAntiforgeryToken, ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AdminController(RaWDbContext db, UserManager<RaWMVCUser> users):Controller
{
 [HttpGet] public async Task<IActionResult> Index()
 {
  var start=new DateTime(DateTime.Now.Year,DateTime.Now.Month,1).AddMonths(-5);
  var monthly=await db.ChapterReadCounts.Where(r=>r.ReadDate>=start).GroupBy(r=>new {r.ReadDate.Year,r.ReadDate.Month}).Select(g=>new {g.Key.Year,g.Key.Month,Count=g.Count()}).ToListAsync();
  var genres=await db.Stories.GroupBy(s=>s.Genre.GenreName).Select(g=>new {Name=g.Key,Count=g.Count()}).OrderByDescending(g=>g.Count).Take(10).ToListAsync();
  return View(new AdminDashboardViewModel { Users=await users.Users.CountAsync(),Stories=await db.Stories.CountAsync(),Chapters=await db.Chapters.CountAsync(),Reads=await db.ChapterReadCounts.CountAsync(),Likes=await db.Like.CountAsync(l=>l.LikeCount>0),Comments=await db.Comments.CountAsync(),Posts=await db.Posts.CountAsync(),Replies=await db.Replies.CountAsync(),Reports=await db.Reports.CountAsync(),Pending=await db.Reports.CountAsync(r=>!r.IsReviewed),Approved=await db.Reports.CountAsync(r=>r.IsReviewed&&r.IsApproved),Rejected=await db.Reports.CountAsync(r=>r.IsReviewed&&!r.IsApproved),ReadingActivity=Enumerable.Range(0,6).Select(i=>start.AddMonths(i)).Select(d=>new AdminMetric(d.ToString("MMM yyyy"),monthly.FirstOrDefault(m=>m.Year==d.Year&&m.Month==d.Month)?.Count??0)).ToList(),Genres=genres.Select(g=>new AdminMetric(g.Name,g.Count)).ToList(),RecentReports=await db.Reports.AsNoTracking().Include(r=>r.Story).OrderByDescending(r=>r.ReportDate).Take(8).ToListAsync() });
 }
 [HttpGet] public async Task<IActionResult> Stories(string? search,int page=1)
 {
  var q=db.Stories.AsNoTracking().Include(s=>s.Genre).Include(s=>s.Status).AsQueryable(); search=search?.Trim(); if(search?.Length>100)return BadRequest();
  if(!string.IsNullOrEmpty(search))q=q.Where(s=>s.StoryTitle.Contains(search)||s.Username.Contains(search));
  var total=await q.CountAsync();page=Math.Clamp(page,1,Math.Max(1,(total+19)/20));ViewBag.Page=page;ViewBag.TotalPages=Math.Max(1,(total+19)/20);ViewBag.Search=search;
  return View(await q.OrderByDescending(s=>s.PublishDate).ThenBy(s=>s.StoryId).Skip((page-1)*20).Take(20).ToListAsync());
 }
}
