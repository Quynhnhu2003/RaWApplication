namespace RaWMVC.ViewModels;

public class LibraryPageViewModel
{
    public Guid? CurrentListId { get; set; }

    public List<LibraryStoryViewModel> SavedStories
    {
        get;
        set;
    } = new();

    public List<ReadingListsViewModel> ReadingLists
    {
        get;
        set;
    } = new();

    public int TotalSavedStories => SavedStories.Count;

    public int TotalReadingLists => ReadingLists.Count;

    public int TotalCustomReadingLists =>
        ReadingLists.Count(list => !list.IsDefault);
}