using MiniInfos.Subscriptions;

namespace MiniInfos.Tests.Subscriptions;

public sealed class BillingCycleTests
{
    private static readonly TimeSpan Brasilia = TimeSpan.FromHours(-3);

    [Theory]
    [InlineData("2026-01-10", "2026-11-30", "2026-11-10", "2026-12-10")]
    [InlineData("2026-01-10", "2026-11-10", "2026-11-10", "2026-12-10")]
    [InlineData("2026-01-10", "2026-11-09", "2026-10-10", "2026-11-10")]
    [InlineData("2025-12-20", "2026-01-05", "2025-12-20", "2026-01-20")]
    public void AMonthlyCycleRunsFromTheChargeDayToTheSameDayNextMonth(string charged, string today, string start, string end)
    {
        var cycle = BillingCycle.Of(DateOnly.Parse(charged), BillingPeriod.Monthly, DateOnly.Parse(today));

        Assert.Equal((DateOnly.Parse(start), DateOnly.Parse(end)), (cycle.StartsOn, cycle.EndsOn));
    }

    [Theory]
    [InlineData("2026-02-27", "2026-01-31", "2026-02-28")]
    [InlineData("2026-02-28", "2026-02-28", "2026-03-31")]
    [InlineData("2026-03-31", "2026-03-31", "2026-04-30")]
    [InlineData("2026-04-30", "2026-04-30", "2026-05-31")]
    public void AChargeOnThe31stFallsOnTheLastDayOfShorterMonthsWithoutDrifting(string today, string start, string end)
    {
        var cycle = BillingCycle.Of(new DateOnly(2026, 1, 31), BillingPeriod.Monthly, DateOnly.Parse(today));

        Assert.Equal((DateOnly.Parse(start), DateOnly.Parse(end)), (cycle.StartsOn, cycle.EndsOn));
    }

    [Fact]
    public void AYearlyCycleRunsTwelveMonthsFromItsChargeDay()
    {
        var cycle = BillingCycle.Of(new DateOnly(2024, 3, 1), BillingPeriod.Yearly, new DateOnly(2026, 2, 28));

        Assert.Equal((new DateOnly(2025, 3, 1), new DateOnly(2026, 3, 1)), (cycle.StartsOn, cycle.EndsOn));
    }

    [Fact]
    public void ACycleThatHasNotStartedHasGoneByNone()
    {
        var cycle = BillingCycle.Of(new DateOnly(2026, 12, 5), BillingPeriod.Monthly, new DateOnly(2026, 11, 30));
        var now = new DateTimeOffset(2026, 11, 30, 12, 0, 0, Brasilia);

        Assert.Equal((new DateOnly(2026, 12, 5), new DateOnly(2027, 1, 5)), (cycle.StartsOn, cycle.EndsOn));
        Assert.Equal(0, cycle.Elapsed(now));
    }

    [Fact]
    public void ElapsedAndDaysLeftFollowTheLocalClock()
    {
        var cycle = new BillingCycle(new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 1));
        var now = new DateTimeOffset(2026, 11, 16, 0, 0, 0, Brasilia);

        Assert.Equal(30, cycle.Days);
        Assert.Equal(0.5, cycle.Elapsed(now), 6);
        Assert.Equal(15, cycle.DaysLeft(now));
        Assert.Equal(16, cycle.DaysLeft(now.AddHours(-1)));
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 0, 0, 0, Brasilia), cycle.Start(now));
    }
}
