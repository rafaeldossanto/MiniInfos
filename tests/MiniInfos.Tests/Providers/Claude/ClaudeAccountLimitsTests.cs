using System.Net.Http;
using System.Text.Json;
using MiniInfos.Providers;
using MiniInfos.Providers.Claude;
using MiniInfos.Tests.Support;

namespace MiniInfos.Tests.Providers.Claude;

public sealed class ClaudeAccountLimitsTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    [Fact]
    public void ParsesBothWindowsAndSkipsTheRest()
    {
        var limits = ClaudeAccountLimits.Parse("""
            {"five_hour":{"utilization":42.5,"resets_at":"2026-11-30T15:00:00+00:00"},
             "seven_day":{"utilization":130,"resets_at":null},
             "seven_day_opus":{"utilization":3,"resets_at":"2026-12-01T00:00:00+00:00"}}
            """);

        Assert.Equal(42.5, limits["five_hour"].PercentUsed);
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 15, 0, 0, TimeSpan.Zero), limits["five_hour"].ResetsAtTime);
        Assert.Equal(100, limits["seven_day"].PercentUsed);
        Assert.Null(limits["seven_day"].ResetsAt);
        Assert.Equal(2, limits.Count);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""{"five_hour":{"utilization":"x"}}""")]
    [InlineData("""{"five_hour":{"utilization":-1}}""")]
    [InlineData("""{"five_hour":{"utilization":5,"resets_at":"soon"}}""")]
    public void IgnoresAnswersItDoesNotKnow(string json) => Assert.Empty(ClaudeAccountLimits.Parse(json));

    [Fact]
    public void ReadsOnlyALiveLogin()
    {
        var expired = Login("expired", "old-token", Now.AddMinutes(-1));
        var live = Login("live", "new-token", Now.AddHours(1));

        Assert.Equal("new-token", ClaudeAccountLimits.AccessToken([Path.Combine(_folder.Path, "missing"), expired, live], Now));
        Assert.Null(ClaudeAccountLimits.AccessToken([expired], Now));
    }

    [Fact]
    public async Task AsksAgainOnlyAfterTwoMinutesAndKeepsAReadingThroughFailures()
    {
        var calls = 0;
        var answers = new Queue<Func<string?>>([() => Answer(10), () => throw new HttpRequestException(), () => Answer(30)]);
        var account = new ClaudeAccountLimits(_ => { calls++; return Task.FromResult(answers.Dequeue()()); });

        Assert.Equal(10, (await account.ReadAsync(Now, isShown: true, force: false))!.Limits["five_hour"].PercentUsed);
        Assert.Equal(10, (await account.ReadAsync(Now.AddMinutes(1), isShown: true, force: false))!.Limits["five_hour"].PercentUsed);
        Assert.Equal(1, calls);
        Assert.Equal(10, (await account.ReadAsync(Now.AddMinutes(3), isShown: true, force: false))!.Limits["five_hour"].PercentUsed);
        Assert.Equal(10, (await account.ReadAsync(Now.AddMinutes(6), isShown: false, force: false))!.Limits["five_hour"].PercentUsed);
        Assert.Equal(2, calls);
        Assert.Equal(30, (await account.ReadAsync(Now.AddMinutes(4), isShown: false, force: true))!.Limits["five_hour"].PercentUsed);
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task ForgetsAReadingAfterFifteenMinutes()
    {
        var account = new ClaudeAccountLimits(_ => Task.FromResult<string?>(Answer(10)));
        await account.ReadAsync(Now, isShown: true, force: false);

        Assert.Null(await account.ReadAsync(Now.AddMinutes(16), isShown: false, force: false));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-24)]
    public async Task RefreshUsesTheAccountAfterAResetAndFallsBackForMissingWindows(int resetChangeHours)
    {
        var reset = Now.AddDays(2);
        var updatedReset = reset.AddHours(resetChangeHours);
        var feed = new Dictionary<string, RateLimit>
        {
            ["five_hour"] = new("five_hour", 2, Now.AddHours(2).ToString("O")),
            ["seven_day"] = new("seven_day", 99, reset.ToString("O")),
        };
        var answers = new Queue<string>([WeeklyAnswer(99, reset), WeeklyAnswer(85, updatedReset)]);
        var reader = new ClaudeAccountLimits(_ => Task.FromResult<string?>(answers.Dequeue()));

        var before = await reader.ReadAsync(Now, isShown: true, force: false);
        Assert.Equal(99, ClaudeAccountLimits.Merge(feed, before)["seven_day"].PercentUsed);

        var after = await reader.ReadAsync(Now.AddSeconds(10), isShown: true, force: true);
        var merged = ClaudeAccountLimits.Merge(feed, after);

        Assert.Equal(85, merged["seven_day"].PercentUsed);
        Assert.Equal(updatedReset, merged["seven_day"].ResetsAtTime);
        Assert.Same(feed["five_hour"], merged["five_hour"]);
        Assert.Same(feed, ClaudeAccountLimits.Merge(feed, null));
        Assert.Equal(85, ClaudeAccountLimits.Merge(new Dictionary<string, RateLimit>(), after)["seven_day"].PercentUsed);
    }

    private static string Answer(double used) =>
        JsonSerializer.Serialize(new { five_hour = new { utilization = used, resets_at = Now.AddHours(3).ToString("O") } });

    private static string WeeklyAnswer(double used, DateTimeOffset reset) =>
        JsonSerializer.Serialize(new { seven_day = new { utilization = used, resets_at = reset.ToString("O") } });

    private string Login(string folder, string token, DateTimeOffset expiresAt)
    {
        File.WriteAllText(_folder.File(folder, ".credentials.json"), JsonSerializer.Serialize(new
        {
            claudeAiOauth = new { accessToken = token, refreshToken = "never-used", expiresAt = expiresAt.ToUnixTimeMilliseconds() },
        }));
        return Path.Combine(_folder.Path, folder);
    }
}
