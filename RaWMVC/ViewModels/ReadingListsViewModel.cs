namespace RaWMVC.ViewModels;

public class ReadingListsViewModel
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int StoryCount { get; set; }

    public bool IsDefault { get; set; }

    public string CoverImageUrl { get; set; } =
        "~/assets/img/img_cover_Fantasy.jpg";

    public List<string> CoverImageUrls { get; set; } = new();
}