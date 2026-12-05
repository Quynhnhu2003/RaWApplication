
namespace RaWMVC.Seeders.Content;

public static class CommunityContentFactory
{
    public enum PostCategory
    {
        Recommendation,
        ReadingDiscussion,
        WritingExperience,
        StoryAnnouncement,
        Question,
        General
    }

    private static readonly string[] RecommendationPosts =
    {
        "I recently started reading \"{story}\" and really enjoyed the atmosphere. Has anyone else read it?",

        "If you are looking for something new to read, I would recommend giving \"{story}\" a chance.",

        "\"{story}\" has been on my reading list for a while. I finally started it today!",

        "Looking for stories similar to \"{story}\". Does anyone have any recommendations?",

        "I discovered \"{story}\" while browsing RaW. Finding new stories is one of my favorite things about this community.",

        "My reading recommendation for today is \"{story}\". I would love to hear what other readers think."
    };

    private static readonly string[] ReadingDiscussionPosts =
    {
        "What makes a fictional character memorable for you?",

        "Do you prefer reading completed stories or following ongoing stories chapter by chapter?",

        "I love stories that slowly reveal their mysteries. What kind of storytelling keeps you interested?",

        "How important is a good opening chapter when you decide whether to continue reading?",

        "Do you usually finish a story before starting another one?",

        "What makes you emotionally invested in a fictional world?",

        "I enjoy reading stories with complicated characters and meaningful relationships.",

        "Do you prefer unexpected endings or endings that provide a sense of closure?"
    };

    private static readonly string[] WritingExperiencePosts =
    {
        "Writing a little every day has helped me become more consistent.",

        "I have been practicing dialogue recently. Making conversations sound natural is harder than I expected.",

        "Sometimes the hardest part of writing is simply getting started.",

        "I am learning to focus on finishing my first draft before worrying about every small detail.",

        "Creating believable characters takes patience, but it is one of my favorite parts of writing.",

        "I spent some time reviewing my old writing today. It is interesting to see how much my style has changed.",

        "Planning a story before writing helps me stay focused, although sometimes my characters take unexpected directions.",

        "Taking a short break from writing often helps me return with fresh ideas."
    };

    private static readonly string[] AnnouncementPosts =
    {
        "I would love to introduce my story, \"{story}\", to the community. Thank you to everyone who takes the time to read it.",

        "I am continuing to work on \"{story}\" and appreciate all the support from readers.",

        "\"{story}\" is a project that means a lot to me. I hope readers enjoy exploring its world.",

        "Thank you to everyone who has been following \"{story}\". Your support motivates me to keep writing.",

        "I have been thinking about the direction of \"{story}\" and looking forward to developing its characters further.",

        "If you have read \"{story}\", I would love to hear your thoughts and constructive feedback."
    };

    private static readonly string[] QuestionPosts =
    {
        "How do you stay motivated when working on a long story?",

        "What advice would you give to someone writing their first novel?",

        "How do you organize your ideas before starting a new chapter?",

        "Does anyone have tips for writing realistic dialogue?",

        "What is your favorite way to overcome writer's block?",

        "How do you balance reading, writing, and everyday responsibilities?",

        "Do you prefer outlining your entire story or discovering the plot as you write?",

        "How do you decide when a chapter is ready to publish?"
    };

    private static readonly string[] GeneralPosts =
    {
        "Happy reading, everyone! I hope you discover something wonderful today.",

        "I am glad to be part of a community where people share their love of stories.",

        "There is something special about spending a quiet evening with a good story.",

        "Thank you to all the writers who continue sharing their creativity with us.",

        "I hope everyone is having a productive and relaxing week.",

        "Reading has become one of my favorite ways to relax after a busy day."
    };

    private static readonly string[] RecommendationReplies =
    {
        "Thank you for the recommendation! I will add it to my reading list.",

        "This sounds interesting. I have been looking for something new to read.",

        "I really enjoy discovering stories through community recommendations.",

        "I will definitely give this story a chance.",

        "Thanks for sharing. I am always looking for more reading inspiration.",

        "That sounds like something I would enjoy.",

        "I appreciate the recommendation. My reading list keeps getting longer!",

        "I have been exploring different stories recently, so this is helpful."
    };

