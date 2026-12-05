namespace RaWMVC.Seeders.Content;

public class StorySeedModel
{
    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string GenreName { get; set; } = string.Empty;

    public string TagName { get; set; } = string.Empty;

    public string StatusName { get; set; } = "Ongoing";

    public string AuthorUsername { get; set; } = string.Empty;

    public bool IsFeatured { get; set; }

    public int ChapterCount { get; set; }

    public List<string> ChapterTitles { get; set; } = new();
}