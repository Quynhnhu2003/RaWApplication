
namespace RaWMVC.ViewModels;

public class CommunityMemberViewModel
{
    public string UserId { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public string ProfilePicture { get; set; } =
        "/assets/img/default_avatar.jpg";

    public int PostCount { get; set; }

    public int ReplyCount { get; set; }

    public int ActivityScore =>
        PostCount * 3 + ReplyCount;
}
