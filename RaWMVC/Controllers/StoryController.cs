using RaWMVC.Seeders.Content;
using RaWMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Commons;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Enums;
using RaWMVC.ViewComponents;
using RaWMVC.ViewModels;
using System.Diagnostics.Eventing.Reader;

namespace RaWMVC.Controllers
{
    public class StoryController : Controller
    {
        private readonly UserManager<RaWMVCUser> _userManager;
        private readonly RaWDbContext _context;
        private readonly IWebHostEnvironment _environment;
        public StoryController(RaWDbContext context, IWebHostEnvironment environment, UserManager<RaWMVCUser> userManager)
        {
            _context = context;
            _environment = environment;
            _userManager = userManager;
        }
        [Authorize(Roles = "Author")]
        //=============== Index ===============//
        public async Task<IActionResult> Index()
        {
            var story = await _context.Stories
                .Include(s => s.Chapters)
                .Include(s => s.Medium)
                .OrderBy(s => s.Position)
                .ToListAsync();

            return View(story);
        }

        [Authorize(Roles = "Author")]
        //=============== Create ===============//
        public async Task<IActionResult> ReportStory()
        {
            //ViewBag.Tags = await GetTagsSelectList();
            //ViewBag.Status = await GetStatusSelectList();
            //ViewBag.Genres = await GetGenreSelectList();
            await PopulateViewBagsAsync();

            return PartialView(nameof(ReportStory));
        }

        [Authorize(Roles = "Author")]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            await PopulateViewBagsAsync();

            return PartialView("Create");
        }


        [Authorize(Roles = "Author")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(StoryViewModel storyVM)
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    TempData["Message"] = "User not logged in or content is empty.";
                    return Json(new { success = false, messageFail = "User not logged in." });
                }

                var fileImage = await SaveMedia(storyVM.CoverImage);

                if (fileImage == null)
                {
                    //ViewBag.Tags = await GetTagsSelectList();
                    //ViewBag.Status = await GetStatusSelectList();
                    //ViewBag.Genres = await GetGenreSelectList();
                    await PopulateViewBagsAsync();

                    return Json(new { success = false, messageFail = "You must add a file cover image." });
                }

                var countStory = await _context.Stories.CountAsync();
                var newStory = new Story
                {
                    StoryTitle = storyVM.StoryTitle.Trim(),
                    StoryDescription = storyVM.StoryDescription?.Trim(),
                    StatusId = storyVM.StatusId,
                    TagId = storyVM.TagId,
                    GenreId = storyVM.GenreId,
                    PublishDate = DateTime.Now,
                    UserId = user.Id,
                    Username = user.UserName,
                    MediumId = fileImage.Id,
                    Position = countStory + 1
                };
                _context.Stories.Add(newStory);
                await new NotificationService(_context, _userManager).NotifyFollowersAsync(NotificationKind.NewStory, newStory.StoryId, newStory.StoryId, user, newStory.PublishDate, newStory.StoryTitle);
                await _context.SaveChangesAsync();

                TempData["MessageSuccess"] = "Added story successfully";

