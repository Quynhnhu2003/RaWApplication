using RaWMVC.Data.Entities;

namespace RaWMVC.ViewModels
{
    public class SearchViewModel
    {
        // Existing properties
        public string StoryTitle { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;

        // Search filters
        public SearchFilterViewModel Filters { get; set; } = new();

        // Search results
        public List<StoryViewModel> Stories { get; set; } = new();
        public List<AccountViewModel> Users { get; set; } = new();

        // Filter options
        public List<Genre> Genres { get; set; } = new();
        public List<Tag> Tags { get; set; } = new();
        public List<Status> Statuses { get; set; } = new();

        // Result statistics
        public int TotalStories { get; set; }
        public int TotalUsers { get; set; }

        // Pagination
        public int CurrentPage { get; set; } = 1;
        public int PageSize { get; set; } = 12;

        public int TotalResults =>
            Filters.Tab == "profiles"
                ? TotalUsers
                : TotalStories;

        public int TotalPages =>
            Math.Max(
                1,
                (int)Math.Ceiling(
                    (double)TotalResults / Math.Max(1, PageSize)
                )
            );

        public bool HasPreviousPage =>
            CurrentPage > 1;

        public bool HasNextPage =>
            CurrentPage < TotalPages;
    }
}