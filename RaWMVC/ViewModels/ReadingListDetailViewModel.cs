namespace RaWMVC.ViewModels;

public class ReadingListDetailViewModel
{
    public Guid ReadingListId { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsDefault { get; set; }

    public List<ReadingListStoryViewModel> Stories
    {
        get;
        set;
    } = new();

    public int StoryCount => Stories.Count;
}