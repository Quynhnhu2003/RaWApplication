using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.ViewComponents;
using System.Data;
namespace RaWMVC.Controllers;
[Authorize(Roles="Admintrator"), AutoValidateAntiforgeryToken]
public class StatusController(RaWDbContext db):Controller {
[HttpGet] public async Task<IActionResult> Index(string? search,int page=1) {var q=db.Status.AsNoTracking(); search=search?.Trim(); if(search?.Length>100)return BadRequest(); if(!string.IsNullOrEmpty(search))q=q.Where(x=>x.StatusName.Contains(search)); var total=await q.CountAsync(); page=Math.Clamp(page,1,Math.Max(1,(total+19)/20)); ViewBag.Page=page; ViewBag.TotalPages=Math.Max(1,(total+19)/20); ViewBag.Search=search; return View(await q.OrderBy(x=>x.Position).ThenBy(x=>x.StatusId).Skip((page-1)*20).Take(20).ToListAsync());}
[HttpGet] public IActionResult Edit(Guid idStatus)=>RedirectToAction(nameof(Index));
[HttpPost] public Task<IActionResult> Create(string? StatusName,string? StatusDescription)=>Save(null,StatusName,StatusDescription);
[HttpPost] public Task<IActionResult> Edit(Guid StatusId,string? StatusName,string? StatusDescription)=>Save(StatusId,StatusName,StatusDescription);
private async Task<IActionResult> Save(Guid? id,string? name,string? description) {name=name?.Trim(); description=description?.Trim(); if(string.IsNullOrWhiteSpace(name)||name.Length>25||description?.Length>200)return BadRequest("Invalid category."); await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable); if(await db.Status.AnyAsync(x=>x.StatusName==name&&(!id.HasValue||x.StatusId!=id.Value)))return Conflict("Name already exists."); if(id.HasValue){var row=await db.Status.FindAsync(id.Value);if(row==null)return NotFound();row.StatusName=name;row.StatusDescription=description??"";}else{db.Status.Add(new Status{StatusName=name,StatusDescription=description??"",Position=(await db.Status.MaxAsync(x=>(int?)x.Position)??0)+1});} await db.SaveChangesAsync();await tx.CommitAsync();TempData["Message"]="Category saved.";return RedirectToAction(nameof(Index));}
[HttpPost] public async Task<IActionResult> Delete(Guid idStatus){await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);if(await db.Stories.AnyAsync(x=>x.StatusId==idStatus))return Conflict("Category is in use.");var row=await db.Status.FindAsync(idStatus);if(row==null)return NotFound();db.Status.Remove(row);await db.SaveChangesAsync();await tx.CommitAsync();TempData["Message"]="Category deleted.";return RedirectToAction(nameof(Index));}
public IActionResult ReloadStatusList()
        {

            return ViewComponent(nameof(StatusList));
        }
}