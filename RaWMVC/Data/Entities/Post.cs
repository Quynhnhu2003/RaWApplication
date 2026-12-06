namespace RaWMVC.Data.Entities
{
    public class Post
    {
        public Guid PostId { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string ProfilePicture { get; set; } = string.Empty;
        public string PostContent { get; set; } = string.Empty;
        public DateTime CreateOn { get; set; }
        public ICollection<Reply> Replies{ get; set; } = new List<Reply>();
    }
}
