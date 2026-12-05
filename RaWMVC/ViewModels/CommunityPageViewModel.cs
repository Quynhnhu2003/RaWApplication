
namespace RaWMVC.ViewModels;

public class CommunityPageViewModel
{
    // Current user
    public string CurrentUserId { get; set; } = string.Empty;

    public string CurrentUsername { get; set; } = string.Empty;

    public string CurrentUserAvatar { get; set; } =
        "/assets/img/default_avatar.jpg";

    public bool IsAdmin { get; set; }

    // Community statistics
    public int TotalPosts { get; set; }

    public int TotalReplies { get; set; }

    public int TotalMembers { get; set; }

    public int ActiveContributors { get; set; }

    public int MyPostCount { get; set; }

    // Search and sorting
    public string Search { get; set; } = string.Empty;

    public string Sort { get; set; } = "latest";

    public string Filter { get; set; } = "all";

    // Pagination
    public int CurrentPage { get; set; } = 1;

    public int PageSize { get; set; } = 12;

    public int TotalFilteredPosts { get; set; }

    public int TotalPages =>
        Math.Max(
            1,
            (int)Math.Ceiling(
                (double)TotalFilteredPosts / PageSize));

    public bool HasPreviousPage =>
        CurrentPage > 1;

    public bool HasNextPage =>
        CurrentPage < TotalPages;

    // Community feed
    public List<PostViewModel> Posts { get; set; } = new();

    // Trending discussions
    public List<PostViewModel> TrendingPosts { get; set; } = new();

    // Active community members
    public List<CommunityMemberViewModel> ActiveMembers
        { get; set; } = new();

    public int ActivityWindowDays { get; set; } = 30;
}
