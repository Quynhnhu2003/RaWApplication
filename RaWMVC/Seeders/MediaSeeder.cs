
using RaWMVC.Data;
using RaWMVC.Data.Entities;
using RaWMVC.Enums;

namespace RaWMVC.Seeders;

public static class MediaSeeder
{
    private static readonly Dictionary<string, string> CoverImages =
        new(StringComparer.OrdinalIgnoreCase)
    {
        ["Fantasy"] = "img_cover_Fantasy.jpg",
        ["Romance"] = "img_cover_romance.jpg",
        ["Adventure"] = "img_cover_Action_and_Adventure.jpg",
        ["Mystery"] = "img_cover_Thriller.jpg",
        ["Slice of Life"] = "img_cover_romance.jpg",
        ["Science Fiction"] = "img_cover_Science_Fiction.jpg",
        ["Action"] = "img_cover_Action_and_Adventure.jpg",
        ["Drama"] = "img_cover_romance.jpg",
        ["Thriller"] = "img_cover_Thriller.jpg",
        ["Historical"] = "img_cover_Fantasy.jpg",
        ["Horror"] = "img_cover_Horror.jpg",
        ["Comedy"] = "img_cover_Fanfiction.jpg",
        ["Supernatural"] = "img_cover_Magical_Realism.jpg",
        ["School Life"] = "img_cover_Fanfiction.jpg",
        ["Psychological"] = "img_cover_Thriller.jpg"
    };

    public static void ValidateAssets(string webRootPath)
    {
        foreach (var fileName in CoverImages.Values.Distinct())
        {
            var path = Path.Combine(
                webRootPath,
                "assets",
                "img",
                fileName);

            if (!File.Exists(path))
            {
                throw new FileNotFoundException(
                    $"Missing demo cover image: {path}");
            }
        }

        Console.WriteLine(
            "Demo cover images validated successfully.");
    }

    public static Medium CreateStoryCover(
        RaWDbContext context,
        string webRootPath,
        string storyTitle,
        string genreName,
        Guid storyId,
        int position)
    {
        if (!CoverImages.TryGetValue(
            genreName, out var sourceFileName))
        {
            throw new InvalidOperationException(
                $"No cover configured for genre: {genreName}");
        }

        var sourcePath = Path.Combine(
            webRootPath,
            "assets",
            "img",
            sourceFileName);

        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException(
                "Cover image not found.",
                sourcePath);
        }

        var destinationDirectory = Path.Combine(
            webRootPath,
            "storyImg");

        Directory.CreateDirectory(destinationDirectory);

        var extension = Path.GetExtension(sourceFileName)
            .TrimStart('.')
            .ToLowerInvariant();

        var fileName = $"demo-{storyId:N}";

        var destinationPath = Path.Combine(
            destinationDirectory,
            $"{fileName}.{extension}");

        if (!File.Exists(destinationPath))
        {
            File.Copy(
                sourcePath,
                destinationPath,
                overwrite: false);
        }

        var media = new Medium
        {
            Id = Guid.NewGuid(),
            Name = storyTitle.Length > 100
                ? storyTitle[..100]
                : storyTitle,
            FileName = fileName,
            Extension = extension,
            Type = MediaTypeEnum.Image,
            Position = position
        };

        context.Media.Add(media);

        return media;
    }
}
