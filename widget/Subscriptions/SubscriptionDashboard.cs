using MiniInfos.Providers;

namespace MiniInfos.Subscriptions;

/// <summary>
/// One subscription in its current cycle: how far the cycle has gone, the tokens its providers counted in it, their
/// plan limits now, and what it costs.
/// </summary>
/// <param name="Spent">The part of the cycle's charge already used up by time: the price times <see cref="Elapsed"/>.</param>
/// <param name="CostPerMillionTokens">What a million of this cycle's tokens has cost so far; null before any token.</param>
public sealed record SubscriptionUsage(
    Subscription Subscription,
    BillingCycle Cycle,
    double Elapsed,
    int DaysLeft,
    TokenCount Tokens,
    IReadOnlyList<LimitReading> Limits,
    decimal Spent,
    decimal? CostPerMillionTokens)
{
    /// <summary>The fullest limit: the one closest to stopping the plan, if any is read.</summary>
    public LimitReading? Tightest => Limits.MaxBy(limit => limit.PercentUsed);
}

/// <summary>What the subscriptions in one currency cost together: amounts in different currencies are never added.</summary>
public sealed record CurrencyTotal(string Currency, decimal Monthly, decimal Yearly, decimal SpentThisCycle);

/// <summary>
/// The subscriptions dashboard, worked out from the declared subscriptions, the providers' ledgers and the last pages
/// they read. Everything a view needs is here, so a new look only changes how it is drawn.
/// </summary>
public sealed record SubscriptionDashboard(IReadOnlyList<SubscriptionUsage> Items, IReadOnlyList<CurrencyTotal> Totals, TokenCount Tokens)
{
    public static SubscriptionDashboard Empty { get; } = new([], [], default);

    /// <param name="providers">Every provider the app knows: a subscription to one not installed just counts no tokens.</param>
    /// <param name="readings">Each provider's last page, for its limits.</param>
    public static SubscriptionDashboard Build(
        IEnumerable<Subscription> subscriptions,
        IEnumerable<IUsageProvider> providers,
        Func<string, UsagePage?> readings,
        DateTimeOffset now)
    {
        var byId = providers.GroupBy(provider => provider.Id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var items = subscriptions.Select(subscription => Use(subscription, byId, readings, now))
            .OrderByDescending(item => item.Subscription.MonthlyPrice)
            .ThenBy(item => item.Subscription.Plan, StringComparer.CurrentCulture)
            .ToArray();
        var totals = items.GroupBy(item => item.Subscription.Currency, StringComparer.OrdinalIgnoreCase)
            .Select(group => new CurrencyTotal(
                group.Key.ToUpperInvariant(),
                group.Sum(item => item.Subscription.MonthlyPrice),
                group.Sum(item => item.Subscription.YearlyPrice),
                group.Sum(item => item.Spent)))
            .OrderByDescending(total => total.Monthly)
            .ToArray();

        // Each provider's tokens once, even when two subscriptions pay for it: the earliest cycle start among them.
        var tokens = items.SelectMany(item => item.Subscription.ProviderIds.Select(id => (Id: id, Start: item.Cycle.Start(now))))
            .GroupBy(pair => pair.Id, StringComparer.Ordinal)
            .Aggregate(default(TokenCount), (sum, group) => sum + TokensOf(byId, group.Key, group.Min(pair => pair.Start)));

        return new(items, totals, tokens);
    }

    private static SubscriptionUsage Use(Subscription subscription, IReadOnlyDictionary<string, IUsageProvider> providers, Func<string, UsagePage?> readings, DateTimeOffset now)
    {
        var cycle = BillingCycle.Of(subscription, now);
        var start = cycle.Start(now);
        var elapsed = cycle.Elapsed(now);
        var tokens = subscription.ProviderIds.Distinct(StringComparer.Ordinal)
            .Aggregate(default(TokenCount), (sum, id) => sum + TokensOf(providers, id, start));
        var limits = subscription.ProviderIds.Distinct(StringComparer.Ordinal)
            .SelectMany(id => readings(id) is { } page ? LimitReading.Of(id, page, now) : [])
            .ToArray();
        var spent = decimal.Round(subscription.Price * (decimal)elapsed, 2);
        decimal? perMillion = tokens.Total > 0 ? decimal.Round(spent / (tokens.Total / 1_000_000m), 4) : null;

        return new(subscription, cycle, elapsed, cycle.DaysLeft(now), tokens, limits, spent, perMillion);
    }

    private static TokenCount TokensOf(IReadOnlyDictionary<string, IUsageProvider> providers, string id, DateTimeOffset start) =>
        providers.TryGetValue(id, out var provider) ? provider.TokensSince(start) : default;
}
