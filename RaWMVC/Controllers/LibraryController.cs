using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.ViewModels;
using System.Security.Claims;
using System.Data;

namespace RaWMVC.Controllers
{
    [Authorize]
    public class LibraryController : Controller
    {
        private readonly RaWDbContext _context;
        private readonly UserManager<RaWMVCUser> _userManager;
        private readonly ILogger<LibraryController> _logger;
        public LibraryController(RaWDbContext context, UserManager<RaWMVCUser> userManager, ILogger<LibraryController> logger)
        {
            _context = context;
            _userManager = userManager;
            _logger = logger;
        }

        private async Task<LibraryPageViewModel> BuildLibraryPageAsync(RaWMVCUser user)
        {
            // 1. Load active saved stories.
            var libraries = await _context.Libraries
                .AsNoTracking()
                .Where(l =>
                    l.UserId == user.Id &&
                    l.StoryId != null &&
                    l.InMyLibrary &&
                    l.Story != null)
                .Include(l => l.Story)
                    .ThenInclude(s => s.Medium)
                .Include(l => l.Story)
                    .ThenInclude(s => s.Genre)
                .Include(l => l.Story)
                    .ThenInclude(s => s.Status)
                .OrderBy(l => l.Id)
                .ToListAsync();

            var storyIds = libraries
                .Select(l => l.StoryId!.Value)
                .Distinct()
                .ToList();

            // 2. Load published chapter statistics.
            var publishedChapters = _context.Chapters
                .AsNoTracking()
                .Where(c =>
                    storyIds.Contains(c.StoryId) &&
                    c.IsPublished &&
                    !c.IsDraft);

            var chapterStats = await publishedChapters
                .GroupBy(c => c.StoryId)
                .Select(g => new
                {
                    StoryId = g.Key,
                    ChapterCount = g.Count(),
                    LastUpdated = g.Max(c => c.PublishDate)
                })
                .ToDictionaryAsync(x => x.StoryId);

            // 3. Load actual read counts.
            var readCounts = await (
                from read in _context.ChapterReadCounts.AsNoTracking()
                join chapter in publishedChapters
                    on read.ChapterId equals chapter.ChapterId
                group read by chapter.StoryId into g
                select new
                {
                    StoryId = g.Key,
                    Count = g.Count()
                })
                .ToDictionaryAsync(x => x.StoryId, x => x.Count);

            // 4. Load actual like counts.
            var likeCounts = await (
                from like in _context.Like.AsNoTracking()
                join chapter in publishedChapters
                    on like.ChapterId equals chapter.ChapterId
                group like by chapter.StoryId into g
                select new
                {
                    StoryId = g.Key,
                    Count = g.Sum(x => x.LikeCount)
                })
                .ToDictionaryAsync(x => x.StoryId, x => x.Count);

            // 5. Map saved stories.
            var savedStories = libraries
                .Select(l =>
                {
                    var story = l.Story!;

                    chapterStats.TryGetValue(
                        story.StoryId,
                        out var stats);

                    return new LibraryStoryViewModel
                    {
                        LibraryId = l.Id,
                        StoryId = story.StoryId,
                        StoryTitle = story.StoryTitle,
                        StoryDescription =
                            story.StoryDescription ?? string.Empty,

                        UserId = story.UserId,
                        AuthorName = story.Username,

                        CoverImageUrl = GetLibraryCoverUrl(
                            story.Medium),

                        GenreName =
                            story.Genre?.GenreName ?? string.Empty,

                        StatusName =
                            story.Status?.StatusName ?? string.Empty,

                        TotalReadCount =
                            readCounts.GetValueOrDefault(story.StoryId),

                        TotalLikeCount =
                            likeCounts.GetValueOrDefault(story.StoryId),

                        PublishedChapter =
                            stats?.ChapterCount ?? 0,

                        LastUpdated =
                            stats?.LastUpdated ?? story.PublishDate
                    };
                })
                .OrderByDescending(s => s.LastUpdated)
                .ThenBy(s => s.StoryTitle)
                .ThenBy(s => s.StoryId)
                .ToList();

            // 6. Load user's reading lists.
            var readingLists = await _context.ReadingLists
                .AsNoTracking()
                .Where(r => r.UserId == user.Id)
                .Include(r => r.ReadingListStories)
                    .ThenInclude(rs => rs.Story)
                        .ThenInclude(s => s.Medium)
                .ToListAsync();

            // 7. Map reading list cards.
            var readingListModels = readingLists
                .Select(list =>
                {
                    var covers = list.ReadingListStories
                        .Where(rs => rs.Story != null)
                        .OrderBy(rs => rs.StoryId)
                        .Take(4)
                        .Select(rs =>
                            GetLibraryCoverUrl(rs.Story.Medium))
                        .ToList();

                    return new ReadingListsViewModel
                    {
                        Id = list.ReadingListsId,
                        Name = list.Name,

                        StoryCount =
                            list.ReadingListStories.Count,

                        IsDefault =
                            user.CurrentListId == list.ReadingListsId,

                        CoverImageUrls = covers,

                        CoverImageUrl =
                            covers.FirstOrDefault()
                            ?? "~/assets/img/img_cover_Fantasy.jpg"
                    };
                })
                .OrderByDescending(r => r.IsDefault)
                .ThenBy(r => r.Name)
                .ThenBy(r => r.Id)
                .ToList();

            // 8. Return page model.
            return new LibraryPageViewModel
            {
                CurrentListId = user.CurrentListId,
                SavedStories = savedStories,
                ReadingLists = readingListModels
            };
        }

