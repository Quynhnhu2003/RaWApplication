namespace RaWMVC.ViewModels;
public sealed class NotificationPageViewModel
{
    public List<NotificationViewModel> Notifications { get; set; } = new();
    public int TotalNotifications { get; set; }
    public int UnreadCount { get; set; }
    public int TotalFiltered { get; set; }
    public string Filter { get; set; } = "all";
    public int CurrentPage { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalPages => Math.Max(1,(int)Math.Ceiling((double)TotalFiltered/PageSize));
}
