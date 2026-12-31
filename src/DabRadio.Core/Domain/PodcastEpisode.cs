using System.Globalization;

namespace DabRadio.Core.Domain;

/// <summary>An episode as the show's RSS feed lists it: the title and date shown in the row, the enclosure the player streams.</summary>
public sealed record PodcastEpisode(
    string Id,
    string ShowId,
    string ShowName,
    string Title,
    DateTimeOffset? PublishedUtc,
    string? Duration,
    string EnclosureUrl)
{
    /// <summary>The published date as "d MMM yyyy" (invariant, UTC); null when the feed carries no date.</summary>
    public string? PublishedText => PublishedUtc?.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>The duration as "48 min"; null when the feed's <c>itunes:duration</c> is missing, unparseable or under a minute.</summary>
    public string? DurationText
    {
        get
        {
            var minutes = ParseMinutes(Duration);
            return minutes is null or < 1 ? null : $"{minutes} min";
        }
    }

    /// <summary>Parses "00:48:00", "48:00" or "2880" into minutes; null when it is none of those or holds no positive number.</summary>
    private static int? ParseMinutes(string? duration)
    {
        if (string.IsNullOrWhiteSpace(duration))
        {
            return null;
        }

        var parts = duration.Split(':');
        if (parts.Length is > 3)
        {
            return null;
        }

        var seconds = 0;
        foreach (var part in parts)
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
            {
                return null;
            }

            // parts are "hh:mm:ss", "mm:ss" or "ss": each shifts the total up one unit, the last being seconds.
            seconds = seconds * 60 + value;
        }

        return seconds < 60 ? null : seconds / 60;
    }
}
