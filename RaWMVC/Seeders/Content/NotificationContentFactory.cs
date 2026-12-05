using RaWMVC.Commons;

namespace RaWMVC.Seeders.Content;

public enum NotificationKind
{
    ChapterLike,
    ChapterComment,
    NewFollower,
    NewStory,
    NewChapter,
    CommunityPost,
    CommunityReply,
    Other
}

public static class NotificationContentFactory
{
    public const int MaxMessageLength =
        Constants.MAXLENGTH_EntitiesDescription;

    public static string CreateMessage(
        NotificationKind kind,
        string username,
        string? storyTitle = null,
        string? chapterTitle = null)
    {
        username = string.IsNullOrWhiteSpace(username)
            ? "A RaW member"
            : username.Trim();

        storyTitle = storyTitle?.Trim();
        chapterTitle = chapterTitle?.Trim();

        var message = kind switch
        {
            NotificationKind.ChapterLike =>
                $"{username} liked your chapter " +
                $"'{chapterTitle}' in '{storyTitle}'.",

            NotificationKind.ChapterComment =>
                $"{username} commented on your chapter " +
                $"'{chapterTitle}'.",

            NotificationKind.NewFollower =>
                $"{username} started following you.",

            NotificationKind.NewStory =>
                $"{username} published a new story " +
                $"'{storyTitle}'.",

            NotificationKind.NewChapter =>
                $"{username} published a new chapter " +
                $"'{chapterTitle}' in '{storyTitle}'.",

            NotificationKind.CommunityPost =>
                $"{username} has posted a new update.",

            NotificationKind.CommunityReply =>
                $"{username} replied to your post.",

            _ => $"{username} shared a new update."
        };

        return LimitMessage(message);
    }

    public static string LimitMessage(string message)
    {
        message = message.Trim();

        if (message.Length <= MaxMessageLength)
            return message;

        var length = MaxMessageLength - 3;

        // Avoid splitting a UTF-16 surrogate pair.
        if (length > 0 &&
            char.IsHighSurrogate(message[length - 1]))
        {
            length--;
        }

        return message[..length].TrimEnd() + "...";
    }

    public static string CreateLink(
        NotificationKind kind,
        Guid referenceId)
    {
        if (referenceId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid notification reference.");
        }

        return kind switch
        {
            NotificationKind.ChapterLike or
            NotificationKind.ChapterComment or
            NotificationKind.NewChapter =>
                $"/Chapter/Detail?idChapter={referenceId:D}",

            NotificationKind.NewStory =>
                $"/Story/Detail?idStory={referenceId:D}",

            NotificationKind.NewFollower =>
                $"/Profile/Index?userId={referenceId:D}",

            NotificationKind.CommunityPost or
            NotificationKind.CommunityReply =>
                $"/Post/Detail?idPost={referenceId:D}",

            _ => throw new ArgumentException(
                "Unsupported notification type.")
        };
    }

    public static NotificationKind DetectKind(
        string? message,
        string? username = null)
    {
        if (string.IsNullOrWhiteSpace(message))
            return NotificationKind.Other;

        var text = message.Trim();

        // Remove the sender prefix before classification.
        if (!string.IsNullOrWhiteSpace(username))
        {
            var prefix = username.Trim() + " ";

            if (text.StartsWith(
                prefix,
                StringComparison.OrdinalIgnoreCase))
            {
                text = text[prefix.Length..];
            }
            else
            {
                return NotificationKind.Other;
            }
        }

        if (text.StartsWith("liked your chapter",
            StringComparison.OrdinalIgnoreCase))
            return NotificationKind.ChapterLike;

        if (text.StartsWith("commented on your chapter",
            StringComparison.OrdinalIgnoreCase))
            return NotificationKind.ChapterComment;

        if (text.StartsWith("started following you",
            StringComparison.OrdinalIgnoreCase))
            return NotificationKind.NewFollower;

        if (text.StartsWith("published a new story",
            StringComparison.OrdinalIgnoreCase))
            return NotificationKind.NewStory;

        if (text.StartsWith("published a new chapter",
            StringComparison.OrdinalIgnoreCase))
            return NotificationKind.NewChapter;

        if (text.StartsWith("has posted a new update",
            StringComparison.OrdinalIgnoreCase))
            return NotificationKind.CommunityPost;

        if (text.StartsWith("replied to your post",
            StringComparison.OrdinalIgnoreCase))
            return NotificationKind.CommunityReply;

        return NotificationKind.Other;
    }

    public static string GetCategory(
        NotificationKind kind)
    {
        return kind switch
        {
            NotificationKind.ChapterLike or
            NotificationKind.ChapterComment or
            NotificationKind.NewStory or
            NotificationKind.NewChapter =>
                "reading",

            NotificationKind.NewFollower =>
                "social",

            NotificationKind.CommunityPost or
            NotificationKind.CommunityReply =>
                "community",

            _ => "other"
        };
    }
}