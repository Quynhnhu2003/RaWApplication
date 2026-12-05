
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Commons;
using RaWMVC.Data;
using RaWMVC.ViewModels;

namespace RaWMVC.ViewComponents
{
    public class TagList : ViewComponent
    {
        private readonly RaWDbContext _context;

        public TagList(RaWDbContext context)
        {
            _context = context;
        }

        public async Task<IViewComponentResult> InvokeAsync(
            int currentPage = 1)
        {
            var take = Math.Max(1, Constants.TAKE);

            var totalItems = await _context.Tags.CountAsync();

            var maxPage = Math.Max(
                1,
                (int)Math.Ceiling((double)totalItems / take));

            currentPage = Math.Clamp(currentPage, 1, maxPage);

            ViewBag.CurrentPage = currentPage;
            ViewBag.MaxPage = maxPage;

            var skip = (currentPage - 1) * take;

            var items = await _context.Tags
                .AsNoTracking()
                .OrderBy(t => t.Position)
                .ThenBy(t => t.TagId)
                .Skip(skip)
                .Take(take)
                .Select(t => new TagViewModel
                {
                    TagId = t.TagId,
                    TagName = t.TagName,
                    TagDescription = t.TagDescription,
                    Position = t.Position
                })
                .ToListAsync();

            return View(items);
        }
    }
}
