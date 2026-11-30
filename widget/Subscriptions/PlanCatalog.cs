namespace MiniInfos.Subscriptions;

/// <summary>A known plan, offered when adding a subscription so the person only has to check its price.</summary>
public sealed record PlanOption(string Id, string Name, IReadOnlyList<string> ProviderIds, decimal Price, string Currency, BillingPeriod Period);

/// <summary>
/// The plans of the providers the app reads, at their public monthly US prices. They are a starting point only:
/// prices change and differ by country and taxes, so the dashboard always uses the price the person saved.
/// </summary>
public static class PlanCatalog
{
    private const string Usd = "USD";

    public static IReadOnlyList<PlanOption> All { get; } =
    [
        new("claude-pro", "Claude Pro", ["claude"], 20m, Usd, BillingPeriod.Monthly),
        new("claude-max-5x", "Claude Max 5x", ["claude"], 100m, Usd, BillingPeriod.Monthly),
        new("claude-max-20x", "Claude Max 20x", ["claude"], 200m, Usd, BillingPeriod.Monthly),
        new("chatgpt-plus", "ChatGPT Plus", ["codex"], 20m, Usd, BillingPeriod.Monthly),
        new("chatgpt-pro", "ChatGPT Pro", ["codex"], 200m, Usd, BillingPeriod.Monthly),
        new("google-ai-pro", "Google AI Pro", ["gemini", "antigravity"], 19.99m, Usd, BillingPeriod.Monthly),
        new("google-ai-ultra", "Google AI Ultra", ["gemini", "antigravity"], 249.99m, Usd, BillingPeriod.Monthly),
    ];

    public static PlanOption? Find(string? id) => id is null ? null : All.FirstOrDefault(option => option.Id == id);

    /// <summary>The plans that pay for a provider's usage.</summary>
    public static IReadOnlyList<PlanOption> For(string providerId) =>
        All.Where(option => option.ProviderIds.Contains(providerId)).ToArray();
}
