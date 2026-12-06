using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Models;
using RaWMVC.ViewModels;
using System.Diagnostics;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

namespace RaWMVC.Controllers
{
    public class HomeController : Controller
    {
        private readonly RaWDbContext _context;
        private readonly UserManager<RaWMVCUser> _userManager;
        private readonly ILogger<HomeController> _logger;

        public HomeController(RaWDbContext context, ILogger<HomeController> logger, UserManager<RaWMVCUser> userManager)
        {
            _context = context;
            _logger = logger;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var suggestStories = await _context.Stories
                .OrderBy(c => Guid.NewGuid())
                .Take(5)
                .Select(c => new StoryViewModel
                {
                    StoryId = c.StoryId,
                    StoryTitle = c.StoryTitle,
                    StoryDescription = c.StoryDescription,
                    TagName = c.Tag.TagName,
                    GenreName = c.Genre.GenreName,
                    StatusName = c.Status.StatusName,
                    Medium = new Medium
                    {
                        FileName = c.Medium.FileName,
                        Extension = c.Medium.Extension
                    }
                })
                .ToListAsync();

            var hottestStory = await _context.Stories
                .Take(5)
                .Select(c => new StoryViewModel
                {
                    StoryId = c.StoryId,
                    StoryTitle = c.StoryTitle,
                    StoryDescription = c.StoryDescription,
                    TagName = c.Tag.TagName,
                    GenreName = c.Genre.GenreName,
                    StatusName = c.Status.StatusName,
                    Medium = new Medium
                    {
                        FileName = c.Medium.FileName,
                        Extension = c.Medium.Extension
                    }
                })
                .ToListAsync();

            var newestStory = await _context.Stories
                .OrderByDescending(c => c.PublishDate)
                .Take(5)
                .Select(c => new StoryViewModel
                {
                    StoryId = c.StoryId,
                    StoryTitle = c.StoryTitle,
                    StoryDescription = c.StoryDescription,
                    TagName = c.Tag.TagName,
                    GenreName = c.Genre.GenreName,
                    StatusName = c.Status.StatusName,
                    Medium = new Medium
                    {
                        FileName = c.Medium.FileName,
                        Extension = c.Medium.Extension
                    }
                })
                .ToListAsync();

            var completedStory = await _context.Stories
                .Where(s => s.Status.StatusName == "Completed")
                .Take(5)
                .Select(c => new StoryViewModel
                {
                    StoryId = c.StoryId,
                    StoryTitle = c.StoryTitle,
                    StoryDescription = c.StoryDescription,
                    TagName = c.Tag.TagName,
                    GenreName = c.Genre.GenreName,
                    StatusName = c.Status.StatusName,
                    Medium = new Medium
                    {
                        FileName = c.Medium.FileName,
                        Extension = c.Medium.Extension
                    }
                })
                .ToListAsync();

            var storyVM = new StoryViewModel
            {
                SuggestedStories = suggestStories,
                NewestStories = newestStory,
                HotestStories = hottestStory,
                CompletedStories = completedStory,
            };

            return View(storyVM);
        }

        [HttpGet]
        public async Task<IActionResult> Search(string? textSearch)
        {
            textSearch = textSearch?.Trim();
            if (textSearch?.Length > 200) return BadRequest();

            if (string.IsNullOrWhiteSpace(textSearch))
            {
                return Json(Array.Empty<object>());
            }

            var stories = await _context.Stories
                .AsNoTracking()
                .Where(s =>
                    s.StoryTitle.Contains(textSearch) ||
                    s.Username.Contains(textSearch) ||
                    s.Genre.GenreName.Contains(textSearch) ||
                    s.Tag.TagName.Contains(textSearch) ||
                    (s.StoryDescription != null &&
                    s.StoryDescription.Contains(textSearch)))
                .OrderByDescending(s =>
                    s.StoryTitle.StartsWith(textSearch))
                .ThenBy(s => s.StoryTitle)
                .ThenBy(s => s.StoryId)
                .Take(8)
                .Select(s => new
                {
                    storyId = s.StoryId,
                    storyTitle = s.StoryTitle,
                    username = s.Username,
                    genreName = s.Genre.GenreName
                })
                .ToListAsync();

            return Json(stories);
        }

