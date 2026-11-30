using MiniInfos.Providers;

namespace MiniInfos.Subscriptions;

/// <summary>
/// The last page each provider read, kept by the card that reads them so the subscriptions dashboard can show the
/// plan limits without asking a provider again: some limits cost a process or a server call to read.
/// </summary>
public sealed class UsageReadings
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, UsagePage> _pages = new(StringComparer.Ordinal);

    public event Action? Changed;

    public void Remember(IReadOnlyList<IUsageProvider> providers, IReadOnlyList<UsagePage> pages)
    {
        lock (_gate)
        {
            for (var index = 0; index < Math.Min(providers.Count, pages.Count); index++) _pages[providers[index].Id] = pages[index];
        }

        Changed?.Invoke();
    }

    public UsagePage? Of(string providerId)
    {
        lock (_gate) return _pages.GetValueOrDefault(providerId);
    }
}
