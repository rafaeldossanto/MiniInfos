using MiniInfos.Providers;
using MiniInfos.Subscriptions;

namespace MiniInfos.Tests.Subscriptions;

public sealed class SubscriptionDashboardTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 16, 0, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void ASubscriptionCountsItsProvidersTokensFromTheCycleStartAndPricesThem()
    {
        var claude = new Ledger("claude", (Now.AddDays(-20), 999), (Now.AddDays(-15), 1_500_000), (Now.AddDays(-1), 500_000));
        var subscription = Monthly("max", "Claude Max 5x", 100m, "USD", new DateOnly(2026, 10, 1), "claude");

        var item = Assert.Single(SubscriptionDashboard.Build([subscription], [claude], _ => null, Now).Items);

        Assert.Equal((new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 1)), (item.Cycle.StartsOn, item.Cycle.EndsOn));
        Assert.Equal(2_000_000, item.Tokens.Total);
        Assert.Equal(15, item.DaysLeft);
        Assert.Equal(50m, item.Spent);
        Assert.Equal(25m, item.CostPerMillionTokens);
    }

    [Fact]
    public void OnePlanSumsEveryProviderItPaysForAndShowsTheirLimits()
    {
        var gemini = new Ledger("gemini", (Now.AddDays(-2), 300));
        var antigravity = new Ledger("antigravity", (Now.AddDays(-2), 700));
        var google = new Subscription("google", "Google AI Pro", ["gemini", "antigravity"], 19.99m, "USD", BillingPeriod.Monthly, new DateOnly(2026, 11, 10));
        var pages = new Dictionary<string, UsagePage> { ["antigravity"] = Page(80, resetsIn: TimeSpan.FromHours(2)) };

        var item = Assert.Single(SubscriptionDashboard.Build([google], [gemini, antigravity], pages.GetValueOrDefault, Now).Items);

        Assert.Equal(1_000, item.Tokens.Total);
        Assert.Equal(80, Assert.Single(item.Limits).PercentUsed);
        Assert.Equal("antigravity", item.Tightest!.ProviderId);
    }

    [Fact]
    public void LimitsWithoutAReadingOrAlreadyResetAreLeftOut()
    {
        var page = Page(95, resetsIn: TimeSpan.FromMinutes(-1)) with
        {
            LongWindow = new WindowLine(new PlanWindow(TimeSpan.FromDays(7), null), default),
        };

        Assert.Empty(LimitReading.Of("claude", page, Now));
    }

    [Fact]
    public void TotalsAreKeptPerCurrencyWithYearlyPlansSpreadOverTheirMonths()
    {
        var subscriptions = new[]
        {
            Monthly("pro", "Claude Pro", 20m, "USD", new DateOnly(2026, 11, 1), "claude"),
            Monthly("plus", "ChatGPT Plus", 20m, "USD", new DateOnly(2026, 11, 1), "codex"),
            new Subscription("google", "Google AI Pro", ["gemini"], 1_200m, "brl", BillingPeriod.Yearly, new DateOnly(2026, 5, 16)),
        };

        var dashboard = SubscriptionDashboard.Build(subscriptions, [], _ => null, Now);

        Assert.Equal(["google", "plus", "pro"], dashboard.Items.Select(item => item.Subscription.Id));
        var brl = dashboard.Totals.Single(total => total.Currency == "BRL");
        var usd = dashboard.Totals.Single(total => total.Currency == "USD");
        // 184 of the yearly cycle's 365 days have gone by.
        Assert.Equal((100m, 1_200m, 604.93m), (brl.Monthly, brl.Yearly, brl.SpentThisCycle));
        Assert.Equal((40m, 480m, 20m), (usd.Monthly, usd.Yearly, usd.SpentThisCycle));
        Assert.All(dashboard.Items, item => Assert.Null(item.CostPerMillionTokens));
    }

    [Fact]
    public void TheDashboardTotalCountsAProviderOnceWhenTwoPlansPayForIt()
    {
        var claude = new Ledger("claude", (Now.AddDays(-10), 100), (Now.AddDays(-1), 10));
        var subscriptions = new[]
        {
            Monthly("a", "Claude Pro", 20m, "USD", new DateOnly(2026, 11, 1), "claude"),
            Monthly("b", "Claude Max 5x", 100m, "USD", new DateOnly(2026, 11, 14), "claude"),
        };

        var dashboard = SubscriptionDashboard.Build(subscriptions, [claude], _ => null, Now);

        Assert.Equal(110, dashboard.Tokens.Total);
        Assert.Equal([10L, 110L], dashboard.Items.Select(item => item.Tokens.Total));
    }

    [Fact]
    public void TheViewFormatsPricesRenewalAndCostInTheAppLanguage()
    {
        var claude = new Ledger("claude", (Now.AddDays(-1), 2_000_000));
        var dashboard = SubscriptionDashboard.Build([Monthly("max", "Claude Max 5x", 100m, "BRL", new DateOnly(2026, 10, 1), "claude")], [claude],
            _ => Page(72.4, TimeSpan.FromHours(3)), Now);

        var view = DashboardView.Of(dashboard, Now);
        var row = Assert.Single(view.Subscriptions);

        Assert.Equal("R$ 100,00/mês", row.Price);
        Assert.Equal("renova em 15 dias · 1 dez", row.Renewal);
        Assert.Equal("R$ 50,00 usados de R$ 100,00", row.Spent);
        Assert.Equal("R$ 25,00 por milhão de tokens", row.CostPerMillion);
        Assert.Equal("2M tokens no ciclo", row.Tokens);
        Assert.Equal(50, row.CycleProgress, 6);
        Assert.Equal(("72%", "Warning"), (row.Tightest!.PercentText, row.Tightest.Brush));
        Assert.Equal("R$ 100,00/mês", Assert.Single(view.Totals).Monthly);
        Assert.Equal("1 assinatura", view.Summary);
    }

    [Fact]
    public void AnEmptyDashboardSaysSo()
    {
        var view = DashboardView.Of(SubscriptionDashboard.Build([], [], _ => null, Now), Now);

        Assert.True(view.IsEmpty);
        Assert.Equal("Nenhuma assinatura ainda", view.Summary);
    }

    private static Subscription Monthly(string id, string plan, decimal price, string currency, DateOnly charged, string provider) =>
        new(id, plan, [provider], price, currency, BillingPeriod.Monthly, charged);

    private static UsagePage Page(double percent, TimeSpan resetsIn)
    {
        var limit = new RateLimit("five_hour", percent, Now.Add(resetsIn).ToString("O"));
        var window = new WindowLine(new PlanWindow(TimeSpan.FromHours(5), limit), default);
        var none = new WindowLine(new PlanWindow(TimeSpan.FromDays(7), null), default);
        return new UsagePage("Test", window, none, default, default, "", "", "", "", "");
    }

    /// <summary>A provider whose ledger holds the given responses.</summary>
    private sealed class Ledger(string id, params (DateTimeOffset At, long Tokens)[] responses) : IUsageProvider
    {
        public string Id => id;
        public bool IsInstalled() => true;
        public bool IsInUse() => false;
        public Task<UsagePage> ReadAsync(DateTimeOffset now, bool isShown, bool force) => throw new NotSupportedException();
        public TokenCount TokensSince(DateTimeOffset start) =>
            TokenCount.Since(responses.Select(response => new LedgerEntry(response.At.ToUnixTimeSeconds(), response.Tokens, 0, 0, 0)), start);
        public void Flush() { }
    }
}
