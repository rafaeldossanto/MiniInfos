using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace MiniInfos.Providers.Claude;

/// <param name="At">When Anthropic answered.</param>
/// <param name="Limits">The plan's limits by kind, as the mod names them: five_hour and seven_day.</param>
public sealed record AccountLimits(DateTimeOffset At, IReadOnlyDictionary<string, RateLimit> Limits);

/// <summary>
/// The plan's limits asked of Anthropic with the login Claude Code keeps on this computer. They are the account's,
/// so they count chats the mod never sees: a project thread or a cloud session runs Claude Code on another machine.
/// The login is only read: an expired token waits for Claude Code to renew it, since renewing here would sign it out.
/// The endpoint is not documented, so the mod's readings stay first and this only fills in or moves them forward.
/// </summary>
public sealed class ClaudeAccountLimits
{
    private const string Endpoint = "https://api.anthropic.com/api/oauth/usage";
    private const string Beta = "oauth-2025-04-20";
    private static readonly string[] Kinds = ["five_hour", "seven_day"];
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan KeptFor = TimeSpan.FromMinutes(15);

    private readonly Func<CancellationToken, Task<string?>> _read;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private AccountLimits? _last;
    private DateTimeOffset _nextRead;

    public ClaudeAccountLimits(Func<CancellationToken, Task<string?>>? read = null) => _read = read ?? ReadOnline;

    /// <summary>The newest answer, asked again at most every two minutes while the page shows; none once it is old.</summary>
    public async Task<AccountLimits?> ReadAsync(DateTimeOffset now, bool isShown, bool force)
    {
        await _gate.WaitAsync();
        try
        {
            if ((isShown || force) && (force || now >= _nextRead))
            {
                _nextRead = now + Every;
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                try
                {
                    if (await _read(timeout.Token) is { } json && Parse(json) is { Count: > 0 } limits) _last = new AccountLimits(now, limits);
                }
                catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or IOException or UnauthorizedAccessException)
                {
                    // Offline, signed out or a changed answer: keep the recent reading, never invent one.
                }
            }

            return _last is not null && now - _last.At < KeptFor ? _last : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>The mod's reading of each kind, or the account's where it is newer: the later window, else the higher use in it.</summary>
    public static IReadOnlyDictionary<string, RateLimit> Merge(IReadOnlyDictionary<string, RateLimit> feed, AccountLimits? account)
    {
        if (account is null) return feed;
        var merged = new Dictionary<string, RateLimit>(feed);
        foreach (var (kind, limit) in account.Limits)
        {
            merged[kind] = merged.TryGetValue(kind, out var mod) ? RateLimit.Newest([mod, limit]) : limit;
        }

        return merged;
    }

    /// <summary>{"five_hour": {"utilization": 12.0, "resets_at": "…"}, "seven_day": {…}}; anything else is left out.</summary>
    internal static IReadOnlyDictionary<string, RateLimit> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var limits = new Dictionary<string, RateLimit>();
        if (document.RootElement.ValueKind != JsonValueKind.Object) return limits;
        foreach (var kind in Kinds)
        {
            if (!document.RootElement.TryGetProperty(kind, out var window) || window.ValueKind != JsonValueKind.Object
                || !window.TryGetProperty("utilization", out var used) || used.ValueKind != JsonValueKind.Number
                || !used.TryGetDouble(out var percent) || !double.IsFinite(percent) || percent < 0) continue;
            var resetsAt = window.TryGetProperty("resets_at", out var reset) && reset.ValueKind == JsonValueKind.String ? reset.GetString() : null;
            var limit = new RateLimit(kind, Math.Min(percent, 100), resetsAt);
            if (resetsAt is not null && limit.ResetsAtTime is null) continue;
            limits[kind] = limit;
        }

        return limits;
    }

    /// <summary>The access token of the first Claude home holding a live login, or none.</summary>
    internal static string? AccessToken(IEnumerable<string> roots, DateTimeOffset now)
    {
        foreach (var root in roots)
        {
            var file = Path.Combine(root, ".credentials.json");
            if (!File.Exists(file)) continue;
            try
            {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var document = JsonDocument.Parse(stream);
                if (!document.RootElement.TryGetProperty("claudeAiOauth", out var login) || login.ValueKind != JsonValueKind.Object
                    || !login.TryGetProperty("accessToken", out var token) || token.ValueKind != JsonValueKind.String
                    || token.GetString() is not { Length: > 0 } value) continue;
                if (login.TryGetProperty("expiresAt", out var expires) && expires.ValueKind == JsonValueKind.Number
                    && expires.TryGetInt64(out var at) && DateTimeOffset.FromUnixTimeMilliseconds(at) <= now) continue;
                return value;
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
            }
        }

        return null;
    }

    private static async Task<string?> ReadOnline(CancellationToken cancel)
    {
        if (AccessToken(ClaudePaths.ConfigRoots, DateTimeOffset.UtcNow) is not { } token) return null;
        using var request = new HttpRequestMessage(HttpMethod.Get, Endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("anthropic-beta", Beta);
        request.Headers.UserAgent.ParseAdd("MiniInfos");
        using var response = await Http.SendAsync(request, cancel);
        return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync(cancel) : null;
    }

    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(8) };
}
