
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using System.Data;

namespace RaWMVC.Controllers
{
    [Authorize]
    public class LikeController : Controller
    {
        private readonly RaWDbContext _context;

        private readonly UserManager<RaWMVCUser> _userManager;

        public LikeController(
            RaWDbContext context,
            UserManager<RaWMVCUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleLike(Guid chapterId)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Please sign in to continue."
                });
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            try
            {
                var chapter = await _context.Chapters
                    .Include(c => c.Story)
                    .FirstOrDefaultAsync(c =>
                        c.ChapterId == chapterId &&
                        c.IsPublished &&
                        !c.IsDraft);

                if (chapter == null)
                {
                    return NotFound(new
                    {
                        success = false,
                        message = "Chapter is not available."
                    });
                }

                var existingLikes = await _context.Like
                    .Where(l =>
                        l.ChapterId == chapterId &&
                        l.UserId == user.Id)
                    .ToListAsync();

                bool isLiked = existingLikes.Count == 0;

                if (!isLiked)
                {
                    _context.Like.RemoveRange(existingLikes);
                }
                else
                {
                    _context.Like.Add(new Like
                    {
                        LikeId = Guid.NewGuid(),
                        UserId = user.Id,
                        ChapterId = chapterId,
                        LikeCount = 1
                    });

                    if (chapter.Story.UserId != user.Id)
                    {
                        _context.Notifications.Add(
                            new Notification
                            {
                                NotificationId = Guid.NewGuid(),

                                UserId = chapter.Story.UserId,

                                Username = user.UserName!,

                                Message =
                                    $"{user.UserName} liked your chapter " +
                                    $"'{chapter.ChapterTitle}' in " +
                                    $"'{chapter.Story.StoryTitle}'.",

                                Link = Url.Action(
                                    "Detail",
                                    "Chapter",
                                    new { idChapter = chapterId }),

                                CreatedDate = DateTime.UtcNow
                            });
                    }
                }

                await _context.SaveChangesAsync();

                var likeCount = await _context.Like
                    .CountAsync(l => l.ChapterId == chapterId);

                await transaction.CommitAsync();

                return Ok(new
                {
                    success = true,
                    likeCount,
                    isLiked,

                    message = isLiked
                        ? "Chapter liked successfully."
                        : "Like removed."
                });
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();

                return StatusCode(500, new
                {
                    success = false,

                    message =
                        "Unable to update your like. Please try again."
                });
            }
        }
    }
}
