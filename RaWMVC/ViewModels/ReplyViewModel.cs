
using RaWMVC.Data.Entities;

namespace RaWMVC.ViewModels;

public class ReplyViewModel
{
    public Guid ReplyId { get; set; }

    public Guid PostId { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public string ProfilePicture { get; set; } =
        "/assets/img/default_avatar.jpg";

    public string ReplyContent { get; set; } = string.Empty;

    public DateTime CreateAt { get; set; }

    public bool IsOwner { get; set; }

    public bool CanEdit { get; set; }

    public bool CanDelete { get; set; }

    // Retained for compatibility with legacy views.
    public List<Reply> Replies { get; set; } = new();
}
