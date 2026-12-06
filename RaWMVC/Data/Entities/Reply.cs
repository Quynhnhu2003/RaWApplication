namespace RaWMVC.Data.Entities
{
    public class Reply
    {
        public string UserId { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string ProfilePicture { get; set; } = string.Empty;
        public Guid ReplyId { get; set; }
        public string ReplyContent { get; set; } = string.Empty;
        public DateTime CreateAt { get; set; }
        public Guid PostId { get; set; }
        public Post Post { get; set; }
    }
}
