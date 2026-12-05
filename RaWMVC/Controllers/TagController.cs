using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.ViewComponents;
using System.Data;
namespace RaWMVC.Controllers;
[Authorize(Roles="Admintrator"), AutoValidateAntiforgeryToken]
public class TagController(RaWDbContext db):Controller {
[HttpGet] public async Task<IActionResult> Index(string? search,int page=1) {var q=db.Tags.AsNoTracking(); search=search?.Trim(); if(search?.Length>100)return BadRequest(); if(!string.IsNullOrEmpty(search))q=q.Where(x=>x.TagName.Contains(search)); var total=await q.CountAsync(); page=Math.Clamp(page,1,Math.Max(1,(total+19)/20)); ViewBag.Page=page; ViewBag.TotalPages=Math.Max(1,(total+19)/20); ViewBag.Search=search; return View(await q.OrderBy(x=>x.Position).ThenBy(x=>x.TagId).Skip((page-1)*20).Take(20).ToListAsync());}
[HttpGet] public IActionResult Edit(Guid idTag)=>RedirectToAction(nameof(Index));
[HttpPost] public Task<IActionResult> Create(string? TagName,string? TagDescription)=>Save(null,TagName,TagDescription);
[HttpPost] public Task<IActionResult> Edit(Guid TagId,string? TagName,string? TagDescription)=>Save(TagId,TagName,TagDescription);
private async Task<IActionResult> Save(Guid? id,string? name,string? description) {name=name?.Trim(); description=description?.Trim(); if(string.IsNullOrWhiteSpace(name)||name.Length>25||description?.Length>200)return BadRequest("Invalid category."); await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable); if(await db.Tags.AnyAsync(x=>x.TagName==name&&(!id.HasValue||x.TagId!=id.Value)))return Conflict("Name already exists."); if(id.HasValue){var row=await db.Tags.FindAsync(id.Value);if(row==null)return NotFound();row.TagName=name;row.TagDescription=description??"";}else{db.Tags.Add(new Tag{TagName=name,TagDescription=description??"",Position=(await db.Tags.MaxAsync(x=>(int?)x.Position)??0)+1});} await db.SaveChangesAsync();await tx.CommitAsync();TempData["Message"]="Category saved.";return RedirectToAction(nameof(Index));}
[HttpPost] public async Task<IActionResult> Delete(Guid idTag){await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);if(await db.Stories.AnyAsync(x=>x.TagId==idTag))return Conflict("Category is in use.");var row=await db.Tags.FindAsync(idTag);if(row==null)return NotFound();db.Tags.Remove(row);await db.SaveChangesAsync();await tx.CommitAsync();TempData["Message"]="Category deleted.";return RedirectToAction(nameof(Index));}
public IActionResult ReloadTagList(int currentPage = 1)
        {
            return ViewComponent(nameof(TagList), new { currentPage });
        }
}