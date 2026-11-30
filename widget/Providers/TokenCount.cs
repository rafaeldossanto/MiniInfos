namespace MiniInfos.Providers;

public readonly record struct TokenCount(long Input, long Output, long CacheRead, long CacheWrite)
{
    public long Total => Input + Output + CacheRead + CacheWrite;

    public static TokenCount operator +(TokenCount left, TokenCount right) => new(
        left.Input + right.Input,
        left.Output + right.Output,
        left.CacheRead + right.CacheRead,
        left.CacheWrite + right.CacheWrite);

    /// <summary>The tokens counted from <paramref name="start"/> on: a billing cycle's, for the subscriptions dashboard.</summary>
    public static TokenCount Since(IEnumerable<LedgerEntry> entries, DateTimeOffset start)
    {
        var from = start.ToUnixTimeSeconds();
        TokenCount sum = default;
        foreach (var entry in entries)
        {
            if (entry.At >= from) sum += entry.Count;
        }

        return sum;
    }
}

/// <summary>One counted use of a model: when, in unix seconds, and its tokens.</summary>
/// <param name="Session">The chat or session it belongs to, for the conversations card; null in ledgers saved before 1.16.</param>
public sealed record LedgerEntry(long At, long Input, long Output, long CacheRead, long CacheWrite, string? Session = null)
{
    public TokenCount Count => new(Input, Output, CacheRead, CacheWrite);
}

/// <summary>A ledger's tokens: today, inside each of the plan's two windows, and in all.</summary>
public sealed record TokenSummary(TokenCount Today, TokenCount ShortWindow, TokenCount LongWindow, TokenCount Total)
{
    public TokenHistory? History { get; init; }

    /// <param name="now">Local now: today counts from its midnight.</param>
    public static TokenSummary Of(
        IEnumerable<LedgerEntry> entries,
        DateTimeOffset now,
        DateTimeOffset shortWindowStart,
        DateTimeOffset longWindowStart)
    {
        var today = new DateTimeOffset(now.Date, now.Offset).ToUnixTimeSeconds();
        var shortStart = shortWindowStart.ToUnixTimeSeconds();
        var longStart = longWindowStart.ToUnixTimeSeconds();
        TokenCount todayCount = default, shortCount = default, longCount = default, total = default;
        var recent = new long[TokenHistory.BucketCount];
        var end = now.ToUnixTimeSeconds();
        var start = end - (long)TokenHistory.Length.TotalSeconds;

        foreach (var entry in entries)
        {
            var count = entry.Count;
            total += count;
            if (entry.At >= today) todayCount += count;
            if (entry.At >= shortStart) shortCount += count;
            if (entry.At >= longStart) longCount += count;
            if (entry.At >= start && entry.At <= end)
            {
                var bucket = Math.Min((entry.At - start) / (long)TokenHistory.BucketLength.TotalSeconds, recent.Length - 1);
                recent[bucket] += count.Total;
            }
        }

        return new TokenSummary(todayCount, shortCount, longCount, total) { History = new(now, recent) };
    }
}
