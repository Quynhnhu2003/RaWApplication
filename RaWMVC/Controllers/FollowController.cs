using RaWMVC.Seeders.Content;
using RaWMVC.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using System.Data;

namespace RaWMVC.Controllers
{
    [Authorize]
    public class FollowController : Controller
    {
        private readonly RaWDbContext _context;
        private readonly UserManager<RaWMVCUser> _userManager;

        public FollowController(RaWDbContext context, UserManager<RaWMVCUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleFollow(string followeeId)
        {
            var currentUser = await _userManager.GetUserAsync(User);

            if (currentUser == null)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Please sign in first."
                });
            }

            if (!Guid.TryParse(currentUser.Id, out var followerGuid) ||
                !Guid.TryParse(followeeId, out var followeeGuid))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid user ID."
                });
            }

            if (followerGuid == followeeGuid)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "You cannot follow yourself."
                });
            }

            var followee = await _userManager.FindByIdAsync(followeeId);

            if (followee == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "User not found."
                });
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            try
            {
                var existingFollows = await _context.Follows
                    .Where(f =>
                        f.FollowerId == followerGuid &&
                        f.FolloweeId == followeeGuid)
                    .ToListAsync();

                bool isFollowing;

                if (existingFollows.Count > 0)
                {
                    _context.Follows.RemoveRange(existingFollows);

                    isFollowing = false;
                }
                else
                {
                    var follow = new Follow
                    {
                        Id = Guid.NewGuid(),
                        FollowerId = followerGuid,
                        FolloweeId = followeeGuid,
                        FollowedOn = DateTime.Now
                    };
                    _context.Follows.Add(follow);
                    await new NotificationService(_context, _userManager).AddAsync(NotificationKind.NewFollower, follow.Id, followerGuid, currentUser, followee.Id, follow.FollowedOn, oncePerTarget: true);

                    isFollowing = true;
                }

                await _context.SaveChangesAsync();

                var followersCount = await _context.Follows
                    .CountAsync(f => f.FolloweeId == followeeGuid);

                await transaction.CommitAsync();

                return Ok(new
                {
                    success = true,
                    isFollowing,
                    followersCount,
                    message = isFollowing
                        ? "User followed successfully."
                        : "User unfollowed successfully."
                });
            }
            catch
            {
                await transaction.RollbackAsync();

                _context.ChangeTracker.Clear();

                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to update follow status."
                });
            }
        }

    }
}
