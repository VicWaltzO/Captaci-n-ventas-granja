using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using VentasGranja.Core;
using VentasGranja.Desktop.Persistence;

namespace VentasGranja.Desktop.ViewModels;

public sealed class SalesAnalysisViewModel : INotifyPropertyChanged
{
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-PE");
    private readonly LocalDatabase _database;
    private string _selectedPeriodKey = "12m";
    private IReadOnlyList<GuideDraft> _allGuides = [];
    private IReadOnlyList<GuideDraft> _periodGuides = [];
    private IReadOnlyList<SalesAnalysisPoint> _timelinePoints = [];
    private IReadOnlyList<SalesAnalysisPoint> _categoryPoints = [];
    private IReadOnlyList<SalesAnalysisPoint> _customerPoints = [];

    public SalesAnalysisViewModel(LocalDatabase database)
    {
        _database = database;
        PeriodOptions =
        [
            new("30d", "Últimos 30 días"),
            new("12m", "Últimos 12 meses"),
            new("all", "Todo el historial")
        ];
        Refresh();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<AnalysisPeriodOption> PeriodOptions { get; }

    public string SelectedPeriodKey
    {
        get => _selectedPeriodKey;
        set
        {
            if (string.Equals(_selectedPeriodKey, value, StringComparison.Ordinal)) return;
            _selectedPeriodKey = value;
            Notify();
            Recalculate();
        }
    }

    public IReadOnlyList<SalesAnalysisPoint> TimelinePoints
    {
        get => _timelinePoints;
        private set { _timelinePoints = value; Notify(); }
    }

    public IReadOnlyList<SalesAnalysisPoint> CategoryPoints
    {
        get => _categoryPoints;
        private set { _categoryPoints = value; Notify(); }
    }

    public IReadOnlyList<SalesAnalysisPoint> CustomerPoints
    {
        get => _customerPoints;
        private set { _customerPoints = value; Notify(); }
    }

    public bool HasData => _periodGuides.Count > 0;
    public string EmptyMessage => _allGuides.Count == 0
        ? "Aún no hay guías confirmadas para analizar."
        : "No hay guías confirmadas en este periodo.";
    public string SalesTotalText => Money(_periodGuides.Sum(GuideCalculator.SaleTotal));
    public string NetWeightText => $"{GuideCalculator.TotalNet(Combine(_periodGuides)):N1} kg";
    public string BirdTotalText => $"{GuideCalculator.TotalBirds(Combine(_periodGuides)):N0}";
    public string BalanceText => Money(_periodGuides.Sum(GuideCalculator.Balance));
    public string GuideCountText => $"{_periodGuides.Count:N0} guías";
    public string TimelineCaption => _selectedPeriodKey switch
    {
        "30d" => "Venta por semana · S/",
        "all" => TimelinePoints.Count > 0 && TimelinePoints[0].Label.Length == 4 ? "Venta por año · S/" : "Venta por mes · S/",
        _ => "Venta por mes · S/"
    };
    public string TimelineAccessibility => ChartAccessibility("Venta por periodo", TimelinePoints);
    public string CategoryAccessibility => ChartAccessibility("Aves por categoría", CategoryPoints);
    public string CustomerAccessibility => ChartAccessibility("Clientes principales", CustomerPoints);

    public void Refresh()
    {
        _allGuides = _database.LoadConfirmedGuides()
            .Where(guide => guide.IsConfirmed)
            .OrderBy(guide => guide.Date)
            .ToList();
        Recalculate();
    }

    private void Recalculate()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        _periodGuides = _selectedPeriodKey switch
        {
            "30d" => _allGuides.Where(guide => guide.Date >= today.AddDays(-29) && guide.Date <= today).ToList(),
            "12m" => _allGuides.Where(guide => guide.Date >= new DateOnly(today.Year, today.Month, 1).AddMonths(-11) && guide.Date <= today).ToList(),
            _ => _allGuides
        };

        TimelinePoints = BuildTimeline(_periodGuides, today, _selectedPeriodKey);
        CategoryPoints = BuildCategories(_periodGuides);
        CustomerPoints = BuildCustomers(_periodGuides);

        Notify(nameof(HasData));
        Notify(nameof(EmptyMessage));
        Notify(nameof(SalesTotalText));
        Notify(nameof(NetWeightText));
        Notify(nameof(BirdTotalText));
        Notify(nameof(BalanceText));
        Notify(nameof(GuideCountText));
        Notify(nameof(TimelineCaption));
        Notify(nameof(TimelineAccessibility));
        Notify(nameof(CategoryAccessibility));
        Notify(nameof(CustomerAccessibility));
    }

    private static IReadOnlyList<SalesAnalysisPoint> BuildTimeline(IReadOnlyList<GuideDraft> guides, DateOnly today, string periodKey)
    {
        if (periodKey == "30d")
        {
            var firstDay = today.AddDays(-29);
            return Enumerable.Range(0, 5)
                .Select(index =>
                {
                    var start = firstDay.AddDays(index * 6);
                    var end = index == 4 ? today : start.AddDays(5);
                    var value = guides.Where(guide => guide.Date >= start && guide.Date <= end).Sum(GuideCalculator.SaleTotal);
                    return Point($"{start.Day:00}–{end.Day:00}", value, Money(value), Color.FromRgb(81, 157, 191));
                })
                .ToList();
        }

        if (periodKey == "12m")
        {
            var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-11);
            return Enumerable.Range(0, 12)
                .Select(index =>
                {
                    var start = firstMonth.AddMonths(index);
                    var end = start.AddMonths(1).AddDays(-1);
                    var value = guides.Where(guide => guide.Date >= start && guide.Date <= end).Sum(GuideCalculator.SaleTotal);
                    return Point(start.ToDateTime(TimeOnly.MinValue).ToString("MMM", Spanish).ToLowerInvariant(), value, Money(value), Color.FromRgb(81, 157, 191));
                })
                .ToList();
        }

