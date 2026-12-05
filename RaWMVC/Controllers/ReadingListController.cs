
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.ViewModels;
using System.Data;

namespace RaWMVC.Controllers
{
    [Authorize]
    [AutoValidateAntiforgeryToken]
    public class ReadingListController : Controller
    {
        private readonly RaWDbContext _context;
        private readonly UserManager<RaWMVCUser> _userManager;
        private readonly ILogger<ReadingListController> _logger;

        private const int MaxNameLength = 100;

        private const string DefaultCover =
            "~/assets/img/img_cover_Fantasy.jpg";

        public ReadingListController(
            RaWDbContext context,
            UserManager<RaWMVCUser> userManager,
            ILogger<ReadingListController> logger)
        {
            _context = context;
            _userManager = userManager;
            _logger = logger;
        }

        // ========================================
        // 1. Helper Methods
        // ========================================

        private static string GetCoverUrl(Medium? medium)
        {
            if (medium == null ||
                string.IsNullOrWhiteSpace(medium.FileName) ||
                string.IsNullOrWhiteSpace(medium.Extension))
            {
                return DefaultCover;
            }

            var extension = medium.Extension.TrimStart('.');

            if (string.IsNullOrWhiteSpace(extension))
            {
                return DefaultCover;
            }

            return $"~/storyImg/{medium.FileName}.{extension}";
        }

        private async Task<bool> NameExistsAsync(
            string userId,
            string name,
            Guid? excludedId = null)
        {
            var query = _context.ReadingLists
                .AsNoTracking()
                .Where(r => r.UserId == userId);

            if (excludedId.HasValue)
            {
                query = query.Where(r =>
                    r.ReadingListsId != excludedId.Value);
            }

            var existingNames = await query
                .Select(r => r.Name)
                .ToListAsync();

            return existingNames.Any(existingName =>
                string.Equals(
                    existingName?.Trim(),
                    name,
                    StringComparison.OrdinalIgnoreCase));
        }

        private async Task<ReadingListDetailViewModel>
            BuildReadingListDetailAsync(
                ReadingList readingList,
                RaWMVCUser user)
        {
            var entries = await _context.ReadingListStories
                .AsNoTracking()
                .Where(rs =>
                    rs.ReadingListId == readingList.ReadingListsId &&
                    rs.Story != null)
                .Include(rs => rs.Story)
                    .ThenInclude(s => s.Medium)
                .Include(rs => rs.Story)
                    .ThenInclude(s => s.Genre)
                .Include(rs => rs.Story)
                    .ThenInclude(s => s.Status)
                .ToListAsync();

            var model = new ReadingListDetailViewModel
            {
                ReadingListId = readingList.ReadingListsId,
                Name = readingList.Name,
                IsDefault =
                    user.CurrentListId == readingList.ReadingListsId
            };

            // Empty reading lists are valid.
            if (entries.Count == 0)
            {
                return model;
            }

            var storyIds = entries
                .Select(rs => rs.StoryId)
                .Distinct()
                .ToList();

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

            var readCounts = await
                (
                    from read in _context.ChapterReadCounts
                        .AsNoTracking()
                    join chapter in publishedChapters
                        on read.ChapterId equals chapter.ChapterId
                    group read by chapter.StoryId into g
                    select new
                    {
                        StoryId = g.Key,
                        Count = g.Count()
                    }
                )
                .ToDictionaryAsync(
                    x => x.StoryId,
                    x => x.Count);

            var likeCounts = await
                (
                    from like in _context.Like.AsNoTracking()
                    join chapter in publishedChapters
                        on like.ChapterId equals chapter.ChapterId
                    group like by chapter.StoryId into g
                    select new
                    {
                        StoryId = g.Key,
                        Count = g.Sum(x => x.LikeCount)
                    }
                )
                .ToDictionaryAsync(
                    x => x.StoryId,
                    x => x.Count);

            var savedStoryIds = (
                await _context.Libraries
                    .AsNoTracking()
                    .Where(l =>
                        l.UserId == user.Id &&
                        l.StoryId != null &&
                        l.InMyLibrary &&
                        storyIds.Contains(l.StoryId.Value))
                    .Select(l => l.StoryId!.Value)
                    .Distinct()
                    .ToListAsync()
                ).ToHashSet();

            model.Stories = entries
                .Select(entry =>
                {
                    var story = entry.Story;

                    chapterStats.TryGetValue(
                        story.StoryId,
                        out var stats);

                    return new ReadingListStoryViewModel
                    {
                        ReadingListsId =
                            readingList.ReadingListsId,

                        StoryId = story.StoryId,

                        StoryTitle = story.StoryTitle,

                        StoryDescription =
                            story.StoryDescription ?? string.Empty,

                        UserId = story.UserId,

                        Username = story.Username,

                        GenreName =
                            story.Genre?.GenreName ?? string.Empty,

                        StatusName =
                            story.Status?.StatusName ?? string.Empty,

                        Medium = story.Medium,

                        CoverImageUrl =
                            GetCoverUrl(story.Medium),

                        TotalReadCount =
                            readCounts.GetValueOrDefault(story.StoryId),

                        TotalLikeCount =
                            likeCounts.GetValueOrDefault(story.StoryId),

                        PublishedChapter =
                            stats?.ChapterCount ?? 0,

                        LastUpdated =
                            stats?.LastUpdated ?? story.PublishDate,

                        IsInMyLibrary =
                            savedStoryIds.Contains(story.StoryId)
                    };
                })
                .OrderByDescending(s => s.LastUpdated)
                .ThenBy(s => s.StoryTitle)
                .ThenBy(s => s.StoryId)
                .ToList();

            return model;
        }

