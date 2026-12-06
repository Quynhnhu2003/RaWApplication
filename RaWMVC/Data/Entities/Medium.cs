using RaWMVC.Enums;

namespace RaWMVC.Data.Entities
{
    public class Medium
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        // tên lưu trữ đã thay 
        public string FileName { get; set; } = string.Empty;
        public string Extension { get; set; } = string.Empty; //mp3, mp4
        public MediaTypeEnum Type { get; set; } //image, video clip,... 
        public int Position { get; set; }

        public virtual ICollection<Story> Stories { get; set; } = new List<Story>();
    }
}
