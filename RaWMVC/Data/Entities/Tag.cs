namespace RaWMVC.Data.Entities
{
    public class Tag
    {
        public Tag()
        {
            TagId = Guid.NewGuid();
        }
        public Guid TagId { get; set; }
        public string TagName { get; set; } = string.Empty;
        public string TagDescription { get; set; } = string.Empty;
        public int Position { get; set; }

    }
}