        private static string GetLibraryCoverUrl(Medium? medium)
        {
            const string fallback =
                "~/assets/img/img_cover_Fantasy.jpg";

            if (medium == null ||
                string.IsNullOrWhiteSpace(medium.FileName) ||
                string.IsNullOrWhiteSpace(medium.Extension))
            {
                return fallback;
            }

            var extension = medium.Extension.TrimStart('.');

            if (string.IsNullOrWhiteSpace(extension))
            {
                return fallback;
            }

            return $"~/storyImg/{medium.FileName}.{extension}";
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Challenge();
            }

            var model = await BuildLibraryPageAsync(user);

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddStory(
            Guid storyId,
            bool addToLibrary = true,
            Guid? readingListId = null)
        {
            // ========================================
            // 1. Authentication
            // ========================================

            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Please log in to continue."
                });
            }

            // ========================================
            // 2. Request validation
            // ========================================

            if (!ModelState.IsValid ||
                storyId == Guid.Empty ||
                readingListId == Guid.Empty)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid request."
                });
            }

            if (!addToLibrary && !readingListId.HasValue)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Please select a library or reading list."
                });
            }

            try
            {
                // ========================================
                // 3. Begin transaction
                // ========================================

                await using var transaction =
                    await _context.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable);

                // ========================================
                // 4. Validate story
                // ========================================

                var storyExists = await _context.Stories
                    .AnyAsync(s => s.StoryId == storyId);

                if (!storyExists)
                {
                    return NotFound(new
                    {
                        success = false,
                        message = "Story not found."
                    });
                }

                // ========================================
                // 5. Load owned reading lists
                // ========================================

                var userReadingLists = await _context.ReadingLists
                    .AsNoTracking()
                    .Where(r => r.UserId == user.Id)
                    .Select(r => r.ReadingListsId)
                    .ToListAsync();

                var currentListId = user.CurrentListId;

                // ========================================
                // 6. Validate selected reading list
                // ========================================

                if (readingListId.HasValue &&
                    !userReadingLists.Contains(readingListId.Value))
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Invalid reading list."
                    });
                }

                // ========================================
                // 7. Validate default library
                // ========================================

                if (addToLibrary)
                {
                    if (!currentListId.HasValue ||
                        currentListId.Value == Guid.Empty ||
                        !userReadingLists.Contains(currentListId.Value))
                    {
                        return BadRequest(new
                        {
                            success = false,
                            message = "Your default library is unavailable."
                        });
                    }

                    var defaultLibraryCount = await _context.Libraries
                        .CountAsync(l =>
                            l.UserId == user.Id &&
                            l.ReadingListsId == currentListId.Value &&
                            l.StoryId == null &&
                            l.InMyLibrary &&
                            l.IsInReadingList);

                    if (defaultLibraryCount != 1)
                    {
                        return BadRequest(new
                        {
                            success = false,
                            message = "Your default library is invalid."
                        });
                    }
                }

                bool changed = false;

                // ========================================
                // 8. Add story to My Library
                // ========================================

                if (addToLibrary)
                {
                    var libraryEntries = await _context.Libraries
                        .Where(l =>
                            l.UserId == user.Id &&
                            l.StoryId == storyId)
                        .ToListAsync();

                    // Do not silently modify duplicate records.
                    if (libraryEntries.Count > 1)
                    {
                        _logger.LogWarning(
                            "Duplicate library entries for user {UserId}, story {StoryId}.",
                            user.Id,
                            storyId);

                        return Conflict(new
                        {
                            success = false,
                            message = "Duplicate library entries detected."
                        });
                    }

                    var libraryEntry = libraryEntries
                        .SingleOrDefault();

                    if (libraryEntry == null)
                    {
                        var newLibraryEntry = new Library
                        {
                            Id = Guid.NewGuid().ToString(),
                            UserId = user.Id,
                            StoryId = storyId,
                            ReadingListsId = currentListId!.Value,
                            InMyLibrary = true,
                            IsInReadingList = false
                        };

                        _context.Libraries.Add(newLibraryEntry);

                        changed = true;
                    }
                    else if (!libraryEntry.InMyLibrary)
                    {
                        // Reactivate the existing record.
                        libraryEntry.InMyLibrary = true;

                        changed = true;
                    }
                }

                // ========================================
                // 9. Add story to selected reading list
                // ========================================

                if (readingListId.HasValue)
                {
                    var alreadyInReadingList =
                        await _context.ReadingListStories
                            .AnyAsync(rs =>
                                rs.ReadingListId == readingListId.Value &&
                                rs.StoryId == storyId);

                    if (!alreadyInReadingList)
                    {
                        var readingListStory = new ReadingListStory
                        {
                            ReadingListId = readingListId.Value,
                            StoryId = storyId
                        };

                        _context.ReadingListStories.Add(
                            readingListStory);

                        changed = true;
                    }
                }

                // ========================================
                // 10. Save changes
                // ========================================

                if (changed)
                {
                    await _context.SaveChangesAsync();
                }

                // ========================================
                // 11. Retrieve actual saved state
                // ========================================

                var isInMyLibrary = await _context.Libraries
                    .AsNoTracking()
                    .AnyAsync(l =>
                        l.UserId == user.Id &&
                        l.StoryId == storyId &&
                        l.InMyLibrary);

                var savedReadingListIds =
                    await _context.ReadingListStories
                        .AsNoTracking()
                        .Where(rs =>
                            rs.StoryId == storyId &&
                            userReadingLists.Contains(
                                rs.ReadingListId))
                        .Select(rs => rs.ReadingListId)
                        .Distinct()
                        .ToListAsync();

                // ========================================
                // 12. Commit transaction
                // ========================================

                await transaction.CommitAsync();

                // ========================================
                // 13. Return JSON response
                // ========================================

                return Ok(new
                {
                    success = true,
                    alreadySaved = !changed,
                    isInMyLibrary,
                    savedReadingListIds,
                    message = changed
                        ? "Story saved successfully."
                        : "This story is already saved."
                });
            }
            catch (Exception ex)
            {
                // Uncommitted transaction is disposed
                // and rolled back when leaving the try block.

                _context.ChangeTracker.Clear();

                _logger.LogError(
                    ex,
                    "Failed to save story {StoryId} for user {UserId}.",
                    storyId,
                    user.Id);

                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to save the story. Please try again."
                });
            }
        }


        [HttpPost]
        [ValidateAntiForgeryToken]

        public async Task<IActionResult> RemoveFromLibrary(
            Guid storyId)
        {
            // ========================================
            // 1. Authentication
            // ========================================

            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Please log in to continue."
                });
            }

            // ========================================
            // 2. Request validation
            // ========================================

            if (!ModelState.IsValid ||
                storyId == Guid.Empty)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid story."
                });
            }

            try
            {
                // ========================================
                // 3. Begin transaction
                // ========================================

                await using var transaction =
                    await _context.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable);

                // ========================================
                // 4. Validate story
                // ========================================

                var storyExists = await _context.Stories
                    .AnyAsync(s => s.StoryId == storyId);

                if (!storyExists)
                {
                    return NotFound(new
                    {
                        success = false,
                        message = "Story not found."
                    });
                }

                // ========================================
                // 5. Load owned library records
                // ========================================

                var libraryEntries = await _context.Libraries
                    .Where(l =>
                        l.UserId == user.Id &&
                        l.StoryId != null &&
                        l.StoryId == storyId)
                    .ToListAsync();

                // ========================================
                // 6. Detect duplicate records
                // ========================================

                if (libraryEntries.Count > 1)
                {
                    _logger.LogWarning(
                        "Duplicate library entries for user {UserId}, story {StoryId}.",
                        user.Id,
                        storyId);

                    return Conflict(new
                    {
                        success = false,
                        message = "Duplicate library entries detected."
                    });
                }

                var libraryEntry = libraryEntries
                    .SingleOrDefault();

                bool changed = false;

                // ========================================
                // 7. Soft remove
                // ========================================

                if (libraryEntry != null &&
                    libraryEntry.InMyLibrary)
                {
                    libraryEntry.InMyLibrary = false;

                    changed = true;

                    await _context.SaveChangesAsync();
                }

                // ========================================
                // 8. Load owned reading list IDs
                // ========================================

                var userReadingListIds =
                    await _context.ReadingLists
                        .AsNoTracking()
                        .Where(r => r.UserId == user.Id)
                        .Select(r => r.ReadingListsId)
                        .ToListAsync();

                // ========================================
                // 9. Retrieve actual saved state
                // ========================================

                var savedReadingListIds =
                    await _context.ReadingListStories
                        .AsNoTracking()
                        .Where(rs =>
                            rs.StoryId == storyId &&
                            userReadingListIds.Contains(
                                rs.ReadingListId))
                        .Select(rs => rs.ReadingListId)
                        .Distinct()
                        .ToListAsync();

                var isInMyLibrary =
                    await _context.Libraries
                        .AsNoTracking()
                        .AnyAsync(l =>
                            l.UserId == user.Id &&
                            l.StoryId == storyId &&
                            l.InMyLibrary);

                // ========================================
                // 10. Count remaining saved stories
                // ========================================

                var totalSavedStories =
                    await _context.Libraries
                        .AsNoTracking()
                        .Where(l =>
                            l.UserId == user.Id &&
                            l.StoryId != null &&
                            l.Story != null &&
                            l.InMyLibrary)
                        .Select(l => l.StoryId)
                        .Distinct()
                        .CountAsync();

                // ========================================
                // 11. Commit transaction
                // ========================================

                await transaction.CommitAsync();

                // ========================================
                // 12. Return JSON response
                // ========================================

                return Ok(new
                {
                    success = true,
                    alreadyRemoved = !changed,
                    storyId,
                    isInMyLibrary,
                    savedReadingListIds,
                    totalSavedStories,
                    message = changed
                        ? "Story removed from your library."
                        : "This story is not in your library."
                });
            }
            catch (Exception ex)
            {
                // Uncommitted transaction is rolled back
                // when the transaction is disposed.

                _context.ChangeTracker.Clear();

                _logger.LogError(
                    ex,
                    "Failed to remove story {StoryId} from library for user {UserId}.",
                    storyId,
                    user.Id);

                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to remove the story. Please try again."
                });
            }
        }
    }
}
