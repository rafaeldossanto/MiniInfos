using System.Windows;
using System.Windows.Controls;
using MiniInfos.Providers;
using MiniInfos.Subscriptions;

namespace MiniInfos.UI.Windows;

/// <summary>
/// The subscriptions dashboard: each declared plan with its price, its cycle, the tokens counted in it and its
/// providers' limits, and a form to add one. It draws <see cref="DashboardView"/> and holds no counting of its own,
/// so a new look replaces only its XAML. It redraws when the cards read their pages and when the list changes.
/// </summary>
public partial class SubscriptionsWindow : DialogWindow
{
    private static readonly string[] Currencies = ["BRL", "USD", "EUR"];

    private readonly SubscriptionStore _store;
    private readonly UsageReadings _readings;
    private readonly Func<IReadOnlyList<IUsageProvider>> _providers;

    /// <param name="providers">Every provider the app knows, asked on each redraw: tokens and the form's choices.</param>
    public SubscriptionsWindow(SubscriptionStore store, UsageReadings readings, Func<IReadOnlyList<IUsageProvider>> providers)
    {
        _store = store;
        _readings = readings;
        _providers = providers;
        // The card's captions and buttons, beside the settings styles the dialog frame brings.
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/MiniInfos;component/UI/Styles/CardStyles.xaml", UriKind.Absolute),
        });
        InitializeComponent();
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;

        FillForm();
        Redraw();
        _store.Changed += Redraw;
        _readings.Changed += OnReadingsChanged;
        L.Current.Changed += OnLanguageChanged;
        Closed += (_, _) =>
        {
            _store.Changed -= Redraw;
            _readings.Changed -= OnReadingsChanged;
            L.Current.Changed -= OnLanguageChanged;
        };
    }

    private sealed record Choice<T>(string Name, T Value);

    private void OnReadingsChanged() => Dispatcher.InvokeAsync(Redraw);

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        FillForm();
        Redraw();
    }

    private void Redraw()
    {
        var now = DateTimeOffset.Now;
        var view = DashboardView.Of(SubscriptionDashboard.Build(_store.All, _providers(), _readings.Of, now), now);
        Summary.Text = view.Summary;
        Totals.ItemsSource = view.Totals;
        CycleTokens.Text = view.IsEmpty ? "" : view.Tokens;
        Rows.ItemsSource = view.Subscriptions;
        EmptyHint.Visibility = view.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
    }

    private void FillForm()
    {
        PlanChoice.ItemsSource = PlanCatalog.All.Select(option => new Choice<PlanOption?>(option.Name, option))
            .Prepend(new Choice<PlanOption?>(L.Text("Personalizado"), null)).ToArray();
        ProviderChoice.ItemsSource = _providers().Select(provider => new Choice<string>(_readings.Of(provider.Id)?.Title ?? provider.Id, provider.Id)).ToArray();
        CurrencyChoice.ItemsSource = Currencies;
        PeriodChoice.ItemsSource = new[]
        {
            new Choice<BillingPeriod>(L.Text("Mensal"), BillingPeriod.Monthly),
            new Choice<BillingPeriod>(L.Text("Anual"), BillingPeriod.Yearly),
        };
        PlanChoice.SelectedIndex = 0;
        ProviderChoice.SelectedIndex = 0;
        CurrencyChoice.SelectedIndex = 0;
        PeriodChoice.SelectedIndex = 0;
        ChargedOn.SelectedDate ??= DateTime.Today;
    }

    /// <summary>A catalog plan fills the form at its reference price; Personalizado leaves it for the person.</summary>
    private void OnPlanChosen(object sender, SelectionChangedEventArgs e)
    {
        if (PlanChoice.SelectedItem is not Choice<PlanOption?> { Value: { } option }) return;

        var draft = SubscriptionDraft.From(option, ChargeDay(), L.Culture);
        PlanName.Text = draft.Plan;
        PriceText.Text = draft.Price;
        CurrencyChoice.SelectedItem = draft.Currency;
        PeriodChoice.SelectedIndex = draft.Period == BillingPeriod.Yearly ? 1 : 0;
        ProviderChoice.SelectedItem = ((IEnumerable<Choice<string>>)ProviderChoice.ItemsSource).FirstOrDefault(choice => option.ProviderIds.Contains(choice.Value));
    }

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        var catalog = (PlanChoice.SelectedItem as Choice<PlanOption?>)?.Value;
        // A catalog plan pays for all its providers (Google's covers Gemini and Antigravity); a custom one for the chosen one.
        IReadOnlyList<string> providers = catalog?.ProviderIds
            ?? (ProviderChoice.SelectedItem is Choice<string> provider ? [provider.Value] : []);
        var draft = new SubscriptionDraft(
            PlanName.Text,
            providers,
            PriceText.Text,
            CurrencyChoice.SelectedItem as string ?? "",
            (PeriodChoice.SelectedItem as Choice<BillingPeriod>)?.Value ?? BillingPeriod.Monthly,
            ChargedOn.SelectedDate is { } day ? DateOnly.FromDateTime(day) : null,
            catalog?.Id);

        if (draft.Build(L.Culture, out var error) is not { } subscription)
        {
            FormStatus.Text = error;
            return;
        }

        _store.Save(subscription);
        FormStatus.Text = L.Format("{0} adicionada.", subscription.Plan);
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string id }) _store.Remove(id);
    }

    /// <summary>A limit's bar takes its theme brush by reference, so it follows a theme change like the card's bars.</summary>
    private void OnLimitBarLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is ProgressBar { Tag: string brush } bar) bar.SetResourceReference(ForegroundProperty, brush);
    }

    private DateOnly ChargeDay() => DateOnly.FromDateTime(ChargedOn.SelectedDate ?? DateTime.Today);
}
