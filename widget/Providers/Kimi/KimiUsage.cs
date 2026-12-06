using System.IO;
using MiniInfos.Infrastructure.Storage;
using MiniInfos.Providers;
using MiniInfos.UI.Formatting;

namespace MiniInfos.Providers.Kimi;

/// <summary>
/// Kimi's page: the tokens of Kimi Code's sessions, from the CLI and from the desktop app's agent. Kimi keeps
/// no reading of the plan's limits on disk, so its windows count the last 5 hours and 7 days with no %.
/// </summary>
public sealed class KimiUsage : IUsageProvider
{
    private static readonly PlanWindow FiveHours = new(TimeSpan.FromHours(5), null);
    private static readonly PlanWindow Week = new(TimeSpan.FromDays(7), null);

    private readonly ResponseLedger _ledger;
    private readonly Func<double?> _context;
    private readonly TitleCache _titles = new();

    public KimiUsage(Func<IReadOnlyList<string>>? sessions = null, string? storePath = null, Func<double?>? context = null)
    {
        _ledger = new ResponseLedger(sessions ?? (() => KimiPaths.SessionFolders),
            storePath ?? Path.Combine(AppPaths.Data, "kimi-ledger.json"), KimiResponses.Marker, KimiResponses.Read);
        _context = context ?? (() => KimiContext.LatestPercent(KimiPaths.DesktopContext));
    }

    public string Id => "kimi";

    public bool IsInstalled() => KimiInstall.IsPresent();

    public bool IsInUse() => KimiApp.IsOpen();

    public async Task<UsagePage> ReadAsync(DateTimeOffset now, bool isShown, bool force)
    {
        var (tokens, latest, context) = await Task.Run(() =>
        {
            _ledger.Scan();
            var latest = _ledger.Latest;
            return (_ledger.Summarize(now, FiveHours.Start(now), Week.Start(now)), latest,
                latest is not null && KimiPaths.IsDesktop(latest.Path) ? _context() : null);
        });

        return new UsagePage(
            "Kimi",
            new WindowLine(FiveHours, tokens.ShortWindow),
            new WindowLine(Week, tokens.LongWindow),
            tokens.Today,
            tokens.Total,
            L.Text("Das sessões do Kimi Code e do agente do app Kimi encontradas automaticamente."),
            Activity(latest, context),
            L.Text("Sessão que respondeu por último"),
            Format.LastResponse(latest?.At, now),
            L.Text("Atualizar agora os dados locais. O Kimi não guarda os limites do plano no computador."), History: tokens.History);
    }

    /// <summary>
    /// Each conversation: its first request as its name, the app's agent or Kimi Code's folder beside it. The app
    /// keeps a context meter for its latest conversation only, so the context shows on that one.
    /// </summary>
    public IReadOnlyList<Conversation> Conversations()
    {
        var latest = _ledger.Latest;
        return _ledger.Sessions().Select(conversation =>
        {
            var desktop = KimiPaths.IsDesktop(conversation.Source.Path);
            var place = desktop ? L.Text("App Kimi") : _titles.Of("project:" + conversation.Session, () => KimiSessions.Project(conversation.Session));
            var title = _titles.Of(conversation.Session, () => KimiSessions.Title(conversation.Session)) ?? place ?? "Kimi Code";
            var context = desktop && latest is not null && KimiSessions.Key(latest.Path) == conversation.Session ? _context() : null;
            return new Conversation(Id, conversation.Session, title, title == place ? null : place, conversation.LastAt, conversation.Tokens, context);
        }).ToArray();
    }

    public TokenCount TokensSince(DateTimeOffset start) => _ledger.Since(start);

    public void Flush() => _ledger.Flush();

    private static string Activity(LatestResponse? latest, double? context)
    {
        if (latest is null) return L.Text("Nenhuma sessão do Kimi Code ainda");

        // The app's agent works in task folders named by time: "App Kimi" says more than the folder's name.
        var parts = new List<string>
        {
            KimiPaths.IsDesktop(latest.Path) ? L.Text("App Kimi") : KimiResponses.Project(latest.Path) ?? "Kimi Code",
        };
        if (context is { } fill) parts.Add(L.Format("contexto {0}", Format.Percent(fill)));

        return string.Join(" · ", parts);
    }
}
