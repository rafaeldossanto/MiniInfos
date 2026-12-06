using System.IO;
using MiniInfos.Infrastructure.Storage;

namespace MiniInfos.Subscriptions;

/// <summary>
/// The subscriptions the person declared, in subscriptions.json, saved the moment they change. An entry the
/// dashboard cannot use (no provider, no currency, a negative price) is left out on load instead of failing it.
/// </summary>
public sealed class SubscriptionStore
{
    private readonly JsonFile<StoredSubscriptions> _file;
    private List<Subscription> _subscriptions;

    public SubscriptionStore(string path)
    {
        _file = new JsonFile<StoredSubscriptions>(path);
        _subscriptions = (_file.Load()?.Subscriptions ?? []).Where(IsUsable).OfType<Subscription>().ToList();
    }

    /// <summary>The app's own list, in its data folder.</summary>
    public static SubscriptionStore Load() => new(Path.Combine(AppPaths.Data, "subscriptions.json"));

    public event Action? Changed;

    /// <summary>In the order they were added.</summary>
    public IReadOnlyList<Subscription> All => _subscriptions;

    /// <summary>Adds it, or replaces the saved one with its id.</summary>
    public void Save(Subscription subscription)
    {
        if (!IsUsable(subscription)) throw new ArgumentException("A subscription needs a plan, a provider, a currency and a price of zero or more.", nameof(subscription));

        var index = _subscriptions.FindIndex(saved => saved.Id == subscription.Id);
        if (index < 0) _subscriptions.Add(subscription);
        else _subscriptions[index] = subscription;
        Persist();
    }

    public void Remove(string id)
    {
        if (_subscriptions.RemoveAll(saved => saved.Id == id) > 0) Persist();
    }

    public static bool IsUsable(Subscription? subscription) =>
        subscription is { Price: >= 0, ProviderIds.Count: > 0 }
        && !string.IsNullOrWhiteSpace(subscription.Id)
        && !string.IsNullOrWhiteSpace(subscription.Plan)
        && subscription.Currency is { Length: 3 }
        && Enum.IsDefined(subscription.Period);

    private void Persist()
    {
        _file.Save(new StoredSubscriptions(_subscriptions.ToArray()));
        Changed?.Invoke();
    }

    /// <summary>The file's shape: a version to grow it by, and the subscriptions.</summary>
    private sealed record StoredSubscriptions(IReadOnlyList<Subscription?>? Subscriptions, int Version = 1);
}
