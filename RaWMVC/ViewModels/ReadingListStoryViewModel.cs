using RaWMVC.Data.Entities;

namespace RaWMVC.ViewModels;

public class ReadingListStoryViewModel
{
    public Guid ReadingListsId { get; set; }

    public Guid StoryId { get; set; }

    public string StoryTitle { get; set; } = string.Empty;

    public string StoryDescription { get; set; } = string.Empty;

    public string StatusName { get; set; } = string.Empty;

    public string GenreName { get; set; } = string.Empty;

    public Medium? Medium { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public string CoverImageUrl { get; set; } =
        "~/assets/img/img_cover_Fantasy.jpg";

    public int TotalReadCount { get; set; }

    public int TotalLikeCount { get; set; }

    public int PublishedChapter { get; set; }

    public DateTime LastUpdated { get; set; }

    public bool IsInMyLibrary { get; set; }
}