namespace RaWMVC.ViewModels
{
    public class MediumViewModel
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string Extension{ get; set; } = string.Empty;
        //public string Extension { get; set; } //mp3, mp4
        public int Position { get; set; }
    }
}
