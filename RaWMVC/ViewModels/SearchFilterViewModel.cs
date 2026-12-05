namespace RaWMVC.ViewModels
{
    public class SearchFilterViewModel
    {
        public string Query { get; set; } = string.Empty;

        public List<int> Lengths { get; set; } = new();

        public List<Guid> GenreIds { get; set; } = new();

        public List<Guid> TagIds { get; set; } = new();

        public List<Guid> StatusIds { get; set; } = new();

        public string Updated { get; set; } = "any";

        public string SortBy { get; set; } = "latest";

        public string Tab { get; set; } = "stories";

        public int Page { get; set; } = 1;

        public int PageSize { get; set; } = 12;
    }
}