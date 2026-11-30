namespace MiniInfos.Subscriptions;

/// <summary>
/// The charge period a moment falls in: from one charge to the next, local midnight to local midnight. Cycles count
/// from the declared charge day itself, so one that falls on the 31st is charged on the last day of shorter months
/// and back on the 31st after them, without drifting.
/// </summary>
public sealed record BillingCycle(DateOnly StartsOn, DateOnly EndsOn)
{
    public static BillingCycle Of(DateOnly chargedOn, BillingPeriod period, DateOnly today)
    {
        var months = period.Months();
        if (today < chargedOn) return new(chargedOn, chargedOn.AddMonths(months));

        // A first guess from the month count, moved back when the clamped day lands after today.
        var elapsed = (today.Year - chargedOn.Year) * 12 + today.Month - chargedOn.Month;
        var index = elapsed / months;
        while (index > 0 && chargedOn.AddMonths(index * months) > today) index--;

        return new(chargedOn.AddMonths(index * months), chargedOn.AddMonths((index + 1) * months));
    }

    /// <summary>The cycle <paramref name="now"/> falls in, read on its local calendar.</summary>
    public static BillingCycle Of(Subscription subscription, DateTimeOffset now) =>
        Of(subscription.StartedOn, subscription.Period, DateOnly.FromDateTime(now.DateTime));

    public int Days => EndsOn.DayNumber - StartsOn.DayNumber;

    /// <summary>Where its tokens start counting: its first day's midnight, in <paramref name="now"/>'s offset.</summary>
    public DateTimeOffset Start(DateTimeOffset now) => new(StartsOn.ToDateTime(TimeOnly.MinValue), now.Offset);

    public DateTimeOffset End(DateTimeOffset now) => new(EndsOn.ToDateTime(TimeOnly.MinValue), now.Offset);

    /// <summary>Whole or partial days until the next charge.</summary>
    public int DaysLeft(DateTimeOffset now) => Math.Max(0, (int)Math.Ceiling((End(now) - now).TotalDays));

    /// <summary>How much of it has gone by, from 0 to 1: a cycle that has not started yet has gone by none.</summary>
    public double Elapsed(DateTimeOffset now)
    {
        var start = Start(now);
        var length = End(now) - start;
        return Math.Clamp((now - start) / length, 0, 1);
    }
}
