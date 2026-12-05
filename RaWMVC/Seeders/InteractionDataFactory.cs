
namespace RaWMVC.Seeders;

public static class InteractionDataFactory
{
    public static T PickWeighted<T>(
        IReadOnlyList<T> items,
        IReadOnlyList<double> weights,
        Random random)
    {
        if (items.Count == 0 ||
            items.Count != weights.Count)
        {
            throw new InvalidOperationException(
                "Invalid weighted selection data.");
        }

        if (weights.Any(w =>
            !double.IsFinite(w) || w < 0))
        {
            throw new InvalidOperationException(
                "Invalid selection weights.");
        }

        double totalWeight = weights.Sum();

        if (totalWeight <= 0)
        {
            throw new InvalidOperationException(
                "Total weight must be positive.");
        }

        double selected =
            random.NextDouble() * totalWeight;

        for (int i = 0; i < items.Count; i++)
        {
            selected -= weights[i];

            if (selected < 0)
                return items[i];
        }

        return items[^1];
    }

    public static DateTime GenerateActivityDate(
        DateTime publishDate,
        DateTime joinedDate,
        DateTime historyStart,
        DateTime now,
        Random random)
    {
        var earliest = new[]
        {
            publishDate,
            joinedDate,
            historyStart
        }.Max();

        if (earliest > now)
        {
            throw new InvalidOperationException(
                "Invalid activity date range.");
        }

        var availableSeconds =
            (now - earliest).TotalSeconds;

        return earliest.AddSeconds(
            random.NextDouble() * availableSeconds);
    }

    public static double GetStoryWeight(int rank)
    {
        if (rank < 10)
            return 240.0;

        if (rank < 30)
            return 90.0;

        if (rank < 70)
            return 30.0;

        if (rank < 100)
            return 16.0;

        return 12.0;
    }

    public static double GetChapterWeight(int position)
    {
        return 1.0 / Math.Pow(
            Math.Max(position, 1),
            0.35);
    }
}
