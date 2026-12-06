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
                UserName = profileUser.UserName ?? string.Empty,
                AvatarUrl = string.IsNullOrWhiteSpace(
                    profileUser.ProfilePicture)
                        ? "/assets/img/default_avatar.jpg"
                        : profileUser.ProfilePicture,
                                JoinedDate = profileUser.JoinedDate,
                IsFollowing = isFollowing,
                FollowersCount = followersCount,
                ReadingListCount = readingListCount,
                CurrentReadingStories = currentReadingStories,
                Introduction = profileUser.Introduction ?? string.Empty,
                ReadingLists = await _context.ReadingLists
                    .Where(rl => rl.UserId == userId)
                    .Select(rl => new ReadingList
                    {
                        ReadingListsId = rl.ReadingListsId,
                        Name = rl.Name,
                    }).ToListAsync(),
                Follows = followViewModels,
                Posts = await GetProfilePostsAsync(
                    profileUser.Id,
                    currentUser.Id,
                    User.IsInRole("Admintrator")),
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
                    Username = u.UserName ?? string.Empty,
                    ProfilePicture =
                        string.IsNullOrWhiteSpace(u.ProfilePicture)
                            ? "/assets/img/default_avatar.jpg"
                            : u.ProfilePicture
                })
                .ToListAsync();

            return users;
        }


        private async Task<List<PostViewModel>> GetProfilePostsAsync(
            string profileUserId,
            string currentUserId,
            bool isAdmin)
        {
            const string defaultAvatar =
                "/assets/img/default_avatar.jpg";

            var posts = await _context.Posts
                .AsNoTracking()
                .Where(p => p.UserId == profileUserId)
                .OrderByDescending(p => p.CreateOn)
                .ThenBy(p => p.PostId)
                .Select(p => new PostViewModel
                {
                    PostId = p.PostId,

                    UserId = p.UserId,

                    Username = p.Username,

                    ProfilePicture = p.ProfilePicture,

                    PostContent = p.PostContent,

                    CreateOn = p.CreateOn,

                    ReplyCount = p.Replies.Count,

                    Replies = p.Replies
                        .OrderBy(r => r.CreateAt)
                        .ThenBy(r => r.ReplyId)
                        .Select(r => new ReplyViewModel
                        {
                            ReplyId = r.ReplyId,

                            PostId = r.PostId,

                            UserId = r.UserId,

                            Username = r.Username,

                            ProfilePicture = r.ProfilePicture,

                            ReplyContent = r.ReplyContent,

                            CreateAt = r.CreateAt
                        })
                        .ToList()
                })
                .ToListAsync();

            if (posts.Count == 0)
            {
                return posts;
            }

            var userIds = posts
                .Select(p => p.UserId)
                .Concat(
                    posts.SelectMany(p =>
                        p.Replies.Select(r => r.UserId)))
                .Where(id =>
                    !string.IsNullOrWhiteSpace(id))
                .Select(id => id.ToUpperInvariant())
                .Distinct()
                .ToList();

            var users = await _userManager.Users
                .AsNoTracking()
                .Where(u =>
                    userIds.Contains(u.Id.ToUpper()))
                .Select(u => new
                {
                    u.Id,
                    u.UserName,
                    u.ProfilePicture
                })
                .ToListAsync();

            var usersById = users.ToDictionary(
                u => u.Id,
                StringComparer.OrdinalIgnoreCase);

            foreach (var post in posts)
            {
                // Update author information.
                if (usersById.TryGetValue(
                        post.UserId,
                        out var author))
                {
                    post.Username =
                        author.UserName ?? post.Username;

                    post.ProfilePicture =
                        author.ProfilePicture ?? defaultAvatar;
                }

                if (string.IsNullOrWhiteSpace(
                        post.ProfilePicture))
                {
                    post.ProfilePicture = defaultAvatar;
                }

                // Post permissions
                post.IsOwner = string.Equals(
                    post.UserId,
                    currentUserId,
                    StringComparison.OrdinalIgnoreCase);

                post.CanEdit = post.IsOwner;

                post.CanDelete =
                    post.IsOwner || isAdmin;

                // Reply information and permissions
                foreach (var reply in post.Replies)
                {
                    if (usersById.TryGetValue(
                            reply.UserId,
                            out var replyAuthor))
                    {
                        reply.Username =
                            replyAuthor.UserName ??
                            reply.Username;

                        reply.ProfilePicture =
                            replyAuthor.ProfilePicture ??
                            defaultAvatar;
                    }

                    if (string.IsNullOrWhiteSpace(
                            reply.ProfilePicture))
                    {
                        reply.ProfilePicture = defaultAvatar;
                    }

                    reply.IsOwner = string.Equals(
                        reply.UserId,
                        currentUserId,
                        StringComparison.OrdinalIgnoreCase);

                    reply.CanEdit = reply.IsOwner;

                    reply.CanDelete =
                        reply.IsOwner || isAdmin;
                }
            }

            return posts;
        }

    }
}
