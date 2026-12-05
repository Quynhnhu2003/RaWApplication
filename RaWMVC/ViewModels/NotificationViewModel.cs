namespace RaWMVC.ViewModels;
public sealed class NotificationViewModel
{
    public Guid NotificationId { get; set; }
    public string Username { get; set; } = "";
    public string Message { get; set; } = "";
    public string ProfilePicture { get; set; } = "/assets/img/default_avatar.jpg";
    public string Kind { get; set; } = "Other";
    public string Category { get; set; } = "other";
    public DateTime CreatedDate { get; set; }
    public bool IsRead { get; set; }
    public string? Link { get; set; }
    public bool HasValidLink => Link != null;
}
