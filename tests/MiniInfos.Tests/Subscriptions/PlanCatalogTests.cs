using MiniInfos.Subscriptions;

namespace MiniInfos.Tests.Subscriptions;

public sealed class PlanCatalogTests
{
    [Fact]
    public void EveryPlanHasAUniqueIdAndPaysForKnownProviders()
    {
        var known = new[] { "claude", "codex", "gemini", "kimi", "antigravity" };

        Assert.Equal(PlanCatalog.All.Count, PlanCatalog.All.Select(option => option.Id).Distinct().Count());
        Assert.All(PlanCatalog.All, option =>
        {
            Assert.NotEmpty(option.ProviderIds);
            Assert.All(option.ProviderIds, id => Assert.Contains(id, known));
            Assert.True(SubscriptionStore.IsUsable(Subscription.From(option, new DateOnly(2026, 11, 1))));
        });
    }

    [Fact]
    public void ASubscriptionFromTheCatalogKeepsItsPlanAndCanChangeItsPrice()
    {
        var option = PlanCatalog.Find("google-ai-pro")!;
        var subscription = Subscription.From(option, new DateOnly(2026, 11, 1)) with { Price = 96.99m, Currency = "BRL" };

        Assert.Equal(("Google AI Pro", "google-ai-pro"), (subscription.Plan, subscription.CatalogId));
        Assert.Equal(["gemini", "antigravity"], subscription.ProviderIds);
        Assert.Contains(option, PlanCatalog.For("antigravity"));
        Assert.Null(PlanCatalog.Find("missing"));
    }

    [Fact]
    public void YearlyPlansCostATwelfthAMonth()
    {
        var yearly = new Subscription("y", "Anual", ["claude"], 200m, "USD", BillingPeriod.Yearly, new DateOnly(2026, 1, 1));

        Assert.Equal((16.67m, 200m), (yearly.MonthlyPrice, yearly.YearlyPrice));
        var monthly = yearly with { Period = BillingPeriod.Monthly, Price = 20m };
        Assert.Equal((20m, 240m), (monthly.MonthlyPrice, monthly.YearlyPrice));
    }
}
