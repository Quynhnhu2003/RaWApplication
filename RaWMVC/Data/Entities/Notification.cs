namespace RaWMVC.Data.Entities
{
    public class Notification
    {
        public Guid NotificationId { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; }
        public bool IsRead { get; set; } = false;

        public string? Link { get; set; }
    }
}
