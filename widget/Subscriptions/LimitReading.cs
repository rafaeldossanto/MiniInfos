using MiniInfos.Providers;
using MiniInfos.UI.Formatting;

namespace MiniInfos.Subscriptions;

/// <summary>One plan limit as the dashboard shows it: whose, which window, how much of it is used and when it resets.</summary>
public sealed record LimitReading(string ProviderId, string Label, double PercentUsed, DateTimeOffset? ResetsAt)
{
    /// <summary>
    /// The limits a page read from the account: its two windows, or each window of each quota group. Windows with no
    /// reading (Gemini and Kimi only count tokens) give none, and neither do readings whose window has reset since,
    /// so the dashboard never shows a made-up or stale percentage.
    /// </summary>
    public static IReadOnlyList<LimitReading> Of(string providerId, UsagePage page, DateTimeOffset now)
    {
        var windows = page.QuotaGroups is { Count: > 0 } groups
            ? groups.SelectMany(group => group.Windows.Select(window => (Label: $"{group.Title} · {Format.WindowLabel(window.Length)}", Window: window)))
            : new[] { page.ShortWindow, page.LongWindow }.Select(line => (Label: line.Label ?? Format.WindowLabel(line.Window.Length), line.Window));

        return windows
            .Where(pair => pair.Window.Limit is { } limit && (limit.ResetsAtTime is not { } reset || reset > now))
            .Select(pair => Reading(providerId, pair.Label, pair.Window))
            .ToArray();
    }

    private static LimitReading Reading(string providerId, string label, PlanWindow window) =>
        new(providerId, label, window.Limit!.PercentUsed, window.Limit.ResetsAtTime);
}