        // ========================================
        // 2. Index
        // ========================================

        [HttpGet]
        public IActionResult Index()
        {
            return RedirectToAction("Index", "Library");
        }

        // ========================================
        // 3. Create Reading List
        // ========================================

        [HttpGet]
        public IActionResult Create()
        {
            return PartialView(nameof(Create), new ReadingList());
        }

        [HttpPost]
        public async Task<IActionResult> Create(string? name)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Please log in to continue."
                });
            }

            name = name?.Trim();

            if (!ModelState.IsValid ||
                string.IsNullOrWhiteSpace(name))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Reading list name cannot be empty."
                });
            }

            if (name.Length > MaxNameLength)
            {
                return BadRequest(new
                {
                    success = false,
                    message =
                        $"Reading list name cannot exceed {MaxNameLength} characters."
                });
            }

            try
            {
                await using var transaction =
                    await _context.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable);

                if (await NameExistsAsync(user.Id, name))
                {
                    return Conflict(new
                    {
                        success = false,
                        message = "Reading list name already exists."
                    });
                }

                var readingList = new ReadingList
                {
                    ReadingListsId = Guid.NewGuid(),
                    UserId = user.Id,
                    Name = name
                };

                _context.ReadingLists.Add(readingList);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new
                {
                    success = true,
                    readingListId = readingList.ReadingListsId,
                    name = readingList.Name,
                    storyCount = 0,
                    isDefault = false,
                    message = "Reading list created successfully."
                });
            }
            catch (Exception ex)
            {
                _context.ChangeTracker.Clear();

                _logger.LogError(
                    ex,
                    "Failed to create reading list for user {UserId}.",
                    user.Id);

                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to create the reading list."
                });
            }
        }

        // ========================================
        // 4. Edit Reading List
        // ========================================

        [HttpGet]
        public async Task<IActionResult> Edit(Guid id)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Challenge();
            }

            if (!ModelState.IsValid || id == Guid.Empty)
            {
                return BadRequest();
            }

            var readingList = await _context.ReadingLists
                .AsNoTracking()
                .FirstOrDefaultAsync(r =>
                    r.ReadingListsId == id &&
                    r.UserId == user.Id);

            if (readingList == null)
            {
                return NotFound();
            }

            if (user.CurrentListId == id)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "The default reading list cannot be renamed."
                });
            }

            return PartialView(nameof(Edit), readingList);
        }

        [HttpPost]
        public async Task<IActionResult> Edit(
            Guid id,
            string? name)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Please log in to continue."
                });
            }

            name = name?.Trim();

            if (!ModelState.IsValid ||
                id == Guid.Empty ||
                string.IsNullOrWhiteSpace(name) ||
                name.Length > MaxNameLength)
            {
                return BadRequest(new
                {
                    success = false,
                    message =
                        $"Please enter a valid name of up to {MaxNameLength} characters."
                });
            }

            try
            {
                await using var transaction =
                    await _context.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable);

                var readingList = await _context.ReadingLists
                    .FirstOrDefaultAsync(r =>
                        r.ReadingListsId == id &&
                        r.UserId == user.Id);

                if (readingList == null)
                {
                    return NotFound(new
                    {
                        success = false,
                        message = "Reading list not found."
                    });
                }

                if (user.CurrentListId == id)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message =
                            "The default reading list cannot be renamed."
                    });
                }

                if (await NameExistsAsync(user.Id, name, id))
                {
                    return Conflict(new
                    {
                        success = false,
                        message = "Reading list name already exists."
                    });
                }

                readingList.Name = name;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new
                {
                    success = true,
                    readingListId = id,
                    name = readingList.Name,
                    message = "Reading list updated successfully."
                });
            }
            catch (Exception ex)
            {
                _context.ChangeTracker.Clear();

                _logger.LogError(
                    ex,
                    "Failed to edit reading list {ReadingListId}.",
                    id);

                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to update the reading list."
                });
            }
        }

        // ========================================
        // 5. Delete Reading List
        // ========================================

        [HttpPost]
        public async Task<IActionResult> Delete(Guid id)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Please log in to continue."
                });
            }

            if (!ModelState.IsValid || id == Guid.Empty)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid reading list."
                });
            }

            try
            {
                await using var transaction =
                    await _context.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable);

                var readingList = await _context.ReadingLists
                    .FirstOrDefaultAsync(r =>
                        r.ReadingListsId == id &&
                        r.UserId == user.Id);

                if (readingList == null)
                {
                    return NotFound(new
                    {
                        success = false,
                        message = "Reading list not found."
                    });
                }

                if (user.CurrentListId == id)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message =
                            "The default reading list cannot be deleted."
                    });
                }

                // Protect existing Library records.
                var hasLibraryReferences =
                    await _context.Libraries.AnyAsync(l =>
                        l.ReadingListsId == id);

                if (hasLibraryReferences)
                {
                    return Conflict(new
                    {
                        success = false,
                        message =
                            "This reading list has protected library references."
                    });
                }

                // Remove relationships, not original stories.
                var entries = await _context.ReadingListStories
                    .Where(rs => rs.ReadingListId == id)
                    .ToListAsync();

                _context.ReadingListStories.RemoveRange(entries);

                _context.ReadingLists.Remove(readingList);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new
                {
                    success = true,
                    readingListId = id,
                    removedStoryCount = entries.Count,
                    message = "Reading list deleted successfully."
                });
            }
            catch (Exception ex)
            {
                _context.ChangeTracker.Clear();

                _logger.LogError(
                    ex,
                    "Failed to delete reading list {ReadingListId}.",
                    id);

                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to delete the reading list."
                });
            }
        }

        // ========================================
        // 6. Reading List Detail
        // ========================================

        [HttpGet]
        public async Task<IActionResult> ListStory(
            Guid idReadingList)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Challenge();
            }

            if (!ModelState.IsValid ||
                idReadingList == Guid.Empty)
            {
                return BadRequest();
            }

            var readingList = await _context.ReadingLists
                .AsNoTracking()
                .FirstOrDefaultAsync(r =>
                    r.ReadingListsId == idReadingList &&
                    r.UserId == user.Id);

            if (readingList == null)
            {
                return NotFound();
            }

            var model = await BuildReadingListDetailAsync(
                readingList,
                user);

            return View(model);
        }

        // ========================================
        // 7. Add Story to Reading List
        // ========================================

        [HttpPost]
        public async Task<IActionResult> AddStoryToList(
            Guid readingListId,
            Guid storyId)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Please log in to continue."
                });
            }

            if (!ModelState.IsValid ||
                readingListId == Guid.Empty ||
                storyId == Guid.Empty)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid request."
                });
            }

            try
            {
                await using var transaction =
                    await _context.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable);

                var ownsList = await _context.ReadingLists
                    .AnyAsync(r =>
                        r.ReadingListsId == readingListId &&
                        r.UserId == user.Id);

                if (!ownsList)
                {
                    return NotFound(new
                    {
                        success = false,
                        message = "Reading list not found."
                    });
                }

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

                var alreadySaved =
                    await _context.ReadingListStories
                        .AnyAsync(rs =>
                            rs.ReadingListId == readingListId &&
                            rs.StoryId == storyId);

                if (!alreadySaved)
                {
                    _context.ReadingListStories.Add(
                        new ReadingListStory
                        {
                            ReadingListId = readingListId,
                            StoryId = storyId
                        });

                    await _context.SaveChangesAsync();
                }

                var storyCount =
                    await _context.ReadingListStories
                        .CountAsync(rs =>
                            rs.ReadingListId == readingListId);

                await transaction.CommitAsync();

                return Ok(new
                {
                    success = true,
                    alreadySaved,
                    readingListId,
                    storyId,
                    storyCount,
                    message = alreadySaved
                        ? "Story is already in this reading list."
                        : "Story added successfully."
                });
            }
            catch (Exception ex)
            {
                _context.ChangeTracker.Clear();

                _logger.LogError(
                    ex,
                    "Failed to add story {StoryId} to list {ReadingListId}.",
                    storyId,
                    readingListId);

                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to add the story."
                });
            }
        }

        // ========================================
        // 8. Remove Story from Reading List
        // ========================================

        [HttpPost]
        public async Task<IActionResult> RemoveStoryFromList(
            Guid readingListId,
            Guid storyId)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Please log in to continue."
                });
            }

            if (!ModelState.IsValid ||
                readingListId == Guid.Empty ||
                storyId == Guid.Empty)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid request."
                });
            }

            try
            {
                await using var transaction =
                    await _context.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable);

                var ownsList = await _context.ReadingLists
                    .AnyAsync(r =>
                        r.ReadingListsId == readingListId &&
                        r.UserId == user.Id);

                if (!ownsList)
                {
                    return NotFound(new
                    {
                        success = false,
                        message = "Reading list not found."
                    });
                }

                var entry = await _context.ReadingListStories
                    .FirstOrDefaultAsync(rs =>
                        rs.ReadingListId == readingListId &&
                        rs.StoryId == storyId);

                var alreadyRemoved = entry == null;

                if (entry != null)
                {
                    _context.ReadingListStories.Remove(entry);

                    await _context.SaveChangesAsync();
                }

                var storyCount =
                    await _context.ReadingListStories
                        .CountAsync(rs =>
                            rs.ReadingListId == readingListId);

                var isInMyLibrary =
                    await _context.Libraries
                        .AsNoTracking()
                        .AnyAsync(l =>
                            l.UserId == user.Id &&
                            l.StoryId == storyId &&
                            l.InMyLibrary);

                await transaction.CommitAsync();

                return Ok(new
                {
                    success = true,
                    alreadyRemoved,
                    readingListId,
                    storyId,
                    storyCount,
                    isInMyLibrary,
                    message = alreadyRemoved
                        ? "Story is not in this reading list."
                        : "Story removed successfully."
                });
            }
            catch (Exception ex)
            {
                _context.ChangeTracker.Clear();

                _logger.LogError(
                    ex,
                    "Failed to remove story {StoryId} from list {ReadingListId}.",
                    storyId,
                    readingListId);

                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to remove the story."
                });
            }
        }
    }
}
