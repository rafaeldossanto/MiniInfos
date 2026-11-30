namespace MiniInfos.Subscriptions;

/// <summary>
/// A plan the person pays for, as they declared it: no provider tells the app which plan an account has or what
/// it costs, so the price, its currency and the day the first charge fell on all come from the person.
/// </summary>
/// <param name="Id">Names it among the saved subscriptions; never shown.</param>
/// <param name="Plan">Its name, as the dashboard shows it: "Claude Max 5x".</param>
/// <param name="ProviderIds">The providers whose usage it pays for: one Google plan covers Gemini and Antigravity.</param>
/// <param name="Price">What one charge costs, in <paramref name="Currency"/>.</param>
/// <param name="Currency">An ISO 4217 code, "USD" or "BRL": totals are kept apart by currency, never converted.</param>
/// <param name="StartedOn">The day of a charge, the first or any later one: every cycle starts on its day of the month.</param>
/// <param name="CatalogId">The <see cref="PlanCatalog"/> entry it started from, if any; the price stays the person's.</param>
public sealed record Subscription(
    string Id,
    string Plan,
    IReadOnlyList<string> ProviderIds,
    decimal Price,
    string Currency,
    BillingPeriod Period,
    DateOnly StartedOn,
    string? CatalogId = null)
{
    /// <summary>What it costs a month: a yearly charge spread over its twelve months.</summary>
    public decimal MonthlyPrice => decimal.Round(Price / Period.Months(), 2);

    /// <summary>What it costs a year.</summary>
    public decimal YearlyPrice => Period == BillingPeriod.Yearly ? Price : Price * 12;

    public static Subscription New(string plan, IReadOnlyList<string> providerIds, decimal price, string currency, BillingPeriod period, DateOnly startedOn, string? catalogId = null) =>
        new(Guid.NewGuid().ToString("N"), plan, providerIds, price, currency, period, startedOn, catalogId);

    /// <summary>A subscription from the catalog at its reference price, charged from <paramref name="startedOn"/>.</summary>
    public static Subscription From(PlanOption option, DateOnly startedOn) =>
        New(option.Name, option.ProviderIds, option.Price, option.Currency, option.Period, startedOn, option.Id);
}
