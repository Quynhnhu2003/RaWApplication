namespace RaWMVC.Data.Entities
{
    public class Comment
    {
        public string UserId{ get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public Guid CommentId{ get; set; }
        public string CommentContent{ get; set; } = string.Empty;
        public DateTime CreateAt{ get; set; }
        public Guid ChapterId { get; set; }
        public Chapter Chapter { get; set; }
    }
}
