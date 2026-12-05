
using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.ViewModels;

namespace RaWMVC.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
public class PostController : Controller
{
    private readonly RaWDbContext _context;

    private readonly UserManager<RaWMVCUser> _userManager;

    private readonly ILogger<PostController> _logger;

    private const int MaxPostLength = 1000;

    private const int MaxReplyLength = 300;

    private const int FeedPageSize = 12;

    private const int MaxSearchLength = 100;

    private const string AdminRole = "Admintrator";

    private const string DefaultAvatar =
        "/assets/img/default_avatar.jpg";

    private async Task<List<CommunityMemberViewModel>> GetActiveMembersAsync()
    {
        var now = DateTime.Now;

        var since = now.AddDays(-30);

        // Count recent posts by user.
        var postCounts = await _context.Posts
            .AsNoTracking()
            .Where(p =>
                p.CreateOn >= since &&
                p.CreateOn <= now)
            .GroupBy(p => p.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                Count = g.Count()
            })
            .ToListAsync();

        // Count recent replies by user.
        var replyCounts = await _context.Replies
            .AsNoTracking()
            .Where(r =>
                r.CreateAt >= since &&
                r.CreateAt <= now)
            .GroupBy(r => r.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                Count = g.Count()
            })
            .ToListAsync();

        var members =
            new Dictionary<string, CommunityMemberViewModel>(
                StringComparer.OrdinalIgnoreCase);

        foreach (var item in postCounts)
        {
            if (string.IsNullOrWhiteSpace(item.UserId))
            {
                continue;
            }

            if (!members.TryGetValue(
                    item.UserId,
                    out var member))
            {
                member = new CommunityMemberViewModel
                {
                    UserId = item.UserId
                };

                members[item.UserId] = member;
            }

            member.PostCount += item.Count;
        }

        foreach (var item in replyCounts)
        {
            if (string.IsNullOrWhiteSpace(item.UserId))
            {
                continue;
            }

            if (!members.TryGetValue(
                    item.UserId,
                    out var member))
            {
                member = new CommunityMemberViewModel
                {
                    UserId = item.UserId
                };

                members[item.UserId] = member;
            }

            member.ReplyCount += item.Count;
        }

        if (members.Count == 0)
        {
            return new List<CommunityMemberViewModel>();
        }

        var userIds = members.Keys
            .Select(id => id.ToUpperInvariant())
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

        var result = new List<CommunityMemberViewModel>();

        foreach (var user in users)
        {
            if (!members.TryGetValue(
                    user.Id,
                    out var member))
            {
                continue;
            }

            member.UserId = user.Id;

            member.Username =
                user.UserName ?? "Unknown user";

            member.ProfilePicture =
                GetAvatar(user.ProfilePicture);

            result.Add(member);
        }

        return result
            .OrderByDescending(m => m.ActivityScore)
            .ThenByDescending(m => m.PostCount)
            .ThenBy(m => m.Username)
            .ThenBy(m => m.UserId)
            .Take(5)
            .ToList();
    }

    public PostController(
        RaWDbContext context,
        UserManager<RaWMVCUser> userManager,
        ILogger<PostController> logger)
    {
        _context = context;
        _userManager = userManager;
        _logger = logger;
    }

    // ========================================
    // 1. COMMUNITY FEED
    // ========================================

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search,
        string? sort = "latest",
        string? filter = "all",
        int page = 1)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Challenge();
        }

        search = (search ?? string.Empty).Trim();

        if (search.Length > MaxSearchLength)
        {
            search = search[..MaxSearchLength];
        }

        sort = sort?.Trim().ToLowerInvariant();

        if (sort != "latest" &&
            sort != "oldest" &&
            sort != "popular")
        {
            sort = "latest";
        }

        filter = filter?.Trim().ToLowerInvariant();

        if (filter != "all" &&
            filter != "following" &&
            filter != "mine")
        {
            filter = "all";
        }

        bool isAdmin = User.IsInRole(AdminRole);

        var allPosts = _context.Posts.AsNoTracking();

        IQueryable<Post> query = allPosts;

        // Filter: My posts
        if (filter == "mine")
        {
            query = query.Where(
                p => p.UserId == user.Id);
        }

        // Filter: Following
        else if (filter == "following")
        {
            if (!Guid.TryParse(
                    user.Id,
                    out var currentUserId))
            {
                return BadRequest();
            }

            var followingIds = await _context.Follows
                .AsNoTracking()
                .Where(f =>
                    f.FollowerId == currentUserId)
                .Select(f => f.FolloweeId)
                .Distinct()
                .ToListAsync();

            if (followingIds.Count == 0)
            {
                query = query.Where(p => false);
            }
            else
            {
                var followingUserIds = followingIds
                    .Select(id => id.ToString().ToUpperInvariant())
                    .ToList();

                query = query.Where(p =>
                    followingUserIds.Contains(
                        p.UserId.ToUpper()));
            }
        }

        // Search by content or username
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(p =>
                p.PostContent.Contains(search) ||
                p.Username.Contains(search));
        }

        int totalFilteredPosts =
            await query.CountAsync();

        int totalPages = Math.Max(
            1,
            (int)Math.Ceiling(
                (double)totalFilteredPosts /
                FeedPageSize));

        page = Math.Clamp(page, 1, totalPages);

        // Sorting
        query = sort switch
        {
            "oldest" => query
                .OrderBy(p => p.CreateOn)
                .ThenBy(p => p.PostId),

            "popular" => query
                .OrderByDescending(p => p.Replies.Count)
                .ThenByDescending(p => p.CreateOn)
                .ThenBy(p => p.PostId),

            _ => query
                .OrderByDescending(p => p.CreateOn)
                .ThenBy(p => p.PostId)
        };

        // Only load the requested page.
        // Replies are loaded separately in Detail.
        var posts = await query
            .Skip((page - 1) * FeedPageSize)
            .Take(FeedPageSize)
            .Select(p => new PostViewModel
            {
                PostId = p.PostId,
                UserId = p.UserId,
                Username = p.Username,
                ProfilePicture = p.ProfilePicture,
                PostContent = p.PostContent,
                CreateOn = p.CreateOn,
                ReplyCount = p.Replies.Count
            })
            .ToListAsync();

        await PopulateDisplayUsersAsync(posts);

        foreach (var post in posts)
        {
            ApplyPostPermissions(
                post,
                user.Id,
                isAdmin);
        }

        var activeContributors = await _context.Posts
            .Select(p => p.UserId)
            .Union(
                _context.Replies.Select(r => r.UserId))
            .CountAsync();

        var model = new CommunityPageViewModel
        {
            CurrentUserId = user.Id,

            CurrentUsername =
                user.UserName ?? "Unknown user",

            CurrentUserAvatar =
                GetAvatar(user.ProfilePicture),

            IsAdmin = isAdmin,

            TotalPosts =
                await allPosts.CountAsync(),

            TotalReplies =
                await _context.Replies.CountAsync(),

            TotalMembers =
                await _userManager.Users.CountAsync(),

            ActiveContributors =
                activeContributors,

            MyPostCount =
                await allPosts.CountAsync(
                    p => p.UserId == user.Id),

            Search = search,

            Sort = sort,

            Filter = filter,

            CurrentPage = page,

            PageSize = FeedPageSize,

            TotalFilteredPosts =
                totalFilteredPosts,

            Posts = posts,

            TrendingPosts =
                await GetTrendingPostsAsync(),

            ActiveMembers =
                await GetActiveMembersAsync(),

            ActivityWindowDays = 30
        };

        return View(model);
    }

    // ========================================
    // 2. POST DETAIL
    // ========================================

    [HttpGet]
    public async Task<IActionResult> Detail(Guid idPost)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Challenge();
        }

        if (idPost == Guid.Empty)
        {
            return BadRequest();
        }

        var post = await _context.Posts
            .AsNoTracking()
            .Where(p => p.PostId == idPost)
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
            .FirstOrDefaultAsync();

        if (post == null)
        {
            return NotFound();
        }

        await PopulateDisplayUsersAsync(
            new List<PostViewModel> { post });

        bool isAdmin = User.IsInRole(AdminRole);

        ApplyPostPermissions(
            post,
            user.Id,
            isAdmin);

        foreach (var reply in post.Replies)
        {
            ApplyReplyPermissions(
                reply,
                user.Id,
                isAdmin);
        }

        ViewData["CurrentUserId"] = user.Id;

        ViewData["CurrentUsername"] =
            user.UserName ?? "Unknown user";

        ViewData["CurrentUserAvatar"] =
            GetAvatar(user.ProfilePicture);

        return View(post);
    }

    // ========================================
    // 3. CREATE POST
    // ========================================

    [HttpPost]
    public async Task<IActionResult> Create(
        string? content)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Unauthorized(new
            {
                success = false,
                message = "Please sign in first."
            });
        }

        content = content?.Trim();

        if (!ModelState.IsValid ||
            string.IsNullOrWhiteSpace(content))
        {
            return BadRequest(new
            {
                success = false,
                message = "Post content cannot be empty."
            });
        }

        if (content.Length > MaxPostLength)
        {
            return BadRequest(new
            {
                success = false,
                message =
                    "Post content cannot exceed 1000 characters."
            });
        }

        try
        {
            var now = DateTime.Now;

            var post = new Post
            {
                PostId = Guid.NewGuid(),
                UserId = user.Id,

                Username =
                    user.UserName ?? "Unknown user",

                ProfilePicture =
                    GetAvatar(user.ProfilePicture),

                PostContent = content,
                CreateOn = now,
                Replies = new List<Reply>()
            };

            _context.Posts.Add(post);

            // Notify followers.
            if (Guid.TryParse(
                    user.Id,
                    out var authorId))
            {
                var followerIds = await _context.Follows
                    .AsNoTracking()
                    .Where(f =>
                        f.FolloweeId == authorId &&
                        f.FollowerId != authorId)
                    .Select(f => f.FollowerId)
                    .Distinct()
                    .ToListAsync();

                var recipients =
                    await GetExistingUserIdsAsync(
                        followerIds);

                var postLink = Url.Action(
                    nameof(Detail),
                    "Post",
                    new { idPost = post.PostId });

                foreach (var recipientId in recipients)
                {
                    _context.Notifications.Add(
                        new Notification
                        {
                            UserId = recipientId,

                            Username =
                                user.UserName ?? "Unknown user",

                            Message =
                                $"{user.UserName} has posted a new update.",

                            Link = postLink ?? "/Post",

                            CreatedDate = now
                        });
                }
            }

            // Post and notifications are saved together.
            await _context.SaveChangesAsync();

            return Ok(new
            {
                success = true,

                postId = post.PostId,

                username = post.Username,

                profilePicture = post.ProfilePicture,

                postContent = post.PostContent,

                createOn = post.CreateOn,

                replyCount = 0,

                detailUrl = Url.Action(
                    nameof(Detail),
                    "Post",
                    new { idPost = post.PostId }),

                message = "Your post has been published."
            });
        }
        catch (Exception ex)
        {
            return HandleError(
                ex,
                "creating a community post");
        }
    }

    // ========================================
    // 4. EDIT POST
    // ========================================

    [HttpPost]
    public async Task<IActionResult> Edit(
        Guid idPost,
        string? content)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Unauthorized(new
            {
                success = false,
                message = "Please sign in first."
            });
        }

        content = content?.Trim();

        if (!ModelState.IsValid ||
            idPost == Guid.Empty ||
            string.IsNullOrWhiteSpace(content))
        {
            return BadRequest(new
            {
                success = false,
                message = "Invalid post or empty content."
            });
        }

        if (content.Length > MaxPostLength)
        {
            return BadRequest(new
            {
                success = false,
                message =
                    "Post content cannot exceed 1000 characters."
            });
        }

        try
        {
            var post = await _context.Posts
                .FirstOrDefaultAsync(
                    p => p.PostId == idPost);

            if (post == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Post not found."
                });
            }

            if (!IsSameUser(post.UserId, user.Id))
            {
                return StatusCode(403, new
                {
                    success = false,
                    message =
                        "You cannot edit another user's post."
                });
            }

            bool changed = post.PostContent != content;

            if (changed)
            {
                post.PostContent = content;

                await _context.SaveChangesAsync();
            }

            return Ok(new
            {
                success = true,

                postId = post.PostId,

                postContent = post.PostContent,

                changed,

                message = changed
                    ? "Post updated successfully."
                    : "No changes were made."
            });
        }
        catch (Exception ex)
        {
            return HandleError(
                ex,
                "editing a community post");
        }
    }

    // ========================================
    // 5. DELETE POST
    // ========================================

    [HttpPost]
    public async Task<IActionResult> Delete(
        Guid idPost)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Unauthorized(new
            {
                success = false,
                message = "Please sign in first."
            });
        }

        if (!ModelState.IsValid ||
            idPost == Guid.Empty)
        {
            return BadRequest(new
            {
                success = false,
                message = "Invalid post ID."
            });
        }

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            var post = await _context.Posts
                .FirstOrDefaultAsync(
                    p => p.PostId == idPost);

            if (post == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Post not found."
                });
            }

            bool canDelete =
                IsSameUser(post.UserId, user.Id) ||
                User.IsInRole(AdminRole);

            if (!canDelete)
            {
                return StatusCode(403, new
                {
                    success = false,
                    message =
                        "You do not have permission to delete this post."
                });
            }

            int removedReplyCount =
                await _context.Replies.CountAsync(
                    r => r.PostId == idPost);

            // Replies are removed by database cascade.
            _context.Posts.Remove(post);

            await _context.SaveChangesAsync();

            await transaction.CommitAsync();

            return Ok(new
            {
                success = true,

                isDeleted = true,

                postId = idPost,

                removedReplyCount,

                message = "Post deleted successfully."
            });
        }
        catch (Exception ex)
        {
            return HandleError(
                ex,
                "deleting a community post");
        }
    }

    // ========================================
    // 6. CREATE REPLY
    // ========================================

    [HttpPost]
    public async Task<IActionResult> CreateComment(
        Guid postId,
        string? content)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Unauthorized(new
            {
                success = false,
                message = "Please sign in first."
            });
        }

        content = content?.Trim();

        if (!ModelState.IsValid ||
            postId == Guid.Empty ||
            string.IsNullOrWhiteSpace(content))
        {
            return BadRequest(new
            {
                success = false,
                message = "Invalid post or empty reply."
            });
        }

        if (content.Length > MaxReplyLength)
        {
            return BadRequest(new
            {
                success = false,
                message =
                    "Reply content cannot exceed 300 characters."
            });
        }

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            var post = await _context.Posts
                .AsNoTracking()
                .Where(p => p.PostId == postId)
                .Select(p => new
                {
                    p.PostId,
                    p.UserId,
                    p.CreateOn
                })
                .FirstOrDefaultAsync();

            if (post == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Post not found."
                });
            }

            var now = DateTime.Now;

            if (now < post.CreateOn)
            {
                now = post.CreateOn;
            }

            var reply = new Reply
            {
                ReplyId = Guid.NewGuid(),
                PostId = postId,
                UserId = user.Id,

                Username =
                    user.UserName ?? "Unknown user",

                ProfilePicture =
                    GetAvatar(user.ProfilePicture),

                ReplyContent = content,
                CreateAt = now
            };

            _context.Replies.Add(reply);

            // Do not notify users about their own replies.
            if (!IsSameUser(post.UserId, user.Id))
            {
                var owner =
                    await _userManager.FindByIdAsync(
                        post.UserId);

                if (owner != null)
                {
                    var postLink = Url.Action(
                        nameof(Detail),
                        "Post",
                        new { idPost = postId });

                    _context.Notifications.Add(
                        new Notification
                        {
                            UserId = owner.Id,

                            Username =
                                user.UserName ?? "Unknown user",

                            Message =
                                $"{user.UserName} replied to your post.",

                            Link = postLink ?? "/Post",

                            CreatedDate = now
                        });
                }
            }

            await _context.SaveChangesAsync();

            int replyCount =
                await _context.Replies.CountAsync(
                    r => r.PostId == postId);

            await transaction.CommitAsync();

            return Ok(new
            {
                success = true,

                replyId = reply.ReplyId,

                postId = reply.PostId,

                userId = reply.UserId,

                username = reply.Username,

                profilePicture = reply.ProfilePicture,

                replyContent = reply.ReplyContent,

                createAt = reply.CreateAt,

                replyCount,

                canEdit = true,

                canDelete = true,

                message = "Reply published successfully."
            });
        }
        catch (Exception ex)
        {
            return HandleError(
                ex,
                "creating a community reply");
        }
    }

    // ========================================
    // 7. EDIT REPLY
    // ========================================

    [HttpPost]
    public async Task<IActionResult> EditComment(
        Guid idPost,
        Guid idReply,
        string? content)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Unauthorized(new
            {
                success = false,
                message = "Please sign in first."
            });
        }

        content = content?.Trim();

        if (!ModelState.IsValid ||
            idPost == Guid.Empty ||
            idReply == Guid.Empty ||
            string.IsNullOrWhiteSpace(content))
        {
            return BadRequest(new
            {
                success = false,
                message = "Invalid reply or empty content."
            });
        }

        if (content.Length > MaxReplyLength)
        {
            return BadRequest(new
            {
                success = false,
                message =
                    "Reply content cannot exceed 300 characters."
            });
        }

        try
        {
            var reply = await _context.Replies
                .FirstOrDefaultAsync(r =>
                    r.PostId == idPost &&
                    r.ReplyId == idReply);

            if (reply == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Reply not found."
                });
            }

            if (!IsSameUser(reply.UserId, user.Id))
            {
                return StatusCode(403, new
                {
                    success = false,
                    message =
                        "You cannot edit another user's reply."
                });
            }

            bool changed = reply.ReplyContent != content;

            if (changed)
            {
                reply.ReplyContent = content;

                await _context.SaveChangesAsync();
            }

            return Ok(new
            {
                success = true,

                postId = reply.PostId,

                replyId = reply.ReplyId,

                replyContent = reply.ReplyContent,

                changed,

                message = changed
                    ? "Reply updated successfully."
                    : "No changes were made."
            });
        }
        catch (Exception ex)
        {
            return HandleError(
                ex,
                "editing a community reply");
        }
    }

    // ========================================
    // 8. DELETE REPLY
    // ========================================

    [HttpPost]
    public async Task<IActionResult> DeleteComment(
        Guid idPost,
        Guid idReply)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Unauthorized(new
            {
                success = false,
                message = "Please sign in first."
            });
        }

        if (!ModelState.IsValid ||
            idPost == Guid.Empty ||
            idReply == Guid.Empty)
        {
            return BadRequest(new
            {
                success = false,
                message = "Invalid reply ID."
            });
        }

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            var reply = await _context.Replies
                .FirstOrDefaultAsync(r =>
                    r.PostId == idPost &&
                    r.ReplyId == idReply);

            if (reply == null)
            {
                return NotFound(new
                {
                    success = false,
                    isDeleted = false,
                    message = "Reply not found."
                });
            }

            bool canDelete =
                IsSameUser(reply.UserId, user.Id) ||
                User.IsInRole(AdminRole);

            if (!canDelete)
            {
                return StatusCode(403, new
                {
                    success = false,

                    isDeleted = false,

                    message =
                        "You do not have permission to delete this reply."
                });
            }

            _context.Replies.Remove(reply);

            await _context.SaveChangesAsync();

            int replyCount =
                await _context.Replies.CountAsync(
                    r => r.PostId == idPost);

            await transaction.CommitAsync();

            return Ok(new
            {
                success = true,

                isDeleted = true,

                postId = idPost,

                replyId = idReply,

                replyCount,

                message = "Reply deleted successfully."
            });
        }
        catch (Exception ex)
        {
            return HandleError(
                ex,
                "deleting a community reply");
        }
    }

    // ========================================
    // 9. DISPLAY USER INFORMATION
    // ========================================

    private async Task PopulateDisplayUsersAsync(
        List<PostViewModel> posts)
    {
        var userIds = posts
            .Select(p => p.UserId)
            .Concat(
                posts.SelectMany(p =>
                    p.Replies.Select(r => r.UserId)))
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.ToUpperInvariant())
            .Distinct()
            .ToList();

        if (userIds.Count == 0)
        {
            return;
        }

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
            if (usersById.TryGetValue(
                    post.UserId,
                    out var author))
            {
                post.Username =
                    author.UserName ?? post.Username;

                post.ProfilePicture =
                    GetAvatar(author.ProfilePicture);
            }
            else
            {
                post.ProfilePicture =
                    GetAvatar(post.ProfilePicture);
            }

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
                        GetAvatar(
                            replyAuthor.ProfilePicture);
                }
                else
                {
                    reply.ProfilePicture =
                        GetAvatar(reply.ProfilePicture);
                }
            }
        }
    }

    // ========================================
    // 10. VALIDATE NOTIFICATION RECIPIENTS
    // ========================================

    private async Task<List<string>> GetExistingUserIdsAsync(
        List<Guid> userIds)
    {
        if (userIds.Count == 0)
        {
            return new List<string>();
        }

        var ids = userIds
            .Select(id =>
                id.ToString().ToUpperInvariant())
            .Distinct()
            .ToList();

        return await _userManager.Users
            .AsNoTracking()
            .Where(u =>
                ids.Contains(u.Id.ToUpper()))
            .Select(u => u.Id)
            .ToListAsync();
    }

    // ========================================
    // 11. PERMISSIONS
    // ========================================

    private static void ApplyPostPermissions(
        PostViewModel post,
        string currentUserId,
        bool isAdmin)
    {
        post.IsOwner =
            IsSameUser(post.UserId, currentUserId);

        post.CanEdit = post.IsOwner;

        post.CanDelete =
            post.IsOwner || isAdmin;
    }

    private static void ApplyReplyPermissions(
        ReplyViewModel reply,
        string currentUserId,
        bool isAdmin)
    {
        reply.IsOwner =
            IsSameUser(reply.UserId, currentUserId);

        reply.CanEdit = reply.IsOwner;

        reply.CanDelete =
            reply.IsOwner || isAdmin;
    }

    private static bool IsSameUser(
        string? firstUserId,
        string? secondUserId)
    {
        return
            !string.IsNullOrWhiteSpace(firstUserId) &&
            !string.IsNullOrWhiteSpace(secondUserId) &&
            string.Equals(
                firstUserId,
                secondUserId,
                StringComparison.OrdinalIgnoreCase);
    }

    // ========================================
    // 12. AVATAR FALLBACK
    // ========================================

    private static string GetAvatar(
        string? profilePicture)
    {
        return string.IsNullOrWhiteSpace(profilePicture)
            ? DefaultAvatar
            : profilePicture;
    }

    // ========================================
    // 13. ERROR HANDLING
    // ========================================

    private IActionResult HandleError(
        Exception exception,
        string operation)
    {
        _context.ChangeTracker.Clear();

        _logger.LogError(
            exception,
            "An error occurred while {Operation}.",
            operation);

        if (exception is DbUpdateConcurrencyException)
        {
            return Conflict(new
            {
                success = false,
                message =
                    "The content has changed. Please refresh and try again."
            });
        }

        return StatusCode(500, new
        {
            success = false,
            message =
                "An unexpected error occurred. Please try again."
        });
    }


    private async Task<List<PostViewModel>> GetTrendingPostsAsync()
    {
        var now = DateTime.Now;

        var since = now.AddDays(-30);

        var posts = await _context.Posts
            .AsNoTracking()
            .Where(p =>
                p.CreateOn >= since &&
                p.CreateOn <= now &&
                p.Replies.Any())
            .OrderByDescending(p => p.Replies.Count)
            .ThenByDescending(p => p.CreateOn)
            .ThenBy(p => p.PostId)
            .Take(3)
            .Select(p => new PostViewModel
            {
                PostId = p.PostId,

                UserId = p.UserId,

                Username = p.Username,

                ProfilePicture = p.ProfilePicture,

                PostContent = p.PostContent,

                CreateOn = p.CreateOn,

                ReplyCount = p.Replies.Count
            })
            .ToListAsync();

        await PopulateDisplayUsersAsync(posts);

        return posts;
    }

}