        [HttpGet]
        public async Task<IActionResult> FullSearch(
            SearchFilterViewModel filters,
            int chapterCountIndex = 0,
            DateOnly? dateUpdated = null)
        {
            // Compatibility with the existing search page
            if (filters.Lengths.Count == 0 &&
                chapterCountIndex >= 1 &&
                chapterCountIndex <= 3)
            {
                filters.Lengths.Add(chapterCountIndex);
            }

            var model = await GetDataStory(filters, dateUpdated);

            ViewData["SearchString"] = model.Filters.Query;

            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> SearchResult(
            SearchFilterViewModel filters,
            int chapterCountIndex = 0,
            DateOnly? dateUpdated = null)
        {
            // Compatibility with the existing search.js
            if (filters.Lengths.Count == 0 &&
                chapterCountIndex >= 1 &&
                chapterCountIndex <= 3)
            {
                filters.Lengths.Add(chapterCountIndex);
            }

            var model = await GetDataStory(filters, dateUpdated);

            ViewData["SearchString"] = model.Filters.Query;

            return PartialView("SearchResult", model);
        }

        private async Task<SearchViewModel> GetDataStory(
            SearchFilterViewModel filters,
            DateOnly? dateUpdated = null)
        {
            // ==========================================
            // 1. Normalize search parameters
            // ==========================================

            filters.Query = filters.Query?.Trim() ?? string.Empty;
            if (filters.Query.Length > 200) filters.Query = filters.Query[..200];

            filters.Page = Math.Max(1, filters.Page);
            filters.PageSize = 12;

            filters.Tab = filters.Tab == "profiles"
                ? "profiles"
                : "stories";

            filters.Lengths = filters.Lengths
                .Where(x => x >= 1 && x <= 3)
                .Distinct()
                .ToList();

            var query = filters.Query;

            // ==========================================
            // 2. Base queries
            // ==========================================

            var storiesQuery = _context.Stories
                .AsNoTracking()
                .AsQueryable();

            var usersQuery = _userManager.Users
                .AsNoTracking()
                .AsQueryable();

            // ==========================================
            // 3. Keyword search
            // ==========================================

            if (!string.IsNullOrWhiteSpace(query))
            {
                storiesQuery = storiesQuery.Where(s =>
                    s.StoryTitle.Contains(query) ||
                    s.Username.Contains(query) ||
                    s.Genre.GenreName.Contains(query) ||
                    s.Tag.TagName.Contains(query) ||
                    s.Status.StatusName.Contains(query) ||
                    (s.StoryDescription != null &&
                    s.StoryDescription.Contains(query)));

                usersQuery = usersQuery.Where(u =>
                    (u.UserName != null &&
                    u.UserName.Contains(query)) ||
                    (u.FirstName != null &&
                    u.FirstName.Contains(query)) ||
                    (u.LastName != null &&
                    u.LastName.Contains(query)));
            }

            // ==========================================
            // 4. Genre filter
            // ==========================================

            if (filters.GenreIds.Any())
            {
                storiesQuery = storiesQuery.Where(s =>
                    filters.GenreIds.Contains(s.GenreId));
            }

            // ==========================================
            // 5. Tag filter
            // ==========================================

            if (filters.TagIds.Any())
            {
                storiesQuery = storiesQuery.Where(s =>
                    filters.TagIds.Contains(s.TagId));
            }

            // ==========================================
            // 6. Status filter
            // ==========================================

            if (filters.StatusIds.Any())
            {
                storiesQuery = storiesQuery.Where(s =>
                    filters.StatusIds.Contains(s.StatusId));
            }

            // ==========================================
            // 7. Project story statistics
            // ==========================================

            var storyResults = storiesQuery.Select(s =>
                new StoryViewModel
                {
                    StoryId = s.StoryId,
                    StoryTitle = s.StoryTitle,
                    StoryDescription = s.StoryDescription,

                    UserId = s.UserId,
                    Username = s.Username,

                    PublishDate = s.PublishDate,

                    GenreId = s.GenreId,
                    GenreName = s.Genre.GenreName,

                    TagId = s.TagId,
                    TagName = s.Tag.TagName,

                    StatusId = s.StatusId,
                    StatusName = s.Status.StatusName,

                    PublishedChapter = s.Chapters.Count(c =>
                        c.IsPublished && !c.IsDraft),

                    TotalReadCount = _context.ChapterReadCounts
                        .Count(r => s.Chapters.Any(c =>
                            c.ChapterId == r.ChapterId &&
                            c.IsPublished &&
                            !c.IsDraft)),

                    TotalLikeCount = _context.Like
                        .Count(l => s.Chapters.Any(c =>
                            c.ChapterId == l.ChapterId &&
                            c.IsPublished &&
                            !c.IsDraft)),

                    LastUpdated = s.Chapters
                        .Where(c => c.IsPublished && !c.IsDraft)
                        .Max(c => (DateTime?)c.PublishDate)
                        ?? s.PublishDate,

                    Medium = s.Medium == null
                        ? null
                        : new Medium
                        {
                            FileName = s.Medium.FileName,
                            Extension = s.Medium.Extension
                        }
                });

            // ==========================================
            // 8. Chapter length filter
            // ==========================================

            if (filters.Lengths.Any())
            {
                bool shortStory = filters.Lengths.Contains(1);
                bool mediumStory = filters.Lengths.Contains(2);
                bool longStory = filters.Lengths.Contains(3);

                storyResults = storyResults.Where(s =>
                    (shortStory &&
                    s.PublishedChapter >= 1 &&
                    s.PublishedChapter <= 20)
                    ||
                    (mediumStory &&
                    s.PublishedChapter >= 21 &&
                    s.PublishedChapter <= 40)
                    ||
                    (longStory &&
                    s.PublishedChapter >= 41));
            }

            // ==========================================
            // 9. Updated date filter
            // ==========================================

            var today = DateTime.Today;

            DateTime? updatedFrom = filters.Updated switch
            {
                "today" => today,

                "week" => today.AddDays(
                    -(((int)today.DayOfWeek + 6) % 7)),

                "month" => new DateTime(
                    today.Year,
                    today.Month,
                    1),

                _ => null
            };

            if (updatedFrom.HasValue)
            {
                storyResults = storyResults.Where(s =>
                    s.LastUpdated >= updatedFrom.Value);
            }

            if (dateUpdated.HasValue)
            {
                var from = dateUpdated.Value
                    .ToDateTime(TimeOnly.MinValue);

                var to = from.AddDays(1);

                storyResults = storyResults.Where(s =>
                    s.LastUpdated >= from &&
                    s.LastUpdated < to);
            }

            // ==========================================
            // 10. Count results
            // ==========================================

            int totalStories = await storyResults.CountAsync();

            int totalUsers = await usersQuery.CountAsync();

            // ==========================================
            // 11. Sorting
            // ==========================================

            storyResults = filters.SortBy switch
            {
                "reads" => storyResults
                    .OrderByDescending(s => s.TotalReadCount)
                    .ThenByDescending(s => s.LastUpdated)
                    .ThenBy(s => s.StoryId),

                "likes" => storyResults
                    .OrderByDescending(s => s.TotalLikeCount)
                    .ThenByDescending(s => s.LastUpdated)
                    .ThenBy(s => s.StoryId),

                "chapters" => storyResults
                    .OrderByDescending(s => s.PublishedChapter)
                    .ThenByDescending(s => s.LastUpdated)
                    .ThenBy(s => s.StoryId),

                _ => storyResults
                    .OrderByDescending(s => s.LastUpdated)
                    .ThenBy(s => s.StoryId)
            };

            // ==========================================
            // 12. Pagination
            // ==========================================

            int totalResults = filters.Tab == "profiles"
                ? totalUsers
                : totalStories;

            int totalPages = Math.Max(
                1,
                (int)Math.Ceiling(
                    (double)totalResults / filters.PageSize));

            filters.Page = Math.Clamp(
                filters.Page,
                1,
                totalPages);

            int skip = (filters.Page - 1) * filters.PageSize;

            var stories = await storyResults
                .Skip(filters.Tab == "stories" ? skip : 0)
                .Take(filters.PageSize)
                .ToListAsync();

            var users = await usersQuery
                .OrderBy(u => u.UserName)
                .ThenBy(u => u.Id)
                .Skip(filters.Tab == "profiles" ? skip : 0)
                .Take(filters.PageSize)
                .Select(u => new AccountViewModel
                {
                    Id = u.Id,
                    Username = u.UserName ?? string.Empty,
                    ProfilePicture = u.ProfilePicture
                })
                .ToListAsync();

            // ==========================================
            // 13. Load filter options
            // ==========================================

            var genres = await _context.Genres
                .AsNoTracking()
                .OrderBy(g => g.Position)
                .ToListAsync();

            var tags = await _context.Tags
                .AsNoTracking()
                .OrderBy(t => t.Position)
                .ToListAsync();

            var statuses = await _context.Status
                .AsNoTracking()
                .OrderBy(s => s.Position)
                .ToListAsync();

            // ==========================================
            // 14. Return search result
            // ==========================================

            return new SearchViewModel
            {
                Filters = filters,

                Stories = stories,
                Users = users,

                Genres = genres,
                Tags = tags,
                Statuses = statuses,

                TotalStories = totalStories,
                TotalUsers = totalUsers,

                CurrentPage = filters.Page,
                PageSize = filters.PageSize
            };
        }

        public IActionResult Profile()
        {
            return View();
        }

    }
}
