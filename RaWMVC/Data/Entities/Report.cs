using System.ComponentModel.DataAnnotations;

namespace RaWMVC.Data.Entities
{
    public class Report
    {
        public Guid ReportId { get; set; }

        public Guid StoryId { get; set; }
        public string AuthorId { get; set; } = string.Empty;
        public string AuthorName { get; set; } = string.Empty;
        public virtual Story Story { get; set; }

        public string UserId { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string? Description { get; set; }

        public bool IsReviewed { get; set; } = false;
        public bool IsApproved { get; set; } = false;
        public DateTime ReportDate { get; set; }

        public string? AdminComments { get; set; }
    }
}
