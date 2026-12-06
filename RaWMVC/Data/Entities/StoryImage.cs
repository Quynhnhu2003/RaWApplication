using RaWMVC.Enums;

namespace RaWMVC.Data.Entities
{
    public class StoryImage
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        //public string Description { get; set; }
        // tên lưu trữ đã thay 
        public string FileName { get; set; } = string.Empty;
        public string Extension { get; set; } = string.Empty; //mp3, mp4
        public MediaTypeEnum Type { get; set; } //image, video clip,... 
        public int Position { get; set; }

    }
}
