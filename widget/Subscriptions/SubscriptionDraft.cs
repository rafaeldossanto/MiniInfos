using System.Globalization;

namespace MiniInfos.Subscriptions;

/// <summary>
/// What the person typed to add a subscription, before it is one: the price as text, in the app's language or with
/// a dot, and a charge day that may be missing. <see cref="Build"/> says what is wrong in words the form can show.
/// </summary>
public sealed record SubscriptionDraft(
    string Plan,
    IReadOnlyList<string> ProviderIds,
    string Price,
    string Currency,
    BillingPeriod Period,
    DateOnly? ChargedOn,
    string? CatalogId = null)
{
    /// <summary>The catalog plan's draft, at its reference price, for the person to check.</summary>
    public static SubscriptionDraft From(PlanOption option, DateOnly chargedOn, CultureInfo culture) =>
        new(option.Name, option.ProviderIds, option.Price.ToString("0.00", culture), option.Currency, option.Period, chargedOn, option.Id);

    /// <returns>The subscription, or null with <paramref name="error"/> saying why.</returns>
    public Subscription? Build(CultureInfo culture, out string? error)
    {
        error = Problem(culture, out var price);
        return error is null
            ? Subscription.New(Plan.Trim(), ProviderIds.Distinct(StringComparer.Ordinal).ToArray(), price, Currency.Trim().ToUpperInvariant(), Period, ChargedOn!.Value, CatalogId)
            : null;
    }

    /// <summary>A price as people type it: "1.234,50" or "99,90" in Portuguese, "99.90" in either language.</summary>
    public static bool TryParsePrice(string text, CultureInfo culture, out decimal price)
    {
        var trimmed = text.Trim();
        foreach (var symbol in new[] { "R$", "US$", "$", "€", "£" }) trimmed = trimmed.Replace(symbol, "", StringComparison.Ordinal);
        trimmed = trimmed.Trim();
        return (decimal.TryParse(trimmed, NumberStyles.Number, culture, out price) && !LooksMisread(trimmed, culture))
            || decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out price);
    }

    private string? Problem(CultureInfo culture, out decimal price)
    {
        price = 0;
        if (string.IsNullOrWhiteSpace(Plan)) return L.Text("Dê um nome ao plano.");
        if (ProviderIds.Count == 0) return L.Text("Escolha a IA que o plano paga.");
        if (!TryParsePrice(Price, culture, out price) || price < 0) return L.Text("Digite o preço, como 99,90.");
        if (Currency.Trim().Length != 3) return L.Text("Escolha a moeda.");
        if (ChargedOn is null) return L.Text("Escolha o dia de uma cobrança.");

        return null;
    }

    /// <summary>
    /// "99.90" in Portuguese parses as 9990, the dot read as a thousands separator: a group of other than three digits
    /// after the culture's group separator means the person meant a decimal point.
    /// </summary>
    private static bool LooksMisread(string text, CultureInfo culture)
    {
        var group = culture.NumberFormat.NumberGroupSeparator;
        var at = text.LastIndexOf(group, StringComparison.Ordinal);
        if (at < 0 || text.Contains(culture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal)) return false;

        return text.Length - at - group.Length != 3;
    }
}