        if (guides.Count == 0)
        {
            var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-11);
            return Enumerable.Range(0, 12)
                .Select(index => Point(firstMonth.AddMonths(index).ToDateTime(TimeOnly.MinValue).ToString("MMM", Spanish).ToLowerInvariant(), 0, Money(0), Color.FromRgb(81, 157, 191)))
                .ToList();
        }

        var firstDate = guides.Min(guide => guide.Date);
        if (today.Year - firstDate.Year < 2)
        {
            var firstMonth = new DateOnly(firstDate.Year, firstDate.Month, 1);
            var monthCount = Math.Clamp((today.Year - firstMonth.Year) * 12 + today.Month - firstMonth.Month + 1, 1, 12);
            return Enumerable.Range(0, monthCount)
                .Select(index =>
                {
                    var start = firstMonth.AddMonths(index);
                    var end = start.AddMonths(1).AddDays(-1);
                    var value = guides.Where(guide => guide.Date >= start && guide.Date <= end).Sum(GuideCalculator.SaleTotal);
                    return Point(start.ToDateTime(TimeOnly.MinValue).ToString("MMM", Spanish).ToLowerInvariant(), value, Money(value), Color.FromRgb(81, 157, 191));
                })
                .ToList();
        }

        var firstYear = Math.Max(firstDate.Year, today.Year - 11);
        return Enumerable.Range(firstYear, today.Year - firstYear + 1)
            .Select(year =>
            {
                var start = new DateOnly(year, 1, 1);
                var end = new DateOnly(year, 12, 31);
                var value = guides.Where(guide => guide.Date >= start && guide.Date <= end).Sum(GuideCalculator.SaleTotal);
                return Point(year.ToString(CultureInfo.InvariantCulture), value, Money(value), Color.FromRgb(81, 157, 191));
            })
            .ToList();
    }

    private static IReadOnlyList<SalesAnalysisPoint> BuildCategories(IReadOnlyList<GuideDraft> guides)
    {
        var birds = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["Machos"] = 0,
            ["Hembras"] = 0,
            ["Mixto"] = 0
        };

        foreach (var guide in guides)
        foreach (var galpon in guide.Galpones)
        foreach (var (category, sections) in SectionsByCategory(galpon))
        foreach (var section in sections)
            birds[category] += section.TotalBirdsOverride ?? section.TotalBaskets * section.BirdsPerBasket;

        return
        [
            Point("Machos", birds["Machos"], $"{birds["Machos"]:N0} aves", Color.FromRgb(61, 168, 211)),
            Point("Hembras", birds["Hembras"], $"{birds["Hembras"]:N0} aves", Color.FromRgb(218, 113, 101)),
            Point("Mixto", birds["Mixto"], $"{birds["Mixto"]:N0} aves", Color.FromRgb(157, 122, 204))
        ];
    }

    private static IReadOnlyList<SalesAnalysisPoint> BuildCustomers(IReadOnlyList<GuideDraft> guides) => guides
        .Where(guide => !string.IsNullOrWhiteSpace(guide.CustomerName))
        .GroupBy(guide => guide.CustomerName.Trim(), StringComparer.OrdinalIgnoreCase)
        .Select(group => new { Name = group.Key, Sales = group.Sum(GuideCalculator.SaleTotal) })
        .OrderByDescending(customer => customer.Sales)
        .ThenBy(customer => customer.Name, StringComparer.CurrentCultureIgnoreCase)
        .Take(5)
        .Select(customer => Point(customer.Name, customer.Sales, Money(customer.Sales), Color.FromRgb(96, 155, 118)))
        .ToList();

    private static IEnumerable<(string Category, IReadOnlyList<SexWeightDraft> Sections)> SectionsByCategory(GalponDraft galpon)
    {
        yield return ("Machos", GetSections(galpon, "Machos"));
        yield return ("Hembras", GetSections(galpon, "Hembras"));
        yield return ("Mixto", GetSections(galpon, "Mixto"));
    }

    private static IReadOnlyList<SexWeightDraft> GetSections(GalponDraft galpon, string category)
    {
        var sections = category switch
        {
            "Machos" => galpon.MachoSections,
            "Hembras" => galpon.HembraSections,
            _ => galpon.MixtoSections
        };
        if (galpon.HasExplicitSections) return sections;
        if (sections.Count > 0) return sections;
        return
        [
            category switch
            {
                "Machos" => galpon.Machos,
                "Hembras" => galpon.Hembras,
                _ => galpon.Mixtos
            }
        ];
    }

    private static GuideDraft Combine(IReadOnlyList<GuideDraft> guides) => new()
    {
        Galpones = guides.SelectMany(guide => guide.Galpones).ToList()
    };

    private static SalesAnalysisPoint Point(string label, decimal value, string displayValue, Color color) =>
        new(label, value, displayValue, color);

    private static string ChartAccessibility(string title, IReadOnlyList<SalesAnalysisPoint> points) =>
        points.Count == 0 ? title : $"{title}: {string.Join("; ", points.Select(point => $"{point.Label}, {point.DisplayValue}"))}";

    private static string Money(decimal value) => $"S/ {value.ToString("N2", Spanish)}";

    private void Notify([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed record AnalysisPeriodOption(string Key, string Label);

public sealed record SalesAnalysisPoint(string Label, decimal Value, string DisplayValue, Color Color);
