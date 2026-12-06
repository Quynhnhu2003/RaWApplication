using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.ViewModels;
using System.Threading.Tasks;
using System.Linq;

namespace RaWMVC.ViewComponents
{
    public class ChapterList : ViewComponent
    {
        private readonly RaWDbContext _context;

        public ChapterList(RaWDbContext context)
        {
            _context = context;
        }

        public async Task<IViewComponentResult> InvokeAsync(Guid idStory)
        {
            var story = await GetStoryWithChaptersAsync(idStory);
            if (story == null) return View(new StoryViewModel());

            var storyVM = new StoryViewModel
            {
                StoryId = story.StoryId,
                StoryTitle = story.StoryTitle,
                Chapters = story.Chapters.OrderBy(c => c.Position).ThenBy(c => c.ChapterId).Select(c => new ChapterViewModel
                {
                    ChapterId = c.ChapterId,
                    Position = c.Position,
                    IsPublished = c.IsPublished,
                    IsDraft = c.IsDraft,
                    ChapterTitle = c.ChapterTitle,
                    PublishDate = c.PublishDate
                }).ToList()
            };

            return View(storyVM);
        }

        private async Task<Story?> GetStoryWithChaptersAsync(Guid idStory)
        {
            var owner = HttpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (owner == null) return null;
            return await _context.Stories
                .AsNoTracking()
                .Include(s => s.Chapters)
                .Where(s => s.StoryId.Equals(idStory) && s.UserId == owner)
                .OrderBy(s => s.Position)
                .FirstOrDefaultAsync();
        }
    }
}
