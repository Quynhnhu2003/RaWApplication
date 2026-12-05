namespace RaWMVC.ViewModels;

public class LibraryStoryViewModel
{
    public string LibraryId { get; set; } = string.Empty;

    public Guid StoryId { get; set; }

    public string StoryTitle { get; set; } = string.Empty;

    public string StoryDescription { get; set; } = string.Empty;

    public string UserId { get; set; } = string.Empty;

    public string AuthorName { get; set; } = string.Empty;

    public string CoverImageUrl { get; set; } =
        "~/assets/img/img_cover_Fantasy.jpg";

    public string GenreName { get; set; } = string.Empty;

    public string StatusName { get; set; } = string.Empty;

    public int TotalReadCount { get; set; }

    public int TotalLikeCount { get; set; }

    public int PublishedChapter { get; set; }

    public DateTime LastUpdated { get; set; }
}