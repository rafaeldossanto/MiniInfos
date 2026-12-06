using System.IO;
using System.Text.Json;
using MiniInfos.Infrastructure.Storage;
using MiniInfos.Sources;
using MiniInfos.Providers;

namespace MiniInfos.Providers.Claude;

/// <summary>
/// Every model response of every Claude Code chat, read from the transcripts under
/// ~/.claude/projects and kept in a ledger of its own, so the totals survive the
/// transcripts being cleaned up. Each file is read from where the last scan stopped.
/// </summary>
public sealed class ClaudeUsageLedger
{
    private readonly ResponseLedger _ledger;
    private readonly WslClaudeHistory? _wsl;

    private ClaudeUsageLedger(Func<IReadOnlyList<string>> projects, string storePath, Func<IReadOnlyList<string>>? wslProjects = null)
    {
        _ledger = new ResponseLedger(projects, storePath, "\"usage\""u8, Read);
        if (wslProjects is not null) _wsl = new(wslProjects, _ledger.Import);
    }

    public static ClaudeUsageLedger Load(string? projectsPath = null, string? storePath = null) => new(
        projectsPath is null ? () => ClaudePaths.ProjectFolders : () => [projectsPath],
        storePath ?? Path.Combine(AppPaths.Data, "ledger.json"),
        projectsPath is null && OperatingSystem.IsWindows() ? new Func<IReadOnlyList<string>>(() => WslClaudeSources.Projects()) : null);

    public static ClaudeUsageLedger LoadSources(Func<IReadOnlyList<string>> projects, string storePath) => new(projects, storePath);

    public void Scan(bool force = false)
    {
        _ledger.Scan();
        _ = _wsl?.Refresh(force);
    }

    public TokenSummary Summarize(DateTimeOffset now, DateTimeOffset shortWindowStart, DateTimeOffset longWindowStart) =>
        _ledger.Summarize(now, shortWindowStart, longWindowStart);

    public IReadOnlyList<SessionTally> Sessions() => _ledger.Sessions();

    public TokenCount Since(DateTimeOffset start) => _ledger.Since(start);

    public void Flush() => _ledger.Flush();

    /// <summary>One response is written once per content block, all under the message's id, with its chat's id and folder.</summary>
    internal static LoggedResponse? Read(string path, ReadOnlySpan<byte> line)
    {
        try
        {
            using var document = JsonDocument.Parse(line.ToArray());
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object || ReadText(root, "type") != "assistant") return null;
            if (!root.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object) return null;
            if (!message.TryGetProperty("usage", out var usage) || usage.ValueKind != JsonValueKind.Object) return null;
            if (ReadText(message, "id") is not { } key) return null;
            if (!root.TryGetProperty("timestamp", out var timestamp) || timestamp.ValueKind != JsonValueKind.String
                || !timestamp.TryGetDateTimeOffset(out var at)) return null;

            var cwd = ReadText(root, "cwd");
            return new LoggedResponse(key, new LedgerEntry(
                at.ToUnixTimeSeconds(),
                ReadCount(usage, "input_tokens"),
                ReadCount(usage, "output_tokens"),
                ReadCount(usage, "cache_read_input_tokens"),
                ReadCount(usage, "cache_creation_input_tokens")),
                Session: ReadText(root, "sessionId"),
                Project: cwd is null ? null : SourceFiles.LeafName(cwd));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static long ReadCount(JsonElement usage, string name) =>
        usage.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt64(out var count) ? Math.Max(0, count) : 0;

    private static string? ReadText(JsonElement value, string name) =>
        value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            && property.GetString() is { Length: > 0 } text ? text : null;
}