                return Json(new { success = true, messageSuccess = "Added story successfully" });
            }
            catch(Exception ex)
            {

                var innerException = ex.InnerException?.Message ?? ex.Message;
                TempData["MessageFail"] = $"Failed to add story: {innerException}";

                await PopulateViewBagsAsync();

                return Json(new { success = false, messageFail = "Failed to add story.{innerException}" });
            }
        }

        [Authorize(Roles = "Author")]
        //=============== Edit ===============//
        //GET: StoryController/Edit/27
        [Authorize(Roles = "Author")]
        [HttpGet]
        public async Task<IActionResult> Edit(Guid idStory)
        {
            Console.WriteLine("========== EDIT STORY DEBUG ==========");

            Console.WriteLine($"Authenticated: {User.Identity?.IsAuthenticated}");
            Console.WriteLine($"Username: {User.Identity?.Name}");
            Console.WriteLine($"Is Author: {User.IsInRole("Author")}");
            Console.WriteLine($"User ID: {_userManager.GetUserId(User)}");

            var user = await _userManager.GetUserAsync(User);

            Console.WriteLine($"User found: {user != null}");

            if (user == null)
            {
                Console.WriteLine("ERROR: User not found.");

                return Unauthorized();
            }

Console.WriteLine("======================================");

            var story = await _context.Stories
                .Include(s => s.Chapters)
                .Include(s => s.Medium)
                .SingleOrDefaultAsync(s =>
                    s.StoryId == idStory &&
                    s.UserId == user.Id);

            if (story == null)
                return NotFound();

            var storyVM = new StoryViewModel
            {
                StoryId = story.StoryId,
                StoryTitle = story.StoryTitle,
                StoryDescription = story.StoryDescription,
                TagId = story.TagId,
                GenreId = story.GenreId,
                StatusId = story.StatusId,
                Medium = story.Medium
            };

            await PopulateViewBagsAsync();

            return PartialView("Edit", storyVM);
        }

        //POST: StoryController/Edit/12
        [Authorize(Roles = "Author")]
        [HttpPost]
        public async Task<IActionResult> Edit(StoryViewModel storyVM)
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);

                if (user == null)
                    return Unauthorized();

                var story = await _context.Stories
                    .SingleOrDefaultAsync(s =>
                        s.StoryId == storyVM.StoryId &&
                        s.UserId == user.Id);

                if (story == null)
                    return NotFound();

                if (string.IsNullOrWhiteSpace(storyVM.StoryTitle) ||
                    storyVM.StoryTitle.Trim().Length > 200)
                {
                    return Json(new
                    {
                        success = false,
                        messageFail = "Please enter a valid story title."
                    });
                }

                if (string.IsNullOrWhiteSpace(storyVM.StoryDescription) ||
                    storyVM.StoryDescription.Trim().Length > 5000)
                {
                    return Json(new
                    {
                        success = false,
                        messageFail = "Please enter a valid description."
                    });
                }

                var validGenre = await _context.Genres
                    .AnyAsync(g => g.GenreId == storyVM.GenreId);

                var validTag = await _context.Tags
                    .AnyAsync(t => t.TagId == storyVM.TagId);

                var validStatus = await _context.Status
                    .AnyAsync(s => s.StatusId == storyVM.StatusId);

                if (!validGenre || !validTag || !validStatus)
                {
                    return Json(new
                    {
                        success = false,
                        messageFail = "Invalid category, tag or status."
                    });
                }

                // Chỉ lưu ảnh khi người dùng chọn ảnh mới.
                if (storyVM.CoverImage != null &&
                    storyVM.CoverImage.Length > 0)
                {
                    var fileImage = await SaveMedia(
                        storyVM.CoverImage);

                    if (fileImage == null)
                    {
                        return Json(new
                        {
                            success = false,
                            messageFail = "Unable to save the cover image."
                        });
                    }

                    story.MediumId = fileImage.Id;
                }

                // Nếu không chọn ảnh mới,
                // MediumId hiện tại được giữ nguyên.

                story.StoryTitle = storyVM.StoryTitle.Trim();
                story.StoryDescription = storyVM.StoryDescription.Trim();
                story.GenreId = storyVM.GenreId;
                story.TagId = storyVM.TagId;
                story.StatusId = storyVM.StatusId;

                await _context.SaveChangesAsync();

                TempData["MessageSuccess"] =
                    "Your story has been updated successfully.";

                return Json(new
                {
                    success = true,
                    messageSuccess = "Story edited successfully."
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);

                return Json(new
                {
                    success = false,
                    messageFail = "Failed to edit story."
                });
            }
        }

        [Authorize(Roles = "Author")]
        //=============== Delete ===============//
        // POST: StoryController/Delete/5
        [HttpPost]
        public async Task<ActionResult> Delete(Guid idStory)
        {
            var story = false;
            var message = "Not yet implemented!!!";
            try
            {
                //=== Predicate/delgate ===//
                var storyVM = await _context.Stories
                    .Where(t => t.StoryId.Equals(idStory))
                    .SingleOrDefaultAsync();

                if (storyVM != null)
                {
                    //=== Decreasement Position ===//
                    var currentPosition = storyVM.Position;
                    var listStory = await _context.Stories
                        .Where(x => x.Position > currentPosition)
                        .ToListAsync();

                    if (listStory != null && listStory.Count > 0)
                    {
                        foreach (var item in listStory)
                        {
                            item.Position -= 1;
                        }
                    }
                    //=== Remove Status ====//
                    _context.Stories.Remove(storyVM);
                }
                await _context.SaveChangesAsync();

                story = true;
            }
            catch
            {
                message = "Execution error!!!";
            }

            return Json(new { story, message });
        }

        [Authorize(Roles = "Author")]
        public IActionResult ReloadStoryList()
        {

            return ViewComponent(nameof(StoryList));
        }
        //=============== Detail ===============//
        public async Task<IActionResult> Detail(Guid idStory)
        {
            // 1. Get story information
            var story = await _context.Stories
                .AsNoTracking()
                .Include(s => s.Chapters)
                .Include(s => s.Medium)
                .Include(s => s.Status)
                .Include(s => s.Genre)
                .Include(s => s.Tag)
                .FirstOrDefaultAsync(s => s.StoryId == idStory);

            if (story == null)
                return NotFound();

            // 2. Get published chapters
            var publishedChapters = story.Chapters
                .Where(c => c.IsPublished && !c.IsDraft)
                .OrderBy(c => c.Position)
                .ThenBy(c => c.ChapterId)
                .ToList();

            var chapterIds = publishedChapters
                .Select(c => c.ChapterId)
                .ToList();

            // 3. Calculate real statistics
            var totalReadCount = await _context.ChapterReadCounts
                .CountAsync(c => chapterIds.Contains(c.ChapterId));

            var totalLikeCount = await _context.Like
                .CountAsync(l => chapterIds.Contains(l.ChapterId));

            var lastUpdated = publishedChapters.Any()
                ? publishedChapters.Max(c => c.PublishDate)
                : story.PublishDate;

            // 4. Get author and current user
            var user = await _userManager.GetUserAsync(User);

            var author = await _userManager
                .FindByIdAsync(story.UserId);

            var readingLists = new List<ReadingList>();

            Guid currentListId = Guid.Empty;

            bool isInMyLibrary = false;

            var savedReadingListIds = new List<Guid>();

            // 5. Get personal reading lists
            if (user != null)
            {
                readingLists = await _context.ReadingLists
                    .Where(r => r.UserId == user.Id)
                    .Select(r => new ReadingList
                    {
                        ReadingListsId = r.ReadingListsId,
                        Name = r.Name
                    })
                    .ToListAsync();

                currentListId = readingLists
                    .FirstOrDefault(r => r.Name == "Current List")
                    ?.ReadingListsId ?? Guid.Empty;

                // Check My Library
                isInMyLibrary = await _context.Libraries
                    .AnyAsync(l =>
                        l.UserId == user.Id &&
                        l.StoryId == idStory &&
                        l.InMyLibrary);

                // Get user's reading list IDs
                var userReadingListIds = readingLists
                    .Select(r => r.ReadingListsId)
                    .ToList();

                // Check saved reading lists
                savedReadingListIds = await _context.ReadingListStories
                    .Where(r =>
                        r.StoryId == idStory &&
                        userReadingListIds.Contains(r.ReadingListId))
                    .Select(r => r.ReadingListId)
                    .ToListAsync();
            }

            // 6. Get suggested stories
            var suggestedStories = await _context.Stories
                .AsNoTracking()
                .Where(s => s.StoryId != idStory)
                .OrderByDescending(s => s.GenreId == story.GenreId)
                .ThenByDescending(s => s.PublishDate)
                .ThenBy(s => s.StoryId)
                .Take(4)
                .Select(s => new StoryViewModel
                {
                    StoryId = s.StoryId,
                    StoryTitle = s.StoryTitle,
                    StoryDescription = s.StoryDescription,
                    Username = s.Username,

                    GenreName = s.Genre.GenreName,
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

                    Medium = s.Medium == null
                        ? null!
                        : new Medium
                        {
                            FileName = s.Medium.FileName,
                            Extension = s.Medium.Extension
                        }
                })
                .ToListAsync();

            // 7. Build StoryViewModel
            var storyVM = new StoryViewModel
            {
                StoryId = story.StoryId,
                StoryTitle = story.StoryTitle,
                StoryDescription = story.StoryDescription,

                UserId = story.UserId,
                Username = story.Username,

                ProfilePicture = string.IsNullOrWhiteSpace(
                    author?.ProfilePicture)
                    ? "~/assets/img/default_avatar.jpg"
                    : author.ProfilePicture,

                PublishDate = story.PublishDate,
                LastUpdated = lastUpdated,

                TotalReadCount = totalReadCount,
                TotalLikeCount = totalLikeCount,
                PublishedChapter = publishedChapters.Count,

                GenreId = story.GenreId,
                GenreName = story.Genre.GenreName,

                TagId = story.TagId,
                TagName = story.Tag.TagName,

                StatusId = story.StatusId,
                StatusName = story.Status.StatusName,

                Medium = story.Medium!,

                ReadingLists = readingLists,
                CurrentListId = currentListId,

                IsInMyLibrary = isInMyLibrary,
                SavedReadingListIds = savedReadingListIds,

                SuggestedStories = suggestedStories,

                Chapters = publishedChapters
                    .Select(c => new ChapterViewModel
                    {
                        ChapterId = c.ChapterId,
                        ChapterTitle = c.ChapterTitle,
                        Position = c.Position,
                        PublishDate = c.PublishDate,
                        IsPublished = c.IsPublished,
                        IsDraft = c.IsDraft
                    })
                    .ToList()
            };

            return View(storyVM);
        }

        [Authorize(Roles = "Author")]
        //=============== List Chapter ===============//
        public async Task<IActionResult> ListChapter(Guid idStory)
        {
            if (idStory == Guid.Empty)
            {
                return BadRequest("Invalid story ID.");
            }

            var story = await _context.Stories
                .Include(s => s.Chapters)
                .Where(s => s.StoryId.Equals(idStory))
                .Select(s => new StoryViewModel
                {
                    StoryId = s.StoryId,
                    StoryTitle = s.StoryTitle,
                    Chapters = s.Chapters.Select(c => new ChapterViewModel
                    {
                        ChapterId = c.ChapterId,
                        ChapterTitle = c.ChapterTitle,
                        Position = c.Position,
                        PublishDate = c.PublishDate,
                    }).ToList()
                }).FirstOrDefaultAsync();

            if (story == null) return BadRequest();

            return View(story); 
        }

        //=============== Get Data List ===============//
        private async Task<SelectList> GetTagsSelectList()
        {
            var listTag = await _context.Tags
                .Select(t => new
                {
                    TagId = t.TagId,
                    TagName = t.TagName,
                })
                .ToListAsync();
            return new SelectList(listTag, "TagId", "TagName");
        }
        private async Task<SelectList> GetStatusSelectList()
        {
            var listStatus = await _context.Status
                .Select(s => new
                {
                    StatusId = s.StatusId,
                    StatusName = s.StatusName,
                })
                .ToListAsync();
            return new SelectList(listStatus, "StatusId", "StatusName");
        }
        private async Task<SelectList> GetGenreSelectList()
        {
            var listGenre = await _context.Genres
                .Select(t => new
                {
                    GenreId = t.GenreId,
                    GenreName = t.GenreName,
                })
                .ToListAsync();
            return new SelectList(listGenre, "GenreId", "GenreName");
        }
        private async Task PopulateViewBagsAsync()
        {
            ViewBag.Tags = await GetTagsSelectList();
            ViewBag.Status = await GetStatusSelectList();
            ViewBag.Genres = await GetGenreSelectList();
        }

        //=============== Save Media ===============//
        private async Task<Medium> SaveMedia(IFormFile? file)
        {
            bool isOk = false;
            if (file == null || file.Length == 0)
            {
                TempData["Message"] = "You must to add file cover image";
                return null;
            }

            var fileGuidName = Guid.NewGuid().ToString();
            var fileName = "";
            var fileExtension = "";
            var fileNameString = file.FileName;

            if (string.IsNullOrEmpty(fileNameString))
            {
                TempData["Message"] = "Invalid file name.";
                return null;
            }

            try
            {
                string[] arrayExtension = fileNameString.Split('.');
                var fullFileName = "";
                if (arrayExtension != null && arrayExtension.Length > 0)
                {
                    for (int i = 0; i < arrayExtension.Length; i++)
                    {
                        var ext = arrayExtension[i];
                        if (Constants.Invalid_Extenstion.Contains(ext))
                        {
                            return null;
                        }
                    }
                    fileName = arrayExtension[0];
                    fileExtension = arrayExtension[arrayExtension.Length - 1].ToLowerInvariant();
                    //=== Check if the file is valid ===//
                    if (!Constants.Valid_Extenstion.Contains(fileExtension))
                    {
                        return null;
                    }
                    fullFileName = fileGuidName + "." + fileExtension;
                }
                var webRoot = _environment.WebRootPath.Normalize();
                var physicalMusicPath = Path.Combine(webRoot, "storyImg/");

                if (!Directory.Exists(physicalMusicPath))
                {
                    Directory.CreateDirectory(physicalMusicPath);
                }
                var physicalPath = Path.Combine(physicalMusicPath, fullFileName);
                using (var stream = System.IO.File.Create(physicalPath))
                {
                    await file.CopyToAsync(stream);
                }
                // === Tạo media ===//
                var count = await _context.Media.CountAsync();
                var newMedium = new Medium
                {
                    Name = fileName,//Tên tìm kiếm
                    FileName = fileGuidName,// Tên lưu trữ
                    Extension = fileExtension,
                    Type = MediaTypeEnum.Audio,
                    Position = count + 1,
                };
                _context.Media.Add(newMedium);
                isOk = true;
                return newMedium;
            }
            catch
            {
            }
            return null;
        }
    }
}
