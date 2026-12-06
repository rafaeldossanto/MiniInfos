using System.Text.Json;
using MiniInfos.Providers.Claude;
using MiniInfos.Tests.Support;

namespace MiniInfos.Tests.Providers.Claude;

public sealed class FeedReaderTests : IDisposable
{
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    [Fact]
    public void FeedsFromBothHomesSupplyTheLatestChatAndAccountLimits()
    {
        var now = DateTimeOffset.UtcNow;
        Write("old", now.AddMinutes(-1), 20);
        Write("moved", now, 40);

        var state = FeedReader.Read(now, [Path.Combine(_folder.Path, "old"), Path.Combine(_folder.Path, "moved")]);

        Assert.Equal("moved", state.Latest?.SessionId);
        Assert.Equal(40, state.Limits["five_hour"].PercentUsed);
        Assert.True(state.HasOpenChat);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-24)]
    public void UsesTheWeeklyReadingPublishedAfterAResetEvenWhenAnOldChatIsStillAlive(int resetChangeHours)
    {
        var now = DateTimeOffset.UtcNow;
        var reset = now.AddDays(2);
        var updatedReset = reset.AddHours(resetChangeHours);
        var published = now.AddMinutes(-1);
        Write("old", published.AddDays(-3), 99, "seven_day", reset, aliveAt: now);
        Write("reset", published, 85, "seven_day", updatedReset);

        var state = FeedReader.Read(now, [Path.Combine(_folder.Path, "reset"), Path.Combine(_folder.Path, "old")]);

        Assert.Equal(85, state.Limits["seven_day"].PercentUsed);
        Assert.Equal(updatedReset, state.Limits["seven_day"].ResetsAtTime);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(published.ToUnixTimeMilliseconds()), state.LimitsUpdated);
        Assert.True(state.HasOpenChat);
    }

    private void Write(string folder, DateTimeOffset at, double used, string kind = "five_hour", DateTimeOffset? resetsAt = null, DateTimeOffset? aliveAt = null) =>
        File.WriteAllText(_folder.File(folder, "chat.json"), JsonSerializer.Serialize(new
        {
            sessionId = folder,
            updatedAt = at.ToUnixTimeMilliseconds(), answeredAt = at.ToUnixTimeMilliseconds(), aliveAt = (aliveAt ?? at).ToUnixTimeMilliseconds(),
            rateLimits = new[] { new { kind, percentUsed = used, resetsAt = (resetsAt ?? at.AddHours(5)).ToString("O") } },
        }));
}
