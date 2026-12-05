using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.ViewModels;
using System.Security.Claims;

namespace RaWMVC.Controllers
{
    [Authorize]
    public class LibraryController : Controller
    {
        private readonly RaWDbContext _context;
        private readonly ILogger _logger;
        private readonly UserManager<RaWMVCUser> _userManager;

        public LibraryController(RaWDbContext context, UserManager<RaWMVCUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            // Check if Libraries DbSet is initialized
            if (_context.Libraries == null)
            {
                throw new Exception("Libraries table is not initialized in the DbContext");
            }

            // Eagerly load related entities like Story and Medium
            var libraries = await _context.Libraries
                .Where(l => l.UserId == user.Id)
                .Include(l => l.Story)
                .ThenInclude(s => s.Medium)
                .ToListAsync();

            return View(libraries);
        }

        [HttpPost]
        public async Task<IActionResult> AddStory(
            Guid storyId,
            bool addToLibrary = true,
            Guid? readingListId = null)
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

            // Get user's reading lists
            var userReadingLists = await _context.ReadingLists
                .Where(r => r.UserId == user.Id)
                .ToListAsync();

            var currentList = userReadingLists
                .FirstOrDefault(r => r.Name == "Current List");

            // Validate selected reading list
            if (readingListId.HasValue &&
                !userReadingLists.Any(r =>
                    r.ReadingListsId == readingListId.Value))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid reading list."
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

            if (addToLibrary && currentList == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Your default library is unavailable."
                });
            }

            bool changed = false;

            // ========================================
            // Add to My Library
            // ========================================

            if (addToLibrary)
            {
                var libraryEntry = await _context.Libraries
                    .Where(l =>
                        l.StoryId == storyId &&
                        l.UserId == user.Id)
                    .OrderByDescending(l => l.InMyLibrary)
                    .FirstOrDefaultAsync();

                if (libraryEntry == null)
                {
                    var newLibraryEntry = new Library
                    {
                        Id = Guid.NewGuid().ToString(),
                        StoryId = storyId,
                        UserId = user.Id,
                        ReadingListsId = currentList!.ReadingListsId,
                        InMyLibrary = true,
                        IsInReadingList = false
                    };

                    _context.Libraries.Add(newLibraryEntry);

                    changed = true;
                }
                else if (!libraryEntry.InMyLibrary)
                {
                    libraryEntry.InMyLibrary = true;

                    changed = true;
                }
            }

            // ========================================
            // Add to selected reading list
            // ========================================

            if (readingListId.HasValue)
            {
                var exists = await _context.ReadingListStories
                    .AnyAsync(r =>
                        r.StoryId == storyId &&
                        r.ReadingListId == readingListId.Value);

                if (!exists)
                {
                    _context.ReadingListStories.Add(
                        new ReadingListStory
                        {
                            StoryId = storyId,
                            ReadingListId = readingListId.Value
                        });

                    changed = true;
                }
            }

            await _context.SaveChangesAsync();

            // ========================================
            // Return actual saved state
            // ========================================

            var isInMyLibrary = await _context.Libraries
                .AnyAsync(l =>
                    l.UserId == user.Id &&
                    l.StoryId == storyId &&
                    l.InMyLibrary);

            var userReadingListIds = userReadingLists
                .Select(r => r.ReadingListsId)
                .ToList();

            var savedReadingListIds = await _context.ReadingListStories
                .Where(r =>
                    r.StoryId == storyId &&
                    userReadingListIds.Contains(r.ReadingListId))
                .Select(r => r.ReadingListId)
                .ToListAsync();

            return Ok(new
            {
                success = true,
                alreadySaved = !changed,
                isInMyLibrary,
                savedReadingListIds,

                message = changed
                    ? "Story saved successfully!"
                    : "This story is already saved."
            });
        }


        [HttpPost]
        public async Task<IActionResult> RemoveFromLibrary(Guid storyId)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var libraryEntry = await _context.Libraries
                .FirstOrDefaultAsync(l =>
                    l.StoryId == storyId &&
                    l.UserId == user.Id &&
                    l.InMyLibrary);

            if (libraryEntry != null)
            {
                libraryEntry.InMyLibrary = false; // Mark as not in library
                                                  // You may also want to check if you need to remove it from the reading list
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("Index");
        }
    }
}
