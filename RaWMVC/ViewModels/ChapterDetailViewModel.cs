
namespace RaWMVC.ViewModels
{
    public class ChapterDetailViewModel
    {
        public Guid ChapterId { get; set; }

        public ChapterViewModel Chapter { get; set; } = new();

        // Story information
        public Guid StoryId { get; set; }

        public string StoryTitle { get; set; } = string.Empty;

        // Author information
        public string UserId { get; set; } = string.Empty;

        public string Username { get; set; } = string.Empty;

        public string ProfilePicture { get; set; }
            = "/assets/img/default_avatar.jpg";

        // Chapter navigation
        public List<ChapterViewModel> Chapters { get; set; } = new();

        public Guid? PreviousChapterId { get; set; }

        public Guid? NextChapterId { get; set; }

        public int CurrentChapterNumber { get; set; }

        public int TotalChapters { get; set; }

        // Statistics
        public int TotalReadCount { get; set; }

        public int LikeCount { get; set; }

        public int CommentCount { get; set; }

        public bool IsLiked { get; set; }

        // Current reader
        public string? CurrentUserId { get; set; }

        public bool IsAdministrator { get; set; }

        // Comments
        public CommentViewModel Comments { get; set; } = new();

        public CommentViewModel CommentVM { get; set; } = new();

        public Dictionary<string, string> CommentAvatars { get; set; }
            = new();

        // Suggested stories
        public List<StoryViewModel> SuggestedStories { get; set; }
            = new();
    }
}
