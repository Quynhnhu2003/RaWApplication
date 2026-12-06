using Microsoft.AspNetCore.Mvc;
using RaWMVC.Data.Entities;

namespace RaWMVC.ViewModels
{
    [Bind("UserId, Username, AvatarUrl, JoinedDate, Introduction, FollowersCount, FollowingCount, IsFollowing")]
    public class ProfileViewModel
    {
        public string UserId { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string AvatarUrl { get; set; } = string.Empty;
        public DateTime JoinedDate { get; set; }
        public string Introduction { get; set; } = string.Empty;

        public int FollowersCount { get; set; }
        public int ReadingListCount { get; set; }
        public bool IsFollowing { get; set; }

        public Guid PostId { get; set; }

        public List<LibraryViewModel> CurrentReadingStories { get; set; } = new List<LibraryViewModel>();

        public List<FollowViewModel> FollowingUsers { get; set; } = new List<FollowViewModel>();

        public List<ReadingList> ReadingLists { get; set; } = new List<ReadingList>();
        public List<FollowViewModel> Follows { get; set; } = new List<FollowViewModel>();
        public List<PostViewModel> Posts { get; set; } = new List<PostViewModel>();
    }
}
