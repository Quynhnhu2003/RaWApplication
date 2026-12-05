using Bogus;
using System.Net;

namespace RaWMVC.Seeders.Content;

public static class ChapterContentFactory
{
    private static readonly string[] OpeningTitles =
    {
        "A New Beginning",
        "The First Encounter",
        "An Unexpected Arrival",
        "Before Everything Changed",
        "The Journey Begins"
    };

    private static readonly string[] MiddleTitles =
    {
        "An Unexpected Discovery",
        "Beyond the Silence",
        "A Difficult Decision",
        "Hidden Truths",
        "A Moment of Doubt",
        "The Turning Point",
        "A Promise Unbroken",
        "Shadows of the Past",
        "Between Hope and Fear",
        "An Uncertain Future",
        "The Road Ahead",
        "Secrets Revealed",
        "Against All Odds",
        "A Change of Heart",
        "What Remains"
    };

    private static readonly string[] EndingTitles =
    {
        "The Final Chapter",
        "A Place to Belong",
        "Until We Meet Again",
        "Beyond the Horizon",
        "A Promise for Tomorrow"
    };

    public static string GenerateTitle(
        int position,
        int totalChapters,
        bool isCompleted,
        Random random)
    {
        string[] titles;

        if (position == 1)
        {
            titles = OpeningTitles;
        }
        else if (position == totalChapters && isCompleted)
        {
            titles = EndingTitles;
        }
        else
        {
            titles = MiddleTitles;
        }

        var title = titles[random.Next(titles.Length)];

        return $"Chapter {position}: {title}";
    }

    public static string GenerateContent(
        string storyTitle,
        string chapterTitle,
        int position,
        Faker faker,
        Random random)
    {
        var paragraphs = new List<string>();

        int paragraphCount = random.Next(8, 16);

        for (int i = 0; i < paragraphCount; i++)
        {
            var paragraph = faker.Lorem.Paragraph(
                random.Next(4, 8));

            paragraphs.Add(
                $"<p>{WebUtility.HtmlEncode(paragraph)}</p>");
        }

        return string.Join(
            Environment.NewLine,
            paragraphs);
    }
}