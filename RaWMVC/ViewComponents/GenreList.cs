
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Commons;
using RaWMVC.Data;
using RaWMVC.ViewModels;

namespace RaWMVC.ViewComponents
{
    public class GenreList : ViewComponent
    {
        private readonly RaWDbContext _context;

        public GenreList(RaWDbContext context)
        {
            _context = context;
        }

        public async Task<IViewComponentResult> InvokeAsync(
            int currentPage = 1)
        {
            var take = Math.Max(1, Constants.TAKE);

            var totalItems = await _context.Genres.CountAsync();

            var maxPage = Math.Max(
                1,
                (int)Math.Ceiling((double)totalItems / take));

            currentPage = Math.Clamp(currentPage, 1, maxPage);

            ViewBag.CurrentPage = currentPage;
            ViewBag.MaxPage = maxPage;

            var skip = (currentPage - 1) * take;

            var items = await _context.Genres
                .AsNoTracking()
                .OrderBy(g => g.Position)
                .ThenBy(g => g.GenreId)
                .Skip(skip)
                .Take(take)
                .Select(g => new GenreViewModel
                {
                    GenreId = g.GenreId,
                    GenreName = g.GenreName,
                    GenreDescription = g.GenreDescription,
                    Position = g.Position
                })
                .ToListAsync();

            return View(items);
        }
    }
}
