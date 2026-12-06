using MiniInfos.Subscriptions;
using MiniInfos.Tests.Support;

namespace MiniInfos.Tests.Subscriptions;

public sealed class SubscriptionStoreTests
{
    private static Subscription Max(string id = "max") =>
        new(id, "Claude Max 5x", ["claude"], 100m, "USD", BillingPeriod.Monthly, new DateOnly(2026, 11, 10), "claude-max-5x");

    [Fact]
    public void SavedSubscriptionsComeBackInTheOrderTheyWereAdded()
    {
        using var folder = new TempFolder();
        var path = folder.File("subscriptions.json");
        var store = new SubscriptionStore(path);
        store.Save(Max());
        store.Save(new Subscription("google", "Google AI Pro", ["gemini", "antigravity"], 96.99m, "BRL", BillingPeriod.Yearly, new DateOnly(2026, 3, 2)));

        var reopened = new SubscriptionStore(path).All;

        Assert.Equal(["max", "google"], reopened.Select(subscription => subscription.Id));
        Assert.Equal(["gemini", "antigravity"], reopened[1].ProviderIds);
        Assert.Equal((96.99m, "BRL", BillingPeriod.Yearly, new DateOnly(2026, 3, 2)), (reopened[1].Price, reopened[1].Currency, reopened[1].Period, reopened[1].StartedOn));
        Assert.Contains("\"Yearly\"", File.ReadAllText(path));
    }

    [Fact]
    public void SavingTheSameIdReplacesItAndRemovingDropsIt()
    {
        using var folder = new TempFolder();
        var store = new SubscriptionStore(folder.File("subscriptions.json"));
        var changes = 0;
        store.Changed += () => changes++;

        store.Save(Max());
        store.Save(Max() with { Price = 90m });
        Assert.Equal(90m, Assert.Single(store.All).Price);

        store.Remove("max");
        store.Remove("missing");
        Assert.Empty(store.All);
        Assert.Equal(3, changes);
    }

    [Fact]
    public void UnusableEntriesAreLeftOutOnLoadAndRefusedOnSave()
    {
        using var folder = new TempFolder();
        var path = folder.File("subscriptions.json");
        File.WriteAllText(path, """
            {"Subscriptions":[
              {"Id":"ok","Plan":"Claude Pro","ProviderIds":["claude"],"Price":20,"Currency":"USD","Period":"Monthly","StartedOn":"2026-11-01"},
              {"Id":"no-provider","Plan":"X","ProviderIds":[],"Price":20,"Currency":"USD","Period":"Monthly","StartedOn":"2026-11-01"},
              {"Id":"negative","Plan":"X","ProviderIds":["codex"],"Price":-1,"Currency":"USD","Period":"Monthly","StartedOn":"2026-11-01"},
              null
            ]}
            """);
        var store = new SubscriptionStore(path);

        Assert.Equal("ok", Assert.Single(store.All).Id);
        Assert.Throws<ArgumentException>(() => store.Save(Max() with { Currency = "" }));
    }

    [Fact]
    public void AMissingOrBrokenFileReadsAsNoSubscriptions()
    {
        using var folder = new TempFolder();
        var path = folder.File("subscriptions.json");
        Assert.Empty(new SubscriptionStore(path).All);

        File.WriteAllText(path, "{ not json");
        Assert.Empty(new SubscriptionStore(path).All);
    }
}
