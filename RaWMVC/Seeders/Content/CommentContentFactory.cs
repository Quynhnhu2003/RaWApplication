
namespace RaWMVC.Seeders.Content;

public static class CommentContentFactory
{
    public const int MaxLength = 300;

    private static readonly Dictionary<string, string[]> GenreTopics =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Fantasy"] = new[]
            {
                "the world-building",
                "the fantasy setting",
                "the sense of discovery",
                "the imaginative atmosphere"
            },
            ["Romance"] = new[]
            {
                "the emotional development",
                "the relationships",
                "the romantic atmosphere",
                "the characters' feelings"
            },
            ["Adventure"] = new[]
            {
                "the sense of adventure",
                "the journey",
                "the unfolding challenges",
                "the sense of discovery"
            },
            ["Mystery"] = new[]
            {
                "the unanswered questions",
                "the mysterious atmosphere",
                "the sense of uncertainty",
                "the gradual development of the mystery"
            },
            ["Slice of Life"] = new[]
            {
                "the everyday moments",
                "the relatable atmosphere",
                "the simple details",
                "the character interactions"
            },
            ["Science Fiction"] = new[]
            {
                "the futuristic setting",
                "the science fiction elements",
                "the imaginative world",
                "the possibilities of this universe"
            },
            ["Action"] = new[]
            {
                "the pacing",
                "the tension",
                "the energetic atmosphere",
                "the unfolding conflict"
            },
            ["Drama"] = new[]
            {
                "the emotional tension",
                "the character development",
                "the relationships",
                "the emotional atmosphere"
            },
            ["Thriller"] = new[]
            {
                "the suspense",
                "the tension",
                "the uncertain atmosphere",
                "the pacing"
            },
            ["Historical"] = new[]
            {
                "the historical setting",
                "the atmosphere of the period",
                "the cultural details",
                "the sense of another era"
            },
            ["Horror"] = new[]
            {
                "the unsettling atmosphere",
                "the sense of dread",
                "the tension",
                "the mysterious setting"
            },
            ["Comedy"] = new[]
            {
                "the lighthearted atmosphere",
                "the humor",
                "the entertaining style",
                "the character interactions"
            },
            ["Supernatural"] = new[]
            {
                "the supernatural atmosphere",
                "the unusual setting",
                "the mysterious elements",
                "the sense of the unknown"
            },
            ["School Life"] = new[]
            {
                "the school setting",
                "the friendships",
                "the relatable experiences",
                "the everyday interactions"
            },
            ["Psychological"] = new[]
            {
                "the emotional complexity",
                "the characters' motivations",
                "the psychological tension",
                "the inner conflicts"
            }
        };

    private static readonly string[] GeneralTopics =
    {
        "the writing style",
        "the atmosphere",
        "the storytelling",
        "the development of the story"
    };

    private static readonly string[] Reactions =
    {
        "I'm interested in",
        "I would love to see more of",
        "I'm curious about",
        "I really appreciate the focus on",
        "I'm looking forward to exploring"
    };

    private static readonly string[] CharacterComments =
    {
        "I'm curious to see how the characters develop.",
        "I wonder what motivates the characters most.",
        "I'd love to understand the characters better.",
        "I'm interested in their different perspectives.",
        "I hope we learn more about their backgrounds.",
        "I'm looking forward to their development.",
        "The characters are what keep me reading.",
        "I'm interested in the choices they will make."
    };

    private static readonly string[] Predictions =
    {
        "I wonder where the story will go from here.",
        "I'm curious about what might happen next.",
        "I have a feeling there is more to discover.",
        "I wonder how everything will come together.",
        "Looking forward to seeing how this develops.",
        "I'm trying to guess what comes next.",
        "I wonder what challenges are still ahead.",
        "There are so many possible directions for this story."
    };

    private static readonly string[] Encouragements =
    {
        "Thank you for sharing your work!",
        "Keep writing. I'm enjoying the journey.",
        "I appreciate the effort behind this story.",
        "Looking forward to reading more!",
        "Wishing you the best with your writing.",
        "I'm glad I discovered this story.",
        "Thanks for taking the time to write this.",
        "Please keep sharing your creativity."
    };

    private static readonly string[] Feedback =
    {
        "I'd love to see more details about",
        "It would be interesting to explore",
        "I hope future chapters expand on",
        "I'd enjoy learning more about",
        "I'm hoping for more development of"
    };

    private static readonly string[] ShortComments =
    {
        "Enjoyed reading this!",
        "Worth reading!",
        "Really interesting!",
        "Glad I found this.",
        "Nice chapter!",
        "Thanks for sharing!",
        "Enjoying the story so far.",
        "Looking forward to more.",
        "This caught my attention.",
        "Happy to keep reading."
    };

    private static readonly string[] Endings =
    {
        "",
        "",
        "",
        " Thanks for sharing!",
        " Looking forward to more.",
        " I'm glad I started reading.",
        " Keep up the good work!",
        " I'm interested to see what comes next.",
        " This is an interesting read.",
        " Thanks for the chapter."
    };

    public static string Generate(
        string? genre,
        Random random)
    {
        var topics =
            genre != null &&
            GenreTopics.TryGetValue(genre, out var values)
                ? values
                : GeneralTopics;

        string topic = Pick(topics, random);

        int roll = random.Next(100);

        string content;

        if (roll < 30)
        {
            // Chapter impressions: 30%
            content = $"{Pick(Reactions, random)} {topic}.";
        }
        else if (roll < 55)
        {
            // Characters: 25%
            content = Pick(CharacterComments, random);
        }
        else if (roll < 70)
        {
            // Predictions: 15%
            content = Pick(Predictions, random);
        }
        else if (roll < 85)
        {
            // Encouragement: 15%
            content = Pick(Encouragements, random);
        }
        else if (roll < 95)
        {
            // Constructive feedback: 10%
            content = $"{Pick(Feedback, random)} {topic}.";
        }
        else
        {
            // Short reactions: 5%
            content = Pick(ShortComments, random);
        }

        if (roll < 95)
        {
            string ending = Pick(Endings, random);

            if (!string.IsNullOrWhiteSpace(ending) &&
                !content.Contains(
                    ending.Trim(),
                    StringComparison.OrdinalIgnoreCase))
            {
                content += ending;
            }
        }

        content = content.Trim();

        if (string.IsNullOrWhiteSpace(content) ||
            content.Length > MaxLength)
        {
            throw new InvalidOperationException(
                "Invalid generated comment content.");
        }

        return content;
    }

    private static string Pick(
        string[] values,
        Random random)
    {
        return values[random.Next(values.Length)];
    }
}
