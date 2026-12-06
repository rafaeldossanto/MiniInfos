using System.Globalization;
using MiniInfos.Subscriptions;

namespace MiniInfos.Tests.Subscriptions;

public sealed class SubscriptionDraftTests
{
    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    [Theory]
    [InlineData("99,90", 99.90)]
    [InlineData("R$ 1.234,50", 1234.50)]
    [InlineData("99.90", 99.90)]
    [InlineData("1.000", 1000)]
    [InlineData(" 20 ", 20)]
    public void PortuguesePricesAcceptTheCommaAndADecimalDot(string text, double expected)
    {
        Assert.True(SubscriptionDraft.TryParsePrice(text, Portuguese, out var price));
        Assert.Equal((decimal)expected, price);
    }

    [Theory]
    [InlineData("US$ 19.99", 19.99)]
    [InlineData("1,234.50", 1234.50)]
    public void EnglishPricesUseTheDot(string text, double expected)
    {
        Assert.True(SubscriptionDraft.TryParsePrice(text, English, out var price));
        Assert.Equal((decimal)expected, price);
    }

    [Fact]
    public void ACompleteDraftBecomesASubscription()
    {
        var draft = new SubscriptionDraft(" Kimi ", ["kimi", "kimi"], "49,90", "brl", BillingPeriod.Monthly, new DateOnly(2026, 11, 5));

        var subscription = draft.Build(Portuguese, out var error);

        Assert.Null(error);
        Assert.Equal(("Kimi", 49.90m, "BRL"), (subscription!.Plan, subscription.Price, subscription.Currency));
        Assert.Equal(["kimi"], subscription.ProviderIds);
        Assert.True(SubscriptionStore.IsUsable(subscription));
    }

    [Fact]
    public void ACatalogDraftStartsAtItsReferencePrice()
    {
        var draft = SubscriptionDraft.From(PlanCatalog.Find("claude-max-5x")!, new DateOnly(2026, 11, 1), Portuguese);

        Assert.Equal(("100,00", "USD", "claude-max-5x"), (draft.Price, draft.Currency, draft.CatalogId));
        Assert.Equal("claude-max-5x", draft.Build(Portuguese, out _)!.CatalogId);
    }

    [Theory]
    [InlineData("", "claude", "20", "USD", true, "Dê um nome ao plano.")]
    [InlineData("Pro", "", "20", "USD", true, "Escolha a IA que o plano paga.")]
    [InlineData("Pro", "claude", "vinte", "USD", true, "Digite o preço, como 99,90.")]
    [InlineData("Pro", "claude", "-5", "USD", true, "Digite o preço, como 99,90.")]
    [InlineData("Pro", "claude", "20", "", true, "Escolha a moeda.")]
    [InlineData("Pro", "claude", "20", "USD", false, "Escolha o dia de uma cobrança.")]
    public void AnIncompleteDraftSaysWhatIsMissing(string plan, string provider, string price, string currency, bool hasDay, string expected)
    {
        var draft = new SubscriptionDraft(plan, provider == "" ? [] : [provider], price, currency, BillingPeriod.Monthly, hasDay ? new DateOnly(2026, 11, 1) : null);

        Assert.Null(draft.Build(Portuguese, out var error));
        Assert.Equal(expected, error);
    }
}
