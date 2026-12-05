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

        [HttpPost]
        public async Task<IActionResult> Create(string content)
        {
            if (string.IsNullOrEmpty(content))
            {
                return Json(new { success = false, message = "Post content cannot be empty." });
            }

            var user = await _userManager.GetUserAsync(User);
            var post = new Post
            {
                PostId = Guid.NewGuid(),
                UserId = user.Id,
                Username = user.UserName,
                ProfilePicture = user.ProfilePicture,
                PostContent = content,
                CreateOn = DateTime.Now
            };

            _context.Posts.Add(post);
            await _context.SaveChangesAsync();

            // Get all followers of the user
            var followers = await _context.Follows
               .Where(f => f.FolloweeId.ToString() == user.Id)
               .Select(f => f.FollowerId)
               .ToListAsync();

            // Create the profile link
            var profileLink = Url.Action("Index", "Profile", new { userId = post.UserId }, Request.Scheme);

            // Prepare notifications for followers
            foreach (var followerId in followers)
            {
                var notification = new Notification
                {
                    UserId = followerId.ToString(),
                    Username = user.UserName,
                    Message = $"{user.UserName} has posted a new update.",
                    Link = profileLink,
                    CreatedDate = DateTime.Now
                };

                _context.Notifications.Add(notification); // Add notification to the context
            }

            await _context.SaveChangesAsync(); // Save all changes, including notifications

            return Json(new { success = true, message = "The post has been posted on your profile." });
        }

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

            if (content.Length > 1000)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Comment cannot exceed 1000 characters."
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

            if (chapter.Story.UserId != user.Id)
            {
                _context.Notifications.Add(new Notification
                {
                    NotificationId = Guid.NewGuid(),

                    UserId = chapter.Story.UserId,

                    Username = user.UserName!,

                    Message =
                        $"{user.UserName} commented on your chapter " +
                        $"'{chapter.ChapterTitle}'.",

                    Link = Url.Action(
                        "Detail",
                        "Chapter",
                        new { idChapter = chapterId }),

                    CreatedDate = DateTime.UtcNow
                });
            }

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
