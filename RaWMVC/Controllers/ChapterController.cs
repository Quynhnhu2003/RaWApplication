using RaWMVC.Seeders.Content;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.ViewComponents;
using RaWMVC.ViewModels;
using System.Security.Claims;
using RaWMVC.Services;

namespace RaWMVC.Controllers
{
    [AutoValidateAntiforgeryToken]
    public class ChapterController : Controller
    {
        private readonly RaWDbContext _context;
        private readonly UserManager<RaWMVCUser> _userManager;
        public ChapterController(RaWDbContext context, UserManager<RaWMVCUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [Authorize(Roles = "Author, Admintrator")]
        //=============== Create ===============//
        public async Task<IActionResult> Create(Guid idStory)
        {
            var owner = await _userManager.GetUserAsync(User);
            if (owner == null) return Unauthorized();
            if (!await _context.Stories.AnyAsync(s => s.StoryId == idStory && s.UserId == owner.Id)) return NotFound();
            var ChapterVM = new ChapterViewModel
            {
                StoryId = idStory,
                ChapterId = Guid.NewGuid()
            };
            return View(ChapterVM);
        }

        [Authorize(Roles = "Author, Admintrator")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ChapterViewModel ChapterVM, bool isPublish)
        {
            if (ChapterVM.ChapterId == Guid.Empty || string.IsNullOrWhiteSpace(ChapterVM.ChapterTitle) || ChapterVM.ChapterTitle.Trim().Length > 75 || (ChapterVM.ChapterContent?.Length ?? 0) > 1000000)
                return Json(new { success = false, message = "Invalid chapter title or content length." });
            try
            {
                // var countChap = await _context.Chapters.CountAsync();

                // Check if the story exists
                var author = await _userManager.GetUserAsync(User);
                if (author == null) return Unauthorized();
                var story = await _context.Stories.SingleOrDefaultAsync(s => s.StoryId == ChapterVM.StoryId && s.UserId == author.Id);
                if (story == null)
                {
                    return Json(new { success = false, message = "Story not found." });
                }

                var existing = await _context.Chapters.AsNoTracking().SingleOrDefaultAsync(c => c.ChapterId == ChapterVM.ChapterId);
                if (existing != null)
                {
                    if (existing.StoryId != story.StoryId) return Conflict();
                    TempData["MessageSuccess"] = "Chapter already saved.";
                    return Json(new { success = true, redirectUrl = Url.Action("ListChapter", "Story", new { idStory = story.StoryId }) });
                }
                var maxPosition = await _context.Chapters
                    .Where(c => c.StoryId == ChapterVM.StoryId)
                    .MaxAsync(c => (int?)c.Position) ?? 0;

                var Chapter = new Chapter
                {
                    ChapterId = ChapterVM.ChapterId,
                    ChapterTitle = ChapterVM.ChapterTitle.Trim(),
                    ChapterContent = ChapterContentSanitizer.Sanitize(ChapterVM.ChapterContent),
                    Position = maxPosition + 1,
                    PublishDate = DateTime.Now,
                    StoryId = ChapterVM.StoryId,
                    IsPublished = isPublish,
                    IsDraft = !isPublish // Nếu không xuất bản, đánh dấu là draft
                };

                _context.Chapters.Add(Chapter);
                if (isPublish) await new NotificationService(_context, _userManager).NotifyFollowersAsync(NotificationKind.NewChapter, Chapter.ChapterId, Chapter.ChapterId, author, Chapter.PublishDate, story.StoryTitle, Chapter.ChapterTitle);
                await _context.SaveChangesAsync();

                TempData["MessageSuccess"] = isPublish ? "Chapter published successfully." : "Chapter saved as draft successfully.";
                return Json(new { success = true, redirectUrl = Url.Action("ListChapter", "Story", new { idStory = story.StoryId }) });
            }
            catch (Exception)
            {
                // Log exception (ex) if needed
                return Json(new { success = false, message = "An error occurred while adding the Chapter." });
            }
        }

        [Authorize(Roles = "Author, Admintrator")]
        //=============== Edit ===============//
        //GET: Chapter/Edit/idStory=?123
        public async Task<IActionResult> Edit(Guid idChapter)
        {
            var owner = await _userManager.GetUserAsync(User);
            if (owner == null) return Unauthorized();
            var chapter = await _context.Chapters
                .Where(c => c.ChapterId.Equals(idChapter) && c.Story.UserId == owner.Id)
                .SingleOrDefaultAsync();

            if (chapter == null) return BadRequest();

            var chapterVM = new ChapterViewModel
            {
                ChapterId = chapter.ChapterId,
                ChapterTitle = chapter.ChapterTitle.Trim(),
                ChapterContent = ChapterContentSanitizer.Sanitize(chapter.ChapterContent),
                PublishDate = chapter.PublishDate,
                StoryId = chapter.StoryId,
                IsPublished = chapter.IsPublished,
                IsDraft = chapter.IsDraft
            };

            return View(nameof(Edit), chapterVM);
        }

        [Authorize(Roles = "Author, Admintrator")]
        //POST: Chapter/Edit/idStory=?123
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(ChapterViewModel chapterVM, bool isPublish)
        {
            if (string.IsNullOrWhiteSpace(chapterVM.ChapterTitle) || chapterVM.ChapterTitle.Trim().Length > 75 || (chapterVM.ChapterContent?.Length ?? 0) > 1000000)
                return Json(new { success = false, message = "Invalid chapter title or content length." });
            var author = await _userManager.GetUserAsync(User);
            if (author == null) return Unauthorized();
            await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var chapter = await _context.Chapters.Include(c => c.Story).SingleOrDefaultAsync(c => c.ChapterId == chapterVM.ChapterId && c.Story.UserId == author.Id);
            if (chapter == null) return NotFound();

            chapter.ChapterTitle = chapterVM.ChapterTitle.Trim();
            chapter.ChapterContent = ChapterContentSanitizer.Sanitize(chapterVM.ChapterContent);
            var newlyPublished = isPublish && (!chapter.IsPublished || chapter.IsDraft);
            if (newlyPublished) chapter.PublishDate = DateTime.Now;
            chapter.IsPublished = isPublish; // Thiết lập trạng thái xuất bản
            chapter.IsDraft = !isPublish;

            if (newlyPublished) await new NotificationService(_context, _userManager).NotifyFollowersAsync(NotificationKind.NewChapter, chapter.ChapterId, chapter.ChapterId, author, chapter.PublishDate, chapter.Story.StoryTitle, chapter.ChapterTitle);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["MessageSuccess"] = "Chapter updated successfully.";
            return Json(new { success = true, redirectUrl = Url.Action("ListChapter", "Story", new { idStory = chapter.StoryId }) });
        }

        [Authorize(Roles = "Author, Admintrator")]
        //=============== Delete ===============//
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Delete(Guid idChapter)
        {
            var owner = await _userManager.GetUserAsync(User);
            if (owner == null) return Unauthorized();
            var Chapter = false;
            var message = "Not yet implemented!!!";
            try
            {
                //=== Predicate/delgate ===//
                var ChapterVM = await _context.Chapters
                    .Where(t => t.ChapterId.Equals(idChapter) && t.Story.UserId == owner.Id)
                    .SingleOrDefaultAsync();

                if (ChapterVM == null) return NotFound();
                if (ChapterVM != null)
                {
                    //=== Decreasement Position ===//
                    var currentPosition = ChapterVM.Position;

                    var listChapter = await _context.Chapters
                        .Where(x => x.StoryId == ChapterVM.StoryId
                                && x.Position > currentPosition)
                        .ToListAsync();

                    if (listChapter != null && listChapter.Count > 0)
                    {
                        foreach (var item in listChapter)
                        {
                            item.Position -= 1;
                        }
                    }
                    //=== Remove Status ====//
                    _context.Chapters.Remove(ChapterVM);
                }
                await _context.SaveChangesAsync();

                Chapter = true;
            }
            catch
            {
                message = "Execution error!!!";
            }

            return Json(new { Chapter, message });
        }
        [Authorize(Roles = "Author, Admintrator")]
        [HttpGet]
        public async Task<IActionResult> ReloadChapterList(Guid idStory)
        {
            var owner = _userManager.GetUserId(User);
            if (owner == null) return Unauthorized();
            if (!await _context.Stories.AnyAsync(s => s.StoryId == idStory && s.UserId == owner)) return NotFound();
            return ViewComponent(nameof(ChapterList), new { idStory });
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Detail(Guid idChapter)
        {
            // 1. Retrieve published chapter

            var chapter = await _context.Chapters
                .AsNoTracking()
                .Include(c => c.Story)
                .FirstOrDefaultAsync(c =>
                    c.ChapterId == idChapter &&
                    c.IsPublished &&
                    !c.IsDraft);

            if (chapter == null)
                return NotFound();

            var story = chapter.Story;

            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Challenge();

            var author = await _userManager.FindByIdAsync(
                story.UserId);

            // 2. Retrieve published chapters

            var chapters = await _context.Chapters
                .AsNoTracking()
                .Where(c =>
                    c.StoryId == story.StoryId &&
                    c.IsPublished &&
                    !c.IsDraft)
                .OrderBy(c => c.Position)
                .ThenBy(c => c.ChapterId)
                .Select(c => new ChapterViewModel
                {
                    ChapterId = c.ChapterId,
                    ChapterTitle = c.ChapterTitle,
                    Position = c.Position,
                    StoryId = c.StoryId,
                    PublishDate = c.PublishDate,
                    IsPublished = c.IsPublished,
                    IsDraft = c.IsDraft
                })
                .ToListAsync();

            // 3. Previous and next chapter

            var currentIndex = chapters.FindIndex(
                c => c.ChapterId == idChapter);

            if (currentIndex < 0)
                return NotFound();

            Guid? previousChapterId = currentIndex > 0
                ? chapters[currentIndex - 1].ChapterId
                : null;

            Guid? nextChapterId = currentIndex < chapters.Count - 1
                ? chapters[currentIndex + 1].ChapterId
                : null;

            // 4. Record chapter read

            var chapterRead = new ChapterReadCount
            {
                ChapterReadId = Guid.NewGuid(),
                ChapterId = idChapter,
                UserId = user.Id,
                ReadDate = DateTime.UtcNow
            };

            await using (var readTransaction =
            await _context.Database.BeginTransactionAsync())
            {
                _context.ChapterReadCounts.Add(chapterRead);

                await _context.SaveChangesAsync();

                await _context.Chapters
                    .Where(c => c.ChapterId == idChapter)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(
                            c => c.ReadCount,
                            c => c.ReadCount + 1));

                await readTransaction.CommitAsync();
            }

            // 5. Real statistics

            var totalReadCount = await _context.ChapterReadCounts
                .CountAsync(r => r.ChapterId == idChapter);

            var likeCount = await _context.Like
                .CountAsync(l => l.ChapterId == idChapter);

            var isLiked = await _context.Like
                .AnyAsync(l =>
                    l.ChapterId == idChapter &&
                    l.UserId == user.Id);

            // 6. Comments

            var comments = await _context.Comments
                .AsNoTracking()
                .Where(c => c.ChapterId == idChapter)
                .OrderByDescending(c => c.CreateAt)
                .ThenBy(c => c.CommentId)
                .ToListAsync();

            var commenterIds = comments
                .Select(c => c.UserId)
                .Distinct()
                .ToList();

            var commenterProfiles = await _userManager.Users
                .Where(u => commenterIds.Contains(u.Id))
                .Select(u => new
                {
                    u.Id,
                    u.ProfilePicture
                })
                .ToListAsync();

            var commentAvatars = commenterProfiles
                .ToDictionary(
                    u => u.Id,
                    u => string.IsNullOrWhiteSpace(u.ProfilePicture)
                        ? "/assets/img/default_avatar.jpg"
                        : u.ProfilePicture!);

            // 7. Suggested stories

            var suggestedStories = await _context.Stories
                .AsNoTracking()
                .Where(s =>
                    s.StoryId != story.StoryId &&
                    s.Chapters.Any(c =>
                        c.IsPublished && !c.IsDraft))
                .OrderByDescending(s => s.GenreId == story.GenreId)
                .ThenByDescending(s => s.PublishDate)
                .ThenBy(s => s.StoryId)
                .Take(3)
                .Select(s => new StoryViewModel
                {
                    StoryId = s.StoryId,
                    StoryTitle = s.StoryTitle,
                    StoryDescription = s.StoryDescription,
                    Username = s.Username,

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

            // 8. Build view model

            var commentVM = new CommentViewModel
            {
                ChapterId = idChapter,
                Comments = comments
            };

            var chapterDetailVM = new ChapterDetailViewModel
            {
                ChapterId = chapter.ChapterId,

                Chapter = new ChapterViewModel
                {
                    ChapterId = chapter.ChapterId,
                    ChapterTitle = chapter.ChapterTitle,
                    ChapterContent = ChapterContentSanitizer.Sanitize(chapter.ChapterContent),
                    Position = chapter.Position,
                    PublishDate = chapter.PublishDate,
                    StoryId = chapter.StoryId,
                    IsPublished = chapter.IsPublished,
                    IsDraft = chapter.IsDraft,
                    UserId = story.UserId,
                    Username = story.Username,
                    Comments = comments
                },

                StoryId = story.StoryId,
                StoryTitle = story.StoryTitle,

                UserId = story.UserId,
                Username = story.Username,

                ProfilePicture =
                    string.IsNullOrWhiteSpace(author?.ProfilePicture)
                        ? "/assets/img/default_avatar.jpg"
                        : author.ProfilePicture,

                CurrentUserId = user.Id,

                IsAdministrator = User.IsInRole("Admintrator"),

                Chapters = chapters,
                PreviousChapterId = previousChapterId,
                NextChapterId = nextChapterId,

                CurrentChapterNumber = currentIndex + 1,
                TotalChapters = chapters.Count,

                TotalReadCount = totalReadCount,
                LikeCount = likeCount,
                CommentCount = comments.Count,
                IsLiked = isLiked,

                Comments = commentVM,
                CommentVM = commentVM,
                CommentAvatars = commentAvatars,

                SuggestedStories = suggestedStories
            };

            ViewBag.ChapterId = idChapter;

            return View(chapterDetailVM);
        }


        public int GetTotalReadCount(Guid idChapter)
        {
            return _context.ChapterReadCounts.Count(cr => cr.ChapterId == idChapter);
        }
    }
}
