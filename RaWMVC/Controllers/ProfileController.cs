using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.ViewModels;

namespace RaWMVC.Controllers
{
    [Authorize]
    public class ProfileController : Controller
    {
        private readonly RaWDbContext _context;
        private readonly UserManager<RaWMVCUser> _userManager;

        public ProfileController(RaWDbContext context, UserManager<RaWMVCUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index(string userId)
        {
            var currentUser =
                await _userManager.GetUserAsync(User);

            if (currentUser == null)
            {
                return Challenge();
            }

            if (!Guid.TryParse(currentUser.Id, out var currentUserId))
            {
                return BadRequest();
            }

            if (!Guid.TryParse(userId, out var profileId))
            {
                return BadRequest();
            }

            var profileUser =
                await _userManager.FindByIdAsync(userId);

            if (profileUser == null)
            {
                return NotFound();
            }

            //=== Check the user's following status ===//
            var isFollowing = await _context.Follows.AnyAsync(f =>
                f.FollowerId == Guid.Parse(currentUser.Id) && f.FolloweeId == Guid.Parse(userId));

            //=== Count the number of followers and the number of reading lists ===//
            var followersCount = await _context.Follows.CountAsync(f => f.FolloweeId == Guid.Parse(userId));
            var readingListCount = await _context.ReadingLists.CountAsync(rl => rl.UserId == userId);

            //=== Get ReadingList ===//
            var currentReadingStories = await _context.ReadingLists
                .Where(rl => rl.UserId == userId && rl.Name == "Current List")
                .SelectMany(rl => rl.ReadingListStories)
                .Select(s => new LibraryViewModel
                {
                    StoryId = s.StoryId,
                    StoryTitle = s.Story.StoryTitle,
                    Media = s.Story.Medium
                }).ToListAsync();

            //=== Get Follower List ==//
            var followers = await _context.Follows
                .Where(f => f.FolloweeId == Guid.Parse(userId))
                .Select(f => f.FollowerId)
                .ToListAsync();

            var followViewModels = await GetFollowUsersAsync(followers);

            var model = new ProfileViewModel
            {
                UserId = profileUser.Id,
                UserName = profileUser.UserName,
                AvatarUrl = string.IsNullOrWhiteSpace(
                    profileUser.ProfilePicture)
                        ? "/assets/img/default_avatar.jpg"
                        : profileUser.ProfilePicture,
                                JoinedDate = profileUser.JoinedDate,
                IsFollowing = isFollowing,
                FollowersCount = followersCount,
                ReadingListCount = readingListCount,
                CurrentReadingStories = currentReadingStories,
                Introduction = profileUser.Introduction,
                ReadingLists = await _context.ReadingLists
                    .Where(rl => rl.UserId == userId)
                    .Select(rl => new ReadingList
                    {
                        ReadingListsId = rl.ReadingListsId,
                        Name = rl.Name,
                    }).ToListAsync(),
                Follows = followViewModels,
                Posts = await _context.Posts
                    .Where(p => p.UserId == userId)
                    .Select(p => new PostViewModel
                    {
                        PostId = p.PostId,
                        Username = profileUser.UserName,
                        ProfilePicture = profileUser.ProfilePicture,
                        PostContent = p.PostContent,
                        CreateOn = p.CreateOn,
                        Replies = _context.Replies
                            .Where(r => r.PostId == p.PostId)
                            .Select(r => new ReplyViewModel
                            {
                                ReplyId = r.ReplyId,
                                Username = r.Username,
                                ReplyContent = r.ReplyContent,
                                CreateAt = r.CreateAt,
                                PostId = p.PostId,
                                ProfilePicture = r.ProfilePicture
                            }).ToList()
                    }).ToListAsync(),
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> FollowList(string userId)
        {
            if (!Guid.TryParse(userId, out var profileId))
            {
                return BadRequest();
            }

            var user = await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                return NotFound();
            }

            var followers = await _context.Follows
                .AsNoTracking()
                .Where(f => f.FolloweeId == profileId)
                .Select(f => f.FollowerId)
                .Distinct()
                .ToListAsync();

            var followUsers =
                await GetFollowUsersAsync(followers);

            return PartialView("_FollowList", followUsers);
        }

        private async Task<List<FollowViewModel>> GetFollowUsersAsync(
            List<Guid> userIds)
        {
            var ids = userIds
                .Distinct()
                .Select(id => id.ToString())
                .ToList();

            if (ids.Count == 0)
            {
                return new List<FollowViewModel>();
            }

            var users = await _userManager.Users
                .AsNoTracking()
                .Where(u => ids.Contains(u.Id))
                .OrderBy(u => u.UserName)
                .Select(u => new FollowViewModel
                {
                    UserId = u.Id,
                    Username = u.UserName,
                    ProfilePicture =
                        string.IsNullOrWhiteSpace(u.ProfilePicture)
                            ? "/assets/img/default_avatar.jpg"
                            : u.ProfilePicture
                })
                .ToListAsync();

            return users;
        }

    }
}
