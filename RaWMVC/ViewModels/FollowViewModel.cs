using Microsoft.AspNetCore.Mvc;

namespace RaWMVC.ViewModels
{
    [Bind("Id, UserId, Username, ProfilePicture, FollowerId, FolloweeId, FollowedOn")]
    public class FollowViewModel
    {
        public string UserId { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string ProfilePicture { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public Guid FollowerId { get; set; }
        public Guid FolloweeId { get; set; }
        public DateTime FollowedOn { get; set; }
    }
}