    private static readonly string[] DiscussionReplies =
    {
        "For me, character development makes a big difference.",

        "I think it depends on the story and how the characters are written.",

        "That is an interesting question. I enjoy hearing different perspectives.",

        "I usually pay attention to the atmosphere and the emotional depth.",

        "Good pacing is really important to me.",

        "I agree. A well-written story can stay with you for a long time.",

        "I think the relationships between characters are especially important.",

        "Different genres can offer completely different reading experiences."
    };

    private static readonly string[] WritingReplies =
    {
        "I can relate to this. Writing takes a lot of patience.",

        "Small progress is still progress. Keep going!",

        "I have been working on improving my writing habits too.",

        "That is a useful reminder. It is easy to become too critical of a first draft.",

        "Consistency matters more than perfection.",

        "Taking breaks can really help when you feel stuck.",

        "Thank you for sharing your experience.",

        "I think every writer develops their own process over time."
    };

    private static readonly string[] AnnouncementReplies =
    {
        "Congratulations! Wishing you the best with your story.",

        "I am looking forward to reading more of your work.",

        "Thank you for sharing your story with the community.",

        "Keep up the great work!",

        "It is always exciting to see writers developing their projects.",

        "I hope your story reaches more readers.",

        "Good luck with your writing journey.",

        "I will check out your story when I have some reading time."
    };

    private static readonly string[] QuestionReplies =
    {
        "I usually break larger tasks into smaller, manageable goals.",

        "Experimenting with different approaches helped me find what works for me.",

        "Reading other stories can be a great source of inspiration.",

        "I think practice and patience are both important.",

        "Keeping a notebook of ideas has been useful for me.",

        "Sometimes stepping away for a while helps me see things differently.",

        "I would recommend setting realistic goals and adjusting them when needed.",

        "There is no single correct approach. Finding your own rhythm is important."
    };

    private static readonly string[] GeneralReplies =
    {
        "Thank you for the kind words!",

        "Happy reading to you too!",

        "I completely agree with this.",

        "It is wonderful to be part of this community.",

        "Wishing everyone a great day.",

        "Thanks for sharing your thoughts.",

        "This is a lovely reminder.",

        "I hope you have a wonderful week too."
    };

    private static readonly string[] PostEndings =
    {
        "",
        "",
        "",
        " I would love to hear your thoughts.",
        " What do you think?",
        " Feel free to share your experiences.",
        " Looking forward to hearing from other members."
    };

    public static string CreatePost(
        Random random,
        PostCategory category,
        string? storyTitle = null)
    {
        var templates = category switch
        {
            PostCategory.Recommendation =>
                RecommendationPosts,

            PostCategory.ReadingDiscussion =>
                ReadingDiscussionPosts,

            PostCategory.WritingExperience =>
                WritingExperiencePosts,

            PostCategory.StoryAnnouncement =>
                AnnouncementPosts,

            PostCategory.Question =>
                QuestionPosts,

            _ => GeneralPosts
        };

        var content = Pick(random, templates);

        content = content.Replace(
            "{story}",
            string.IsNullOrWhiteSpace(storyTitle)
                ? "a story on RaW"
                : storyTitle);

        content += Pick(random, PostEndings);

        return Limit(content, 1000);
    }

    public static string CreateReply(
        Random random,
        PostCategory category)
    {
        var templates = category switch
        {
            PostCategory.Recommendation =>
                RecommendationReplies,

            PostCategory.ReadingDiscussion =>
                DiscussionReplies,

            PostCategory.WritingExperience =>
                WritingReplies,

            PostCategory.StoryAnnouncement =>
                AnnouncementReplies,

            PostCategory.Question =>
                QuestionReplies,

            _ => GeneralReplies
        };

        return Limit(
            Pick(random, templates),
            300);
    }

    private static string Pick(
        Random random,
        string[] values)
    {
        return values[random.Next(values.Length)];
    }

    private static string Limit(
        string content,
        int maxLength)
    {
        content = content.Trim();

        return content.Length <= maxLength
            ? content
            : content[..maxLength].Trim();
    }
}
