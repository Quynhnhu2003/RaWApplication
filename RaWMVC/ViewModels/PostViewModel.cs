
namespace RaWMVC.ViewModels;

public class PostViewModel
{
    public Guid PostId { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public string ProfilePicture { get; set; } =
        "/assets/img/default_avatar.jpg";

    public string PostContent { get; set; } = string.Empty;

    public DateTime CreateOn { get; set; }

    public int ReplyCount { get; set; }

    public bool IsOwner { get; set; }

    public bool CanEdit { get; set; }

    public bool CanDelete { get; set; }

    public List<ReplyViewModel> Replies { get; set; } = new();
}
