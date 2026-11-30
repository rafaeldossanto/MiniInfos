using System.Globalization;

namespace MiniInfos.Providers;

public sealed record RateLimit(string Kind, double PercentUsed, string? ResetsAt)
{
    public DateTimeOffset? ResetsAtTime =>
        DateTimeOffset.TryParse(ResetsAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)
            ? time
            : null;

    /// <summary>
    /// The current reading among several of one kind: the current window is the one that resets last,
    /// and inside a window the use only grows, so its highest reading is the newest.
    /// </summary>
    public static RateLimit Newest(IEnumerable<RateLimit> readings) =>
        readings.OrderByDescending(limit => limit.ResetsAtTime ?? DateTimeOffset.MinValue).ThenByDescending(limit => limit.PercentUsed).First();
}
