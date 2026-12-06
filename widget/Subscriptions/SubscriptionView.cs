using MiniInfos.Providers;
using MiniInfos.UI.Formatting;

namespace MiniInfos.Subscriptions;

/// <summary>One limit, ready to draw: its bar's fill from 0 to 100 and the theme brush for it.</summary>
public sealed record LimitView(string Label, double Percent, string PercentText, string Brush, string? Reset);

/// <summary>
/// One subscription as the dashboard draws it, every number already formatted in the app's language. A view binds
/// to these and decides only the look, so swapping the design never touches the counting.
/// </summary>
/// <param name="CycleProgress">How much of the cycle has gone by, from 0 to 100, for a progress bar.</param>
/// <param name="TokensDetail">Entrada, cache and saída of the cycle's tokens, for a tooltip.</param>
public sealed record SubscriptionView(
    string Id,
    string Plan,
    IReadOnlyList<string> ProviderIds,
    string Price,
    string MonthlyPrice,
    string Renewal,
    double CycleProgress,
    string Cycle,
    string Spent,
    string Tokens,
    string TokensDetail,
    string CostPerMillion,
    IReadOnlyList<LimitView> Limits,
    LimitView? Tightest);

/// <summary>What one currency's subscriptions cost together.</summary>
public sealed record TotalView(string Monthly, string Yearly, string SpentThisCycle);

/// <summary>The whole dashboard, formatted: a line per subscription and a total per currency.</summary>
public sealed record DashboardView(IReadOnlyList<SubscriptionView> Subscriptions, IReadOnlyList<TotalView> Totals, string Tokens, string Summary)
{
    public bool IsEmpty => Subscriptions.Count == 0;

    public static DashboardView Of(SubscriptionDashboard dashboard, DateTimeOffset now) => new(
        dashboard.Items.Select(item => Subscription(item, now)).ToArray(),
        dashboard.Totals.Select(Total).ToArray(),
        L.Format("{0} tokens nos ciclos atuais", Format.Count(dashboard.Tokens.Total)),
        Count(dashboard));

    public static SubscriptionView Subscription(SubscriptionUsage item, DateTimeOffset now)
    {
        var subscription = item.Subscription;
        var currency = subscription.Currency;
        var limits = item.Limits.Select(limit => Limit(limit, now)).ToArray();
        var tightest = item.Tightest is { } tight ? Limit(tight, now) : null;

        return new(
            subscription.Id,
            subscription.Plan,
            subscription.ProviderIds,
            L.Format(subscription.Period == BillingPeriod.Yearly ? "{0}/ano" : "{0}/mês", Format.Money(subscription.Price, currency)),
            L.Format("{0}/mês", Format.Money(subscription.MonthlyPrice, currency)),
            Renewal(item, now),
            item.Elapsed * 100,
            L.Format("{0} a {1} · {2} do ciclo", Format.Day(item.Cycle.StartsOn), Format.Day(item.Cycle.EndsOn), Format.Percent(item.Elapsed * 100)),
            L.Format("{0} usados de {1}", Format.Money(item.Spent, currency), Format.Money(subscription.Price, currency)),
            L.Format("{0} tokens no ciclo", Format.Count(item.Tokens.Total)),
            Format.Breakdown(item.Tokens, Format.Full),
            item.CostPerMillionTokens is { } perMillion
                ? L.Format("{0} por milhão de tokens", Format.Money(perMillion, currency))
                : L.Text("sem tokens neste ciclo ainda"),
            limits,
            tightest);
    }

    private static string Renewal(SubscriptionUsage item, DateTimeOffset now) => item.DaysLeft switch
    {
        0 => L.Text("renova hoje"),
        1 => L.Text("renova amanhã"),
        var days => L.Format("renova em {0} dias · {1}", days, Format.Day(item.Cycle.EndsOn)),
    };

    private static LimitView Limit(LimitReading limit, DateTimeOffset now)
    {
        var percent = Math.Clamp(limit.PercentUsed, 0, 100);
        return new(limit.Label, percent, Format.Percent(percent), Format.LimitBrush(percent),
            limit.ResetsAt is { } at ? Format.Reset(at, now) : null);
    }

    private static TotalView Total(CurrencyTotal total) => new(
        L.Format("{0}/mês", Format.Money(total.Monthly, total.Currency)),
        L.Format("{0}/ano", Format.Money(total.Yearly, total.Currency)),
        L.Format("{0} usados nos ciclos atuais", Format.Money(total.SpentThisCycle, total.Currency)));

    private static string Count(SubscriptionDashboard dashboard) => dashboard.Items.Count switch
    {
        0 => L.Text("Nenhuma assinatura ainda"),
        1 => L.Text("1 assinatura"),
        var count => L.Format("{0} assinaturas", count),
    };
}
