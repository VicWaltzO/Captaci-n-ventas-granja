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
    private static readonly Color[] GalponColors =
    [
        Color.FromRgb(61, 168, 211),
        Color.FromRgb(218, 113, 101),
        Color.FromRgb(157, 122, 204),
        Color.FromRgb(96, 155, 118),
        Color.FromRgb(214, 165, 76),
        Color.FromRgb(74, 183, 168)
    ];

    private readonly LocalDatabase _database;
    private string _selectedPeriodKey = "12m";
    private string _selectedGalponName = "*";
    private bool _autoPeriodToGalpon;
    private bool _rangeInitialized;
    private DateTime? _rangeStartDate;
    private DateTime? _rangeEndDate;
    private IReadOnlyList<GuideDraft> _allGuides = [];
    private IReadOnlyList<GuideDraft> _periodGuides = [];
    private IReadOnlyList<SalesAnalysisPoint> _timelinePoints = [];
    private IReadOnlyList<SalesAnalysisPoint> _categoryPoints = [];
    private IReadOnlyList<SalesAnalysisPoint> _customerPoints = [];
    private IReadOnlyList<SalesAnalysisPoint> _galponAveragePoints = [];
    private IReadOnlyList<SalesAnalysisPoint> _discountTrendPoints = [];

    public SalesAnalysisViewModel(LocalDatabase database)
    {
        _database = database;
        PeriodOptions =
        [
            new("30d", "Últimos 30 días"),
            new("12m", "Últimos 12 meses"),
            new("all", "Todo el historial"),
            new("range", "Intervalo personalizado")
        ];
        GalponOptions = [new("*", "Todos")];
        Refresh();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<AnalysisPeriodOption> PeriodOptions { get; }
    public ObservableCollection<AnalysisGalponOption> GalponOptions { get; }

    public AnalysisGalponOption? SelectedGalponOption
    {
        get => GalponOptions.FirstOrDefault(option => string.Equals(option.Name, _selectedGalponName, StringComparison.OrdinalIgnoreCase));
        set
        {
            if (value is null || string.Equals(_selectedGalponName, value.Name, StringComparison.OrdinalIgnoreCase)) return;
            SelectedGalponName = value.Name;
        }
    }

    public string SelectedPeriodKey
    {
        get => _selectedPeriodKey;
        set
        {
            if (string.Equals(_selectedPeriodKey, value, StringComparison.Ordinal)) return;
            _selectedPeriodKey = value;
            if (_selectedPeriodKey != "range" && _autoPeriodToGalpon)
            {
                _autoPeriodToGalpon = false;
                Notify(nameof(AutoPeriodToGalpon));
                Notify(nameof(CampaignStatusText));
            }
            Notify();
            Notify(nameof(IsCustomPeriod));
            Recalculate();
        }
    }

    public string SelectedGalponName
    {
        get => _selectedGalponName;
        set
        {
            if (string.Equals(_selectedGalponName, value, StringComparison.Ordinal)) return;
            _selectedGalponName = value ?? "*";
            Notify();
            Notify(nameof(HasSpecificGalpon));
            if (!HasSpecificGalpon && _autoPeriodToGalpon)
            {
                _autoPeriodToGalpon = false;
                Notify(nameof(AutoPeriodToGalpon));
            }
            if (_autoPeriodToGalpon) UpdateRangeToGalponHistory();
            Recalculate();
        }
    }

    public bool AutoPeriodToGalpon
    {
        get => _autoPeriodToGalpon;
        set
        {
            if (_autoPeriodToGalpon == value) return;
            _autoPeriodToGalpon = value;
            Notify();
            if (value && HasSpecificGalpon) UpdateRangeToGalponHistory();
            Recalculate();
        }
    }

    public DateTime? RangeStartDate
    {
        get => _rangeStartDate;
        set
        {
            if (_rangeStartDate == value) return;
            _rangeStartDate = value;
            ClearAutomaticCampaignWhenDateChanges();
            Notify();
            Recalculate();
        }
    }

    public DateTime? RangeEndDate
    {
        get => _rangeEndDate;
        set
        {
            if (_rangeEndDate == value) return;
            _rangeEndDate = value;
            ClearAutomaticCampaignWhenDateChanges();
            Notify();
            Recalculate();
        }
    }

    public bool IsCustomPeriod => _selectedPeriodKey == "range";
    public bool HasSpecificGalpon => _selectedGalponName != "*";
    public bool HasData => _periodGuides.Any(guide => _selectedGalponName == "*" ||
        guide.Galpones.Any(galpon => string.Equals(galpon.Name, _selectedGalponName, StringComparison.OrdinalIgnoreCase)));
    public bool HasAverageData => GalponAveragePoints.Count > 0;
    public bool HasDiscountData => DiscountTrendPoints.Any(point => point.Value > 0 || point.SecondaryValue > 0);

    public string EmptyMessage => _allGuides.Count == 0
        ? "Aún no hay guías confirmadas para analizar."
        : IsCustomPeriod && !TryGetPeriodRange(out _, out _)
            ? "El intervalo debe tener una fecha inicial y otra final, en ese orden."
            : HasSpecificGalpon && !HasData
                ? $"No hay guías confirmadas para el galpón {_selectedGalponName} en este periodo."
            : "No hay guías confirmadas en este periodo.";

    public string AverageEmptyMessage => HasSpecificGalpon
        ? $"No hay pesadas válidas para el galpón {_selectedGalponName} en este intervalo."
        : "No hay pesadas válidas por galpón en este intervalo.";

    public string DiscountEmptyMessage => "No se registraron descuentos de Buche o Reposición en este intervalo.";
    public string CampaignStatusText => _autoPeriodToGalpon && HasSpecificGalpon && TryGetRange(out var start, out var end)
        ? $"Campaña de {_selectedGalponName}: {start.ToDateTime(TimeOnly.MinValue).ToString("dd MMM yyyy", Spanish)} – {end.ToDateTime(TimeOnly.MinValue).ToString("dd MMM yyyy", Spanish)}"
        : "";
    public string SalesTotalText => Money(_periodGuides.Sum(guide => SaleForSelection(guide, _selectedGalponName)));
    public string NetWeightText => $"{_periodGuides.Sum(guide => NetForSelection(guide, _selectedGalponName)):N1} kg";
    public string BirdTotalText => $"{_periodGuides.Sum(guide => BirdsForSelection(guide, _selectedGalponName)):N0}";
    public string BalanceText => Money(_periodGuides.Sum(guide => BalanceForSelection(guide, _selectedGalponName)));
    public string GuideCountText => $"{_periodGuides.Count(guide => _selectedGalponName == "*" || guide.Galpones.Any(galpon => string.Equals(galpon.Name, _selectedGalponName, StringComparison.OrdinalIgnoreCase))):N0} guías";
    public double AverageChartHeight => Math.Max(170, GalponAveragePoints.Count * 24d + 28);
    public string BucheDiscountTotalText => Money(DiscountTrendPoints.Sum(point => point.Value));
    public string RepositionDiscountTotalText => Money(DiscountTrendPoints.Sum(point => point.SecondaryValue));

    public string TimelineCaption => _selectedPeriodKey switch
    {
        "30d" => "Venta por semana · S/",
        "range" => "Venta en el intervalo · S/",
        "all" => TimelinePoints.Count > 0 && TimelinePoints[0].Label.Length == 4 ? "Venta por año · S/" : "Venta por mes · S/",
        _ => "Venta por mes · S/"
    };

    public string AverageCaption => HasSpecificGalpon
        ? $"Promedio de peso · Galpón {_selectedGalponName} · kg/ave"
        : "Promedio de peso por galpón · kg/ave";

    public string TimelineAccessibility => ChartAccessibility("Venta por periodo", TimelinePoints);
    public string CategoryAccessibility => ChartAccessibility("Aves por categoría", CategoryPoints);
    public string CustomerAccessibility => ChartAccessibility("Clientes principales", CustomerPoints);
    public string GalponAverageAccessibility => ChartAccessibility("Promedio de peso por galpón", GalponAveragePoints);
    public string DiscountTrendAccessibility => DiscountAccessibility(DiscountTrendPoints);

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

    public IReadOnlyList<SalesAnalysisPoint> GalponAveragePoints
    {
        get => _galponAveragePoints;
        private set { _galponAveragePoints = value; Notify(); }
    }

    public IReadOnlyList<SalesAnalysisPoint> DiscountTrendPoints
    {
        get => _discountTrendPoints;
        private set { _discountTrendPoints = value; Notify(); }
    }

    public void Refresh()
    {
        _allGuides = _database.LoadConfirmedGuides()
            .Where(guide => guide.IsConfirmed)
            .OrderBy(guide => guide.Date)
            .ToList();
        var names = _allGuides.SelectMany(guide => guide.Galpones)
            .Select(galpon => galpon.Name?.Trim() ?? "")
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        GalponOptions.Clear();
        GalponOptions.Add(new AnalysisGalponOption("*", "Todos"));
        foreach (var name in names) GalponOptions.Add(new AnalysisGalponOption(name, name));
        if (!GalponOptions.Any(option => option.Name == _selectedGalponName))
        {
            _selectedGalponName = "*";
            Notify(nameof(SelectedGalponName));
            Notify(nameof(HasSpecificGalpon));
        }
        else
        {
            Notify(nameof(SelectedGalponName));
        }
        Notify(nameof(SelectedGalponOption));
        Notify(nameof(CampaignStatusText));

        if (!_rangeInitialized)
        {
            var start = _allGuides.Count > 0 ? _allGuides.Min(guide => guide.Date) : DateOnly.FromDateTime(DateTime.Today);
            var end = _allGuides.Count > 0 ? _allGuides.Max(guide => guide.Date) : DateOnly.FromDateTime(DateTime.Today);
            _rangeStartDate = start.ToDateTime(TimeOnly.MinValue);
            _rangeEndDate = end.ToDateTime(TimeOnly.MinValue);
            _rangeInitialized = true;
            Notify(nameof(RangeStartDate));
            Notify(nameof(RangeEndDate));
        }

        Recalculate();
    }

    private void Recalculate()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var hasPeriodRange = TryGetPeriodRange(out var periodStart, out var periodEnd);
        _periodGuides = _selectedPeriodKey switch
        {
            "30d" => _allGuides.Where(guide => guide.Date >= today.AddDays(-29) && guide.Date <= today).ToList(),
            "12m" => _allGuides.Where(guide => guide.Date >= new DateOnly(today.Year, today.Month, 1).AddMonths(-11) && guide.Date <= today).ToList(),
            "range" when hasPeriodRange => _allGuides.Where(guide => guide.Date >= periodStart && guide.Date <= periodEnd).ToList(),
            "range" => [],
            _ => _allGuides
        };

        TimelinePoints = BuildTimeline(_periodGuides, today, _selectedPeriodKey, hasPeriodRange ? periodStart : null, hasPeriodRange ? periodEnd : null, _selectedGalponName);
        CategoryPoints = BuildCategories(_periodGuides, _selectedGalponName);
        CustomerPoints = BuildCustomers(_periodGuides, _selectedGalponName);
        GalponAveragePoints = BuildGalponAverages(_periodGuides, _selectedGalponName);
        DiscountTrendPoints = BuildDiscountTrend(_periodGuides, today, _selectedPeriodKey,
            hasPeriodRange ? periodStart : null,
            hasPeriodRange ? periodEnd : null,
            _selectedGalponName);

        Notify(nameof(HasData));
        Notify(nameof(HasAverageData));
        Notify(nameof(HasDiscountData));
        Notify(nameof(EmptyMessage));
        Notify(nameof(AverageEmptyMessage));
        Notify(nameof(DiscountEmptyMessage));
        Notify(nameof(CampaignStatusText));
        Notify(nameof(SalesTotalText));
        Notify(nameof(NetWeightText));
        Notify(nameof(BirdTotalText));
        Notify(nameof(BalanceText));
        Notify(nameof(GuideCountText));
        Notify(nameof(AverageCaption));
        Notify(nameof(AverageChartHeight));
        Notify(nameof(BucheDiscountTotalText));
        Notify(nameof(RepositionDiscountTotalText));
        Notify(nameof(TimelineCaption));
        Notify(nameof(TimelineAccessibility));
        Notify(nameof(CategoryAccessibility));
        Notify(nameof(CustomerAccessibility));
        Notify(nameof(GalponAverageAccessibility));
        Notify(nameof(DiscountTrendAccessibility));
    }

    private bool TryGetRange(out DateOnly start, out DateOnly end)
    {
        start = default;
        end = default;
        if (_rangeStartDate is not { } startDate || _rangeEndDate is not { } endDate) return false;
        start = DateOnly.FromDateTime(startDate);
        end = DateOnly.FromDateTime(endDate);
        return start <= end;
    }

    private bool TryGetPeriodRange(out DateOnly start, out DateOnly end)
    {
        if (_selectedPeriodKey == "range") return TryGetRange(out start, out end);
        start = default;
        end = default;
        return false;
    }

    private void ClearAutomaticCampaignWhenDateChanges()
    {
        if (!_autoPeriodToGalpon) return;
        _autoPeriodToGalpon = false;
        Notify(nameof(AutoPeriodToGalpon));
        Notify(nameof(CampaignStatusText));
    }

    private void UpdateRangeToGalponHistory()
    {
        var dates = _allGuides
            .Where(guide => guide.Galpones.Any(galpon => string.Equals(galpon.Name, _selectedGalponName, StringComparison.OrdinalIgnoreCase)))
            .Where(guide => BirdsForSelection(guide, _selectedGalponName) > 0 || NetForSelection(guide, _selectedGalponName) > 0)
            .Select(guide => guide.Date)
            .ToList();
        if (dates.Count == 0)
        {
            _autoPeriodToGalpon = false;
            Notify(nameof(AutoPeriodToGalpon));
            Notify(nameof(CampaignStatusText));
            return;
        }

        _rangeStartDate = dates.Min().ToDateTime(TimeOnly.MinValue);
        _rangeEndDate = dates.Max().ToDateTime(TimeOnly.MinValue);
        Notify(nameof(RangeStartDate));
        Notify(nameof(RangeEndDate));
        if (_selectedPeriodKey != "range")
        {
            _selectedPeriodKey = "range";
            Notify(nameof(SelectedPeriodKey));
            Notify(nameof(IsCustomPeriod));
        }
        Notify(nameof(CampaignStatusText));
    }

    private static IReadOnlyList<SalesAnalysisPoint> BuildTimeline(
        IReadOnlyList<GuideDraft> guides, DateOnly today, string periodKey, DateOnly? rangeStart, DateOnly? rangeEnd, string selectedGalpon)
    {
        if (periodKey == "30d")
        {
            var firstDay = today.AddDays(-29);
            return Enumerable.Range(0, 5)
                .Select(index =>
                {
                    var start = firstDay.AddDays(index * 6);
                    var end = index == 4 ? today : start.AddDays(5);
                    var value = guides.Where(guide => guide.Date >= start && guide.Date <= end).Sum(guide => SaleForSelection(guide, selectedGalpon));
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
                    var value = guides.Where(guide => guide.Date >= start && guide.Date <= end).Sum(guide => SaleForSelection(guide, selectedGalpon));
                    return Point(start.ToDateTime(TimeOnly.MinValue).ToString("MMM", Spanish).ToLowerInvariant(), value, Money(value), Color.FromRgb(81, 157, 191));
                })
                .ToList();
        }

        if (periodKey == "range" && rangeStart.HasValue && rangeEnd.HasValue)
        {
            var firstMonth = new DateOnly(rangeStart.Value.Year, rangeStart.Value.Month, 1);
            var lastMonth = new DateOnly(rangeEnd.Value.Year, rangeEnd.Value.Month, 1);
            var monthSpan = (lastMonth.Year - firstMonth.Year) * 12 + lastMonth.Month - firstMonth.Month + 1;
            if (monthSpan <= 24)
            {
                return Enumerable.Range(0, monthSpan)
                    .Select(index =>
                    {
                        var start = firstMonth.AddMonths(index);
                        var end = start.AddMonths(1).AddDays(-1);
                        var value = guides.Where(guide => guide.Date >= start && guide.Date <= end).Sum(guide => SaleForSelection(guide, selectedGalpon));
                        return Point(start.ToDateTime(TimeOnly.MinValue).ToString("MMM yy", Spanish).ToLowerInvariant(), value, Money(value), Color.FromRgb(81, 157, 191));
                    })
                    .ToList();
            }

            return Enumerable.Range(rangeStart.Value.Year, rangeEnd.Value.Year - rangeStart.Value.Year + 1)
                .Select(year =>
                {
                    var start = new DateOnly(year, 1, 1);
                    var end = new DateOnly(year, 12, 31);
                    var value = guides.Where(guide => guide.Date >= start && guide.Date <= end).Sum(guide => SaleForSelection(guide, selectedGalpon));
                    return Point(year.ToString(CultureInfo.InvariantCulture), value, Money(value), Color.FromRgb(81, 157, 191));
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
                    var value = guides.Where(guide => guide.Date >= start && guide.Date <= end).Sum(guide => SaleForSelection(guide, selectedGalpon));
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
                var value = guides.Where(guide => guide.Date >= start && guide.Date <= end).Sum(guide => SaleForSelection(guide, selectedGalpon));
                return Point(year.ToString(CultureInfo.InvariantCulture), value, Money(value), Color.FromRgb(81, 157, 191));
            })
            .ToList();
    }

    private static IReadOnlyList<SalesAnalysisPoint> BuildGalponAverages(IReadOnlyList<GuideDraft> guides, string selectedGalpon)
    {
        var totals = new Dictionary<string, (decimal NetWeight, int Birds)>(StringComparer.OrdinalIgnoreCase);
        foreach (var guide in guides)
        foreach (var galpon in guide.Galpones)
        {
            if (selectedGalpon != "*" && !string.Equals(galpon.Name, selectedGalpon, StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var section in SectionsByCategory(galpon).SelectMany(item => item.Sections))
            {
                var contribution = SectionAverageContribution(section);
                if (contribution.Birds <= 0 || string.IsNullOrWhiteSpace(galpon.Name)) continue;
                var current = totals.GetValueOrDefault(galpon.Name);
                totals[galpon.Name] = (current.NetWeight + contribution.NetWeight, current.Birds + contribution.Birds);
            }
        }

        return totals.OrderBy(pair => pair.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select((pair, index) =>
            {
                var average = pair.Value.Birds == 0 ? 0 : pair.Value.NetWeight / pair.Value.Birds;
                return Point(pair.Key, average, $"{average.ToString("N2", Spanish)} kg/ave", GalponColors[index % GalponColors.Length]);
            })
            .ToList();
    }

    private static IReadOnlyList<SalesAnalysisPoint> BuildDiscountTrend(
        IReadOnlyList<GuideDraft> guides, DateOnly today, string periodKey, DateOnly? rangeStart, DateOnly? rangeEnd, string selectedGalpon)
    {
        var buckets = BuildTrendBuckets(guides, today, periodKey, rangeStart, rangeEnd);
        return buckets.Select(bucket =>
        {
            var inBucket = guides.Where(guide => guide.Date >= bucket.Start && guide.Date <= bucket.End).ToList();
            var buche = inBucket.Sum(guide => DiscountAmountForGalpon(guide, "Buche", selectedGalpon));
            var reposition = inBucket.Sum(guide => DiscountAmountForGalpon(guide, "Reposición", selectedGalpon));
            return new SalesAnalysisPoint(bucket.Label, buche, Money(buche), Color.FromRgb(61, 168, 211))
            {
                SecondaryValue = reposition,
                SecondaryDisplayValue = Money(reposition),
                SecondaryColor = Color.FromRgb(218, 113, 101)
            };
        }).ToList();
    }

    private static IReadOnlyList<(string Label, DateOnly Start, DateOnly End)> BuildTrendBuckets(
        IReadOnlyList<GuideDraft> guides, DateOnly today, string periodKey, DateOnly? rangeStart, DateOnly? rangeEnd)
    {
        if (periodKey == "30d")
        {
            var firstDay = today.AddDays(-29);
            return Enumerable.Range(0, 5).Select(index =>
            {
                var start = firstDay.AddDays(index * 6);
                var end = index == 4 ? today : start.AddDays(5);
                return ($"{start.Day:00}–{end.Day:00}", start, end);
            }).ToList();
        }

        if (periodKey == "12m")
        {
            var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-11);
            return Enumerable.Range(0, 12).Select(index =>
            {
                var start = firstMonth.AddMonths(index);
                return (start.ToDateTime(TimeOnly.MinValue).ToString("MMM", Spanish).ToLowerInvariant(), start, start.AddMonths(1).AddDays(-1));
            }).ToList();
        }

        var dataStart = periodKey == "range" && rangeStart.HasValue
            ? rangeStart.Value
            : guides.Count > 0 ? guides.Min(guide => guide.Date) : today.AddMonths(-11);
        var dataEnd = periodKey == "range" && rangeEnd.HasValue
            ? rangeEnd.Value
            : guides.Count > 0 ? guides.Max(guide => guide.Date) : today;
        var first = new DateOnly(dataStart.Year, dataStart.Month, 1);
        var last = new DateOnly(dataEnd.Year, dataEnd.Month, 1);
        var months = (last.Year - first.Year) * 12 + last.Month - first.Month + 1;
        if (months <= 24)
            return Enumerable.Range(0, Math.Max(1, months)).Select(index =>
            {
                var start = first.AddMonths(index);
                return (start.ToDateTime(TimeOnly.MinValue).ToString("MMM yy", Spanish).ToLowerInvariant(), start, start.AddMonths(1).AddDays(-1));
            }).ToList();

        return Enumerable.Range(dataStart.Year, dataEnd.Year - dataStart.Year + 1).Select(year =>
        {
            var start = new DateOnly(year, 1, 1);
            return (year.ToString(CultureInfo.InvariantCulture), start, new DateOnly(year, 12, 31));
        }).ToList();
    }

    private static decimal DiscountAmountForGalpon(GuideDraft guide, string type, string selectedGalpon)
    {
        var matching = guide.Adjustments.Where(adjustment => adjustment.Type == type).ToList();
        if (selectedGalpon == "*") return matching.Sum(adjustment => GuideCalculator.AdjustmentAmount(guide, adjustment));

        var individual = matching
            .Where(adjustment => adjustment.IsIndividual && string.Equals(adjustment.Galpon, selectedGalpon, StringComparison.OrdinalIgnoreCase))
            .Sum(adjustment => GuideCalculator.AdjustmentAmount(guide, adjustment));
        var general = matching
            .Where(adjustment => !adjustment.IsIndividual)
            .Sum(adjustment => GuideCalculator.AdjustmentAmount(guide, adjustment));
        var guideSale = GuideCalculator.SaleTotal(guide);
        var galponSale = guide.Galpones
            .Where(galpon => string.Equals(galpon.Name, selectedGalpon, StringComparison.OrdinalIgnoreCase))
            .SelectMany(galpon => SectionsByCategory(galpon).SelectMany(item => item.Sections))
            .Sum(section => GuideCalculator.LotSaleAmount(section));
        return individual + (guideSale == 0 ? 0 : general * galponSale / guideSale);
    }

    private static decimal SaleForSelection(GuideDraft guide, string selectedGalpon) => selectedGalpon == "*"
        ? GuideCalculator.SaleTotal(guide)
        : guide.Galpones
            .Where(galpon => string.Equals(galpon.Name, selectedGalpon, StringComparison.OrdinalIgnoreCase))
            .SelectMany(galpon => SectionsByCategory(galpon).SelectMany(item => item.Sections))
            .Sum(GuideCalculator.LotSaleAmount);

    private static decimal NetForSelection(GuideDraft guide, string selectedGalpon) => selectedGalpon == "*"
        ? GuideCalculator.TotalNet(guide)
        : guide.Galpones
            .Where(galpon => string.Equals(galpon.Name, selectedGalpon, StringComparison.OrdinalIgnoreCase))
            .SelectMany(galpon => SectionsByCategory(galpon).SelectMany(item => item.Sections))
            .Sum(GuideCalculator.NetWeight);

    private static int BirdsForSelection(GuideDraft guide, string selectedGalpon) => selectedGalpon == "*"
        ? GuideCalculator.TotalBirds(guide)
        : guide.Galpones
            .Where(galpon => string.Equals(galpon.Name, selectedGalpon, StringComparison.OrdinalIgnoreCase))
            .SelectMany(galpon => SectionsByCategory(galpon).SelectMany(item => item.Sections))
            .Sum(section => section.TotalBirdsOverride ?? section.TotalBaskets * section.BirdsPerBasket);

    private static decimal BalanceForSelection(GuideDraft guide, string selectedGalpon)
    {
        if (selectedGalpon == "*") return GuideCalculator.Balance(guide);

        var guideSale = GuideCalculator.SaleTotal(guide);
        var galponSale = SaleForSelection(guide, selectedGalpon);
        var share = guideSale == 0 ? 0 : galponSale / guideSale;
        decimal AllocatedAmount(AdjustmentDraft adjustment)
        {
            var amount = GuideCalculator.AdjustmentAmount(guide, adjustment);
            if (!adjustment.IsIndividual) return amount * share;
            return string.Equals(adjustment.Galpon, selectedGalpon, StringComparison.OrdinalIgnoreCase) ? amount : 0;
        }
        var discounts = guide.Adjustments.Where(adjustment => adjustment.Type != "Cargo").Sum(AllocatedAmount);
        var charges = guide.Adjustments.Where(adjustment => adjustment.Type == "Cargo").Sum(AllocatedAmount);
        var payments = guide.Payments.Sum(payment =>
        {
            if (!payment.IsIndividual) return payment.Amount * share;
            return string.Equals(payment.Galpon, selectedGalpon, StringComparison.OrdinalIgnoreCase) ? payment.Amount : 0;
        });
        return galponSale - discounts + charges - payments;
    }

    private static IReadOnlyList<SalesAnalysisPoint> BuildCategories(IReadOnlyList<GuideDraft> guides, string selectedGalpon)
    {
        var birds = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["Machos"] = 0,
            ["Hembras"] = 0,
            ["Mixto"] = 0
        };

        foreach (var guide in guides)
        foreach (var galpon in guide.Galpones)
        {
        if (selectedGalpon != "*" && !string.Equals(galpon.Name, selectedGalpon, StringComparison.OrdinalIgnoreCase)) continue;
        foreach (var (category, sections) in SectionsByCategory(galpon))
        foreach (var section in sections)
            birds[category] += section.TotalBirdsOverride ?? section.TotalBaskets * section.BirdsPerBasket;
        }

        return
        [
            Point("Machos", birds["Machos"], $"{birds["Machos"]:N0} aves", Color.FromRgb(61, 168, 211)),
            Point("Hembras", birds["Hembras"], $"{birds["Hembras"]:N0} aves", Color.FromRgb(218, 113, 101)),
            Point("Mixto", birds["Mixto"], $"{birds["Mixto"]:N0} aves", Color.FromRgb(157, 122, 204))
        ];
    }

    private static IReadOnlyList<SalesAnalysisPoint> BuildCustomers(IReadOnlyList<GuideDraft> guides, string selectedGalpon) => guides
        .Where(guide => !string.IsNullOrWhiteSpace(guide.CustomerName))
        .GroupBy(guide => guide.CustomerName.Trim(), StringComparer.OrdinalIgnoreCase)
        .Select(group => new { Name = group.Key, Sales = group.Sum(guide => SaleForSelection(guide, selectedGalpon)) })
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

    private static (decimal NetWeight, int Birds) SectionAverageContribution(SexWeightDraft section)
    {
        if (section.TotalBaskets <= 0 || section.BirdsPerBasket <= 0) return (0, 0);

        var totalTare = section.Taras.Sum(row => row.WeightKg);
        decimal netWeight = 0;
        var birds = 0;
        foreach (var weighing in section.Tandas)
        {
            var basketCount = Math.Clamp(weighing.BasketCount, 0, 5);
            if (weighing.GrossKg <= 0 || basketCount <= 0) continue;
            var batchTare = totalTare * basketCount / section.TotalBaskets;
            var batchNet = weighing.GrossKg - batchTare;
            if (batchNet <= 0) continue;
            netWeight += batchNet;
            birds += section.BirdsPerBasket * basketCount;
        }

        return (netWeight, birds);
    }

    private static GuideDraft Combine(IReadOnlyList<GuideDraft> guides) => new()
    {
        Galpones = guides.SelectMany(guide => guide.Galpones).ToList()
    };

    private static SalesAnalysisPoint Point(string label, decimal value, string displayValue, Color color) =>
        new(label, value, displayValue, color);

    private static string ChartAccessibility(string title, IReadOnlyList<SalesAnalysisPoint> points) =>
        points.Count == 0 ? title : $"{title}: {string.Join("; ", points.Select(point => $"{point.Label}, {point.DisplayValue}"))}";

    private static string DiscountAccessibility(IReadOnlyList<SalesAnalysisPoint> points) => points.Count == 0
        ? "Descuentos de Buche y Reposición"
        : $"Descuentos por periodo: {string.Join("; ", points.Select(point => $"{point.Label}, Buche {point.DisplayValue}, Reposición {point.SecondaryDisplayValue}"))}";

    private static string Money(decimal value) => $"S/ {value.ToString("N2", Spanish)}";

    private void Notify([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed record AnalysisPeriodOption(string Key, string Label)
{
    public override string ToString() => Label;
}

public sealed record AnalysisGalponOption(string Name, string Label)
{
    public override string ToString() => Label;
}

public sealed record SalesAnalysisPoint(string Label, decimal Value, string DisplayValue, Color Color)
{
    public decimal SecondaryValue { get; init; }
    public string SecondaryDisplayValue { get; init; } = "";
    public Color SecondaryColor { get; init; } = Color.FromRgb(218, 113, 101);
}
