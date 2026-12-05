using RaWMVC.Seeders.Content;
using RaWMVC.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.ViewComponents;
using RaWMVC.ViewModels;
using System.Composition;
using Microsoft.AspNetCore.Authorization;

namespace RaWMVC.Controllers
{
    public class CommentController : Controller
    {
        private RaWDbContext _context;
        private UserManager<RaWMVCUser> _userManager;

        public CommentController(RaWDbContext context, UserManager<RaWMVCUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(string content) => StatusCode(410, new { success = false, message = "Use the Community post form." });

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(Guid idComment, Guid chapterId)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Unauthorized(new
                {
                    success = false,
                    isDeleted = false,
                    message = "Please sign in to continue."
                });
            }

            var comment = await _context.Comments
                .FirstOrDefaultAsync(c =>
                    c.CommentId == idComment &&
                    c.ChapterId == chapterId);

            if (comment == null)
            {
                return NotFound(new
                {
                    success = false,
                    isDeleted = false,
                    message = "Comment not found."
                });
            }

            bool isOwner = comment.UserId == user.Id;

            bool isAdmin = User.IsInRole("Admintrator");

            if (!isOwner && !isAdmin)
            {
                return StatusCode(403, new
                {
                    success = false,
                    isDeleted = false,

                    message =
                        "You do not have permission to delete this comment."
                });
            }

            _context.Comments.Remove(comment);

            await _context.SaveChangesAsync();

            var commentCount = await _context.Comments
                .CountAsync(c => c.ChapterId == chapterId);

            return Ok(new
            {
                success = true,
                isDeleted = true,
                message = "Comment deleted successfully.",
                chapterId,
                commentCount
            });
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateChapterComment(Guid chapterId, string? content)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Please sign in to comment."
                });
            }

            content = content?.Trim();

            if (string.IsNullOrWhiteSpace(content))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Comment cannot be empty."
                });
            }

            if (content.Length > 300)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Comment cannot exceed 300 characters."
                });
            }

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

            var comment = new Comment
            {
                CommentId = Guid.NewGuid(),
                ChapterId = chapterId,
                UserId = user.Id,
                Username = user.UserName!,
                CommentContent = content,
                CreateAt = DateTime.UtcNow
            };

            _context.Comments.Add(comment);

            await new NotificationService(_context, _userManager).AddAsync(NotificationKind.ChapterComment, comment.CommentId, chapterId, user, chapter.Story.UserId, comment.CreateAt, chapter.Story.StoryTitle, chapter.ChapterTitle);

            await _context.SaveChangesAsync();

            var commentCount = await _context.Comments
                .CountAsync(c => c.ChapterId == chapterId);

            return Ok(new
            {
                success = true,
                message = "Comment posted successfully.",
                commentCount,

                comment = new
                {
                    comment.CommentId,
                    comment.UserId,
                    comment.Username,
                    comment.CommentContent,
                    comment.CreateAt,

                    profilePicture =
                        string.IsNullOrWhiteSpace(user.ProfilePicture)
                            ? "/assets/img/default_avatar.jpg"
                            : user.ProfilePicture
                }
            });
        }
    }
}
