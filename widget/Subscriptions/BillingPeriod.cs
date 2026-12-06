using System.Text.Json.Serialization;

namespace MiniInfos.Subscriptions;

/// <summary>How often a subscription is charged; saved by name, so the file reads plainly.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BillingPeriod>))]
public enum BillingPeriod
{
    Monthly,
    Yearly,
}

public static class BillingPeriods
{
    /// <summary>How many months one charge covers.</summary>
    public static int Months(this BillingPeriod period) => period == BillingPeriod.Yearly ? 12 : 1;
}
