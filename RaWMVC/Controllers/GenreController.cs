using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.ViewComponents;
using System.Data;
namespace RaWMVC.Controllers;
[Authorize(Roles="Admintrator"), AutoValidateAntiforgeryToken]
public class GenreController(RaWDbContext db):Controller {
[HttpGet] public async Task<IActionResult> Index(string? search,int page=1) {var q=db.Genres.AsNoTracking(); search=search?.Trim(); if(search?.Length>100)return BadRequest(); if(!string.IsNullOrEmpty(search))q=q.Where(x=>x.GenreName.Contains(search)); var total=await q.CountAsync(); page=Math.Clamp(page,1,Math.Max(1,(total+19)/20)); ViewBag.Page=page; ViewBag.TotalPages=Math.Max(1,(total+19)/20); ViewBag.Search=search; return View(await q.OrderBy(x=>x.Position).ThenBy(x=>x.GenreId).Skip((page-1)*20).Take(20).ToListAsync());}
[HttpGet] public IActionResult Edit(Guid idGenre)=>RedirectToAction(nameof(Index));
[HttpPost] public Task<IActionResult> Create(string? GenreName,string? GenreDescription)=>Save(null,GenreName,GenreDescription);
[HttpPost] public Task<IActionResult> Edit(Guid GenreId,string? GenreName,string? GenreDescription)=>Save(GenreId,GenreName,GenreDescription);
private async Task<IActionResult> Save(Guid? id,string? name,string? description) {name=name?.Trim(); description=description?.Trim(); if(string.IsNullOrWhiteSpace(name)||name.Length>25||description?.Length>75)return BadRequest("Invalid category."); await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable); if(await db.Genres.AnyAsync(x=>x.GenreName==name&&(!id.HasValue||x.GenreId!=id.Value)))return Conflict("Name already exists."); if(id.HasValue){var row=await db.Genres.FindAsync(id.Value);if(row==null)return NotFound();row.GenreName=name;row.GenreDescription=description??"";}else{db.Genres.Add(new Genre{GenreName=name,GenreDescription=description??"",Position=(await db.Genres.MaxAsync(x=>(int?)x.Position)??0)+1});} await db.SaveChangesAsync();await tx.CommitAsync();TempData["Message"]="Category saved.";return RedirectToAction(nameof(Index));}
[HttpPost] public async Task<IActionResult> Delete(Guid idGenre){await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);if(await db.Stories.AnyAsync(x=>x.GenreId==idGenre))return Conflict("Category is in use.");var row=await db.Genres.FindAsync(idGenre);if(row==null)return NotFound();db.Genres.Remove(row);await db.SaveChangesAsync();await tx.CommitAsync();TempData["Message"]="Category deleted.";return RedirectToAction(nameof(Index));}
public IActionResult ReloadGenreList(int currentPage = 1)
        {

            return ViewComponent(nameof(GenreList), new {currentPage});
        }
}