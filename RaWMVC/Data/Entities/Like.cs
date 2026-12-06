namespace RaWMVC.Data.Entities
{
    public class Like
    {
        public Guid LikeId{ get; set; }
        public Guid ChapterId{ get; set; }
        public string UserId{ get; set; } = string.Empty;
        public int LikeCount{ get; set; }
    }
}
