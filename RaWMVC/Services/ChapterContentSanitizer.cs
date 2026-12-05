
using Ganss.Xss;

namespace RaWMVC.Services
{
    public static class ChapterContentSanitizer
    {
        public static string Sanitize(string? content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return string.Empty;

            var sanitizer = new HtmlSanitizer();

            sanitizer.AllowedTags.Clear();

            string[] allowedTags =
            {
                "p", "br", "div", "span",
                "strong", "b", "em", "i",
                "u", "s", "del",
                "h1", "h2", "h3", "h4",
                "blockquote", "hr",
                "ul", "ol", "li",
                "sup", "sub"
            };

            foreach (var tag in allowedTags)
            {
                sanitizer.AllowedTags.Add(tag);
            }

            sanitizer.AllowedAttributes.Clear();

            return sanitizer.Sanitize(content);
        }
    }
}
