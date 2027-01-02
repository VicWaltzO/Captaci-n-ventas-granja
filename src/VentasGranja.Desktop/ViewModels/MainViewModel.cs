using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows.Threading;
using VentasGranja.Core;
using VentasGranja.Desktop.Persistence;

namespace VentasGranja.Desktop.ViewModels;

public abstract class ObservableModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? Changed;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    protected void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}

public sealed class TareRowViewModel : ObservableModel
{
    private decimal _weightKg;
    private int _birds;

    public TareRowViewModel(int number, decimal weightKg = 0, int birds = 0)
    {
        Number = number;
        _weightKg = weightKg;
        _birds = birds;
    }

    public int Number { get; }
    public decimal WeightKg { get => _weightKg; set => Set(ref _weightKg, value); }
    public int Birds { get => _birds; set => Set(ref _birds, value); }
}

public sealed class GrossBatchViewModel : ObservableModel
{
    private int _basketCount = 5;
    private decimal _grossKg;

    public GrossBatchViewModel(int number) => Number = number;
    public int Number { get; }
    public int BasketCount { get => _basketCount; set => Set(ref _basketCount, value); }
    public decimal GrossKg { get => _grossKg; set => Set(ref _grossKg, value); }
    internal void SetCalculatedBasketCount(int value) => _basketCount = Math.Clamp(value, 0, 5);
}

public sealed class WeighingRowViewModel : INotifyPropertyChanged
{
    private readonly WeightGroupViewModel _group;
    private readonly int _index;

    public WeighingRowViewModel(WeightGroupViewModel group, int index)
    {
        _group = group;
        _index = index;
    }

    public int Number => _index + 1;
    public decimal? TareKg
    {
        get => _index < _group.Taras.Count && _group.Taras[_index].WeightKg != 0 ? _group.Taras[_index].WeightKg : null;
        set => _group.SetTare(_index, value ?? 0);
    }
    public decimal? GrossKg
    {
        get => _index < _group.Tandas.Count && _group.Tandas[_index].GrossKg != 0 ? _group.Tandas[_index].GrossKg : null;
        set => _group.SetGross(_index, value ?? 0);
    }
    public decimal? Prom
    {
        get
        {
            if (_index >= _group.Tandas.Count || _group.Tandas[_index].GrossKg <= 0 || _group.TotalBaskets <= 0 || _group.BirdsPerBasket <= 0) return null;

            var basketCount = _group.Tandas[_index].BasketCount;
            if (basketCount <= 0) return null;

            var tareForThisBatch = _group.TareTotal * basketCount / _group.TotalBaskets;
            var netWeight = _group.Tandas[_index].GrossKg - tareForThisBatch;
            return netWeight <= 0 ? null : netWeight / (_group.BirdsPerBasket * basketCount);
        }
    }

    public int BirdCount => _index < _group.Tandas.Count
        ? _group.Tandas[_index].BasketCount * _group.BirdsPerBasket
        : 0;

    public bool PromIsInvalid
    {
        get
        {
            if (_index >= _group.Tandas.Count || _group.Tandas[_index].GrossKg <= 0) return false;
            if (_group.TotalBaskets <= 0 || _group.BirdsPerBasket <= 0 || _group.Tandas[_index].BasketCount <= 0) return true;

            var tareForThisBatch = _group.TareTotal * _group.Tandas[_index].BasketCount / _group.TotalBaskets;
            return _group.Tandas[_index].GrossKg <= tareForThisBatch;
        }
    }

    public string PromDisplay => PromIsInvalid ? "Revisar" : Prom?.ToString("0.0") ?? string.Empty;

    public string PromExplanation
    {
        get
        {
            if (_index >= _group.Tandas.Count || _group.Tandas[_index].GrossKg <= 0) return string.Empty;
            if (_group.TotalBaskets <= 0 || _group.BirdsPerBasket <= 0)
                return "Revisa las jabas totales y las aves por jaba.";

            var basketCount = _group.Tandas[_index].BasketCount;
            if (basketCount <= 0) return "Esta fila no tiene jabas asignadas. Revisa las jabas totales o agrega una fila de pesada.";

            var grossKg = _group.Tandas[_index].GrossKg;
            var tareForThisBatch = _group.TareTotal * basketCount / _group.TotalBaskets;
            if (grossKg <= tareForThisBatch)
                return $"Revisa el bruto: {grossKg:N1} kg no supera la tara prorrateada de {tareForThisBatch:N1} kg para {basketCount} jabas.";

            return string.Empty;
        }
    }

    public void Refresh()
    {
        Notify(nameof(TareKg));
        Notify(nameof(GrossKg));
        Notify(nameof(Prom));
        Notify(nameof(PromIsInvalid));
        Notify(nameof(PromDisplay));
        Notify(nameof(PromExplanation));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Notify(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class WeightGroupViewModel : ObservableModel
{
    private decimal _pricePerKg;
    private decimal _saleAmount;
    private decimal _allocatedGeneralPayments;
    private int _totalBaskets;
    private int _birdsPerBasket = 8;
    private int? _totalBirdsOverride;
    private string _galponCode = "";
    private bool _isEnsuringRows;
    private bool _isLoadingRows;
    private bool _isOrderingSectionDiscounts;
    private bool _sectionDiscountPresentationRefreshScheduled;
    private bool _isWeighingsExpanded = true;

    public WeightGroupViewModel(string sex, decimal pricePerKg = 0, int sectionNumber = 1)
    {
        Sex = sex;
        SectionTitle = sectionNumber == 1 ? sex : $"{sex} {sectionNumber}";
        _pricePerKg = pricePerKg;
        PaymentGroup = new PaymentGroupViewModel(PaymentViewModel.AvailableMethods, this);
        SectionDiscounts.CollectionChanged += (_, _) =>
        {
            Notify(nameof(HasBucheDiscount));
            Notify(nameof(HasRepositionDiscount));
            Notify(nameof(HasCargoDiscount));
            Notify(nameof(HasExtraDiscount));
            ScheduleSectionDiscountPresentationRefresh();
        };
        Taras.CollectionChanged += (_, _) => { if (!_isEnsuringRows && !_isLoadingRows) Refresh(); };
        Tandas.CollectionChanged += (_, _) => { if (!_isEnsuringRows && !_isLoadingRows) Refresh(); };
    }

    public string Sex { get; }
    public string SectionTitle { get; private set; }
    public string GalponCode => _galponCode;
    public string CardTitle => string.IsNullOrWhiteSpace(GalponCode) ? SectionTitle : $"{GalponCode} · {SectionTitle}";
    public bool CanRemove => true;
    public Guid SectionId { get; private set; } = Guid.NewGuid();
    public ObservableCollection<TareRowViewModel> Taras { get; } = [];
    public ObservableCollection<GrossBatchViewModel> Tandas { get; } = [];
    public ObservableCollection<WeighingRowViewModel> Weighings { get; } = [];
    public bool IsWeighingsExpanded
    {
        get => _isWeighingsExpanded;
        private set
        {
            if (!Set(ref _isWeighingsExpanded, value)) return;
        }
    }
    public ObservableCollection<AdjustmentViewModel> SectionDiscounts { get; } = [];
    public PaymentGroupViewModel PaymentGroup { get; }
    public void SetWeighingsExpanded(bool expanded) => IsWeighingsExpanded = expanded;
    public ObservableCollection<PaymentViewModel> SectionPayments => PaymentGroup.Entries;
    public bool HasBucheDiscount => SectionDiscounts.Any(item => item.Type == "Buche");
    public bool HasRepositionDiscount => SectionDiscounts.Any(item => item.Type == "Reposición");
    public bool HasCargoDiscount => SectionDiscounts.Any(item => item.Type == "Cargo");
    public bool HasExtraDiscount => SectionDiscounts.Any(item => item.Type == "Desc.");
    public decimal PricePerKg { get => _pricePerKg; set { if (Set(ref _pricePerKg, value)) Refresh(); } }
    public int TotalBaskets
    {
        get => _totalBaskets;
        set
        {
            if (!Set(ref _totalBaskets, Math.Max(0, value))) return;
            _totalBirdsOverride = null;
            Notify(nameof(TotalBirdsInput));
            Refresh();
        }
    }
    public int BirdsPerBasket
    {
        get => _birdsPerBasket;
        set
        {
            if (!Set(ref _birdsPerBasket, Math.Max(0, value))) return;
            _totalBirdsOverride = null;
            Notify(nameof(TotalBirdsInput));
            Refresh();
        }
    }
    public int TotalBirds => _totalBirdsOverride ?? _totalBaskets * _birdsPerBasket;
    public string TotalBirdsInput
    {
        get => TotalBirds == 0 ? string.Empty : TotalBirds.ToString();
        set
        {
            int? overrideValue;
            if (string.IsNullOrWhiteSpace(value))
                overrideValue = null;
            else if (int.TryParse(value, out var parsed))
                overrideValue = Math.Max(0, parsed);
            else
                return;

            if (_totalBirdsOverride == overrideValue)
            {
                Notify(nameof(TotalBirdsInput));
                return;
            }

            _totalBirdsOverride = overrideValue;
            Refresh();
        }
    }
    public decimal GrossTotal => Tandas.Sum(item => item.GrossKg);
    public decimal TareTotal => Taras.Sum(item => item.WeightKg);
    public decimal NetWeight => GuideCalculator.NetWeight(ToDraft());
    public decimal SaleAmount => _saleAmount;
    public decimal CardPaymentTotal => PaymentGroup.Entries.Sum(payment => payment.Amount) + _allocatedGeneralPayments;
    public decimal CardBalance => SaleAmount - CardPaymentTotal;
    public string CardBalanceSummaryText => $"S/ {CardBalance:N2}";
    public int BirdTotal => Taras.Sum(item => item.Birds);
    public decimal GeneralAverage
    {
        get
        {
            var validRows = Weighings
                .Where(item => item.Prom.HasValue && item.BirdCount > 0)
                .ToList();
            var birdCount = validRows.Sum(item => item.BirdCount);
            return birdCount == 0
                ? 0
                : validRows.Sum(item => item.Prom!.Value * item.BirdCount) / birdCount;
        }
    }
    public string TareSummaryText => TareTotal == 0 ? string.Empty : $"{TareTotal:N1}";
    public string GrossSummaryText => GrossTotal == 0 ? string.Empty : $"{GrossTotal:N1}";
    public string NetSummaryText => NetWeight == 0 ? string.Empty : $"{NetWeight:N1}";
    public string AverageSummaryText => GeneralAverage == 0 ? string.Empty : $"{GeneralAverage:N1}";
    public string SaleSummaryText => SaleAmount == 0 ? string.Empty : $"S/ {SaleAmount:N2}";

    internal void RefreshSaleAmount(GuideDraft guide)
    {
        var saleAmount = GuideCalculator.SectionSaleAmount(guide, SectionId);
        if (_saleAmount == saleAmount) return;

        _saleAmount = saleAmount;
        Notify(nameof(SaleAmount));
        Notify(nameof(SaleSummaryText));
        Notify(nameof(CardBalance));
        Notify(nameof(CardBalanceSummaryText));
    }

    internal void RefreshPaymentSummary(decimal allocatedGeneralPayments)
    {
        if (_allocatedGeneralPayments != allocatedGeneralPayments)
            _allocatedGeneralPayments = allocatedGeneralPayments;

        Notify(nameof(CardPaymentTotal));
        Notify(nameof(CardBalance));
        Notify(nameof(CardBalanceSummaryText));
    }

    internal void SetSectionNumber(int sectionNumber)
    {
        var title = sectionNumber == 1 ? Sex : $"{Sex} {sectionNumber}";
        if (SectionTitle != title)
        {
            SectionTitle = title;
            Notify(nameof(SectionTitle));
            Notify(nameof(CardTitle));
        }
    }

    internal void SetGalponCode(string code)
    {
        if (_galponCode == code) return;
        _galponCode = code;
        Notify(nameof(GalponCode));
        Notify(nameof(CardTitle));
    }

    private void AddTareRecord()
    {
        var row = new TareRowViewModel(Taras.Count + 1);
        row.Changed += (_, _) => Refresh();
        Taras.Add(row);
    }

    private void AddBatchRecord()
    {
        var row = new GrossBatchViewModel(Tandas.Count + 1);
        row.Changed += (_, _) => Refresh();
        Tandas.Add(row);
    }

    public void AddWeighingRow()
    {
        var index = Weighings.Count;
        while (Taras.Count <= index) AddTareRecord();
        while (Tandas.Count <= index) AddBatchRecord();
        EnsureWeighingRows();
    }

    internal void SetTare(int index, decimal weightKg)
    {
        while (Taras.Count <= index) AddTareRecord();
        while (Tandas.Count <= index) AddBatchRecord();
        EnsureWeighingRows();
        if (index < Taras.Count) Taras[index].WeightKg = weightKg;
    }

    internal void SetGross(int index, decimal grossKg)
    {
        while (Taras.Count <= index) AddTareRecord();
        while (Tandas.Count <= index) AddBatchRecord();
        EnsureWeighingRows();
        if (index < Tandas.Count) Tandas[index].GrossKg = grossKg;
    }

    private void EnsureWeighingRows()
    {
        if (_isEnsuringRows) return;
        _isEnsuringRows = true;
        try
        {
            var expectedRows = (int)Math.Ceiling(TotalBaskets / 5m);
            var rowCount = Math.Max(expectedRows, Math.Max(Weighings.Count, Math.Max(Taras.Count, Tandas.Count)));
            while (Taras.Count < rowCount) AddTareRecord();
            while (Tandas.Count < rowCount) AddBatchRecord();
            for (var index = 0; index < Tandas.Count; index++)
                Tandas[index].SetCalculatedBasketCount(Math.Clamp(TotalBaskets - (index * 5), 0, 5));
            while (Weighings.Count < rowCount) Weighings.Add(new WeighingRowViewModel(this, Weighings.Count));
        }
        finally
        {
            _isEnsuringRows = false;
        }
    }

    private void Refresh()
    {
        EnsureWeighingRows();
        Notify(nameof(GrossTotal));
        Notify(nameof(TareTotal));
        Notify(nameof(NetWeight));
        Notify(nameof(SaleAmount));
        Notify(nameof(BirdTotal));
        Notify(nameof(TotalBirds));
        Notify(nameof(TotalBirdsInput));
        Notify(nameof(GeneralAverage));
        Notify(nameof(TareSummaryText));
        Notify(nameof(GrossSummaryText));
        Notify(nameof(NetSummaryText));
        Notify(nameof(AverageSummaryText));
        Notify(nameof(SaleSummaryText));
        Notify(nameof(TotalBaskets));
        foreach (var row in Weighings) row.Refresh();
        RaiseChanged();
    }

    private void RefreshSectionDiscountPresentation()
    {
        if (_isOrderingSectionDiscounts) return;
        _isOrderingSectionDiscounts = true;
        try
        {
            var ordered = SectionDiscounts
                .OrderBy(item => item.Type switch { "Buche" => 0, "Reposición" => 1, "Cargo" => 2, "Desc." => 3, _ => 4 })
                .ToList();
            for (var index = 0; index < ordered.Count; index++)
            {
                var currentIndex = SectionDiscounts.IndexOf(ordered[index]);
                if (currentIndex != index) SectionDiscounts.Move(currentIndex, index);
            }
        }
        finally
        {
            _isOrderingSectionDiscounts = false;
        }

        for (var index = 0; index < SectionDiscounts.Count; index++)
            SectionDiscounts[index].ShowSectionDividerBefore =
                HasBucheDiscount && HasRepositionDiscount && SectionDiscounts[index].Type == "Reposición";
    }

    private void ScheduleSectionDiscountPresentationRefresh()
    {
        if (_isOrderingSectionDiscounts || _sectionDiscountPresentationRefreshScheduled) return;
        _sectionDiscountPresentationRefreshScheduled = true;
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() =>
        {
            _sectionDiscountPresentationRefreshScheduled = false;
            RefreshSectionDiscountPresentation();
        }));
    }

    public void Load(SexWeightDraft draft)
    {
        SectionId = draft.SectionId == Guid.Empty ? Guid.NewGuid() : draft.SectionId;
        _pricePerKg = draft.PricePerKg;
        _totalBaskets = draft.TotalBaskets > 0 ? draft.TotalBaskets : draft.Tandas.Sum(row => row.BasketCount);
        _birdsPerBasket = draft.BirdsPerBasket > 0 ? draft.BirdsPerBasket : 8;
        _totalBirdsOverride = draft.TotalBirdsOverride;
        // Old drafts stored many empty placeholder rows. Keep entered weighings,
        // then let the declared basket count determine the remaining blanks.
        var lastEnteredTare = draft.Taras.FindLastIndex(row => row.WeightKg != 0 || row.Birds != 0);
        var lastEnteredGross = draft.Tandas.FindLastIndex(row => row.GrossKg != 0);
        var enteredRows = Math.Max(lastEnteredTare, lastEnteredGross) + 1;
        _isLoadingRows = true;
        try
        {
            for (var index = 0; index < enteredRows; index++)
            {
                var row = index < draft.Taras.Count ? draft.Taras[index] : new TareDraft { Number = index + 1 };
                var tare = new TareRowViewModel(index + 1, row.WeightKg, row.Birds);
                tare.Changed += (_, _) => Refresh();
                Taras.Add(tare);
                var batchRow = index < draft.Tandas.Count ? draft.Tandas[index] : new GrossBatchDraft { Number = index + 1 };
                var batch = new GrossBatchViewModel(index + 1)
                {
                    BasketCount = batchRow.BasketCount,
                    GrossKg = batchRow.GrossKg
                };
                batch.Changed += (_, _) => Refresh();
                Tandas.Add(batch);
            }
        }
        finally
        {
            _isLoadingRows = false;
        }
        EnsureWeighingRows();
    }

    public SexWeightDraft ToDraft() => new()
    {
        SectionId = SectionId,
        PricePerKg = PricePerKg,
        TotalBaskets = TotalBaskets,
        BirdsPerBasket = BirdsPerBasket,
        TotalBirdsOverride = _totalBirdsOverride,
        Taras = Taras.Select(row => new TareDraft
        {
            Number = row.Number,
            WeightKg = row.WeightKg,
            Birds = row.Birds
        }).ToList(),
        Tandas = Tandas.Select(row => new GrossBatchDraft
        {
            Number = row.Number,
            BasketCount = row.BasketCount,
            GrossKg = row.GrossKg
        }).ToList()
    };
}

public sealed class GalponViewModel : ObservableModel
{
    public static string[] ValidCodes { get; } = Enumerable.Range(1, 12)
        .SelectMany(number => new[] { $"{number}A", $"{number}B", $"{number}C" })
        .ToArray();

    private string _name;
    private string _nameInput;
    private bool _canRemove;

    public GalponViewModel(string name)
    {
        _name = name;
        _nameInput = name;
        MachoSections.CollectionChanged += (_, _) => RefreshSectionLayout();
        HembraSections.CollectionChanged += (_, _) => RefreshSectionLayout();
        MixtoSections.CollectionChanged += (_, _) => RefreshSectionLayout();
    }

    public string[] Codes => ValidCodes;
    public string Name
    {
        get => _name;
        set
        {
            var code = (value ?? string.Empty).Trim().ToUpperInvariant();
            if (!ValidCodes.Contains(code, StringComparer.Ordinal) || !Set(ref _name, code)) return;
            foreach (var section in SectionCards) section.SetGalponCode(code);
            if (_nameInput != code)
            {
                _nameInput = code;
                Notify(nameof(NameInput));
            }
        }
    }
    public string NameInput { get => _nameInput; set => Set(ref _nameInput, value); }

    public void CommitNameInput()
    {
        var code = (_nameInput ?? string.Empty).Trim().ToUpperInvariant();
        if (ValidCodes.Contains(code, StringComparer.Ordinal)) Name = code;
        NameInput = Name;
    }

    internal void SetNameWithoutCommit(string name)
    {
        var code = (name ?? string.Empty).Trim().ToUpperInvariant();
        if (!ValidCodes.Contains(code, StringComparer.Ordinal)) return;
        Name = code;
        NameInput = code;
    }
    public bool CanRemove
    {
        get => _canRemove;
        set
        {
            if (_canRemove == value) return;
            _canRemove = value;
            Notify();
        }
    }
    public ObservableCollection<WeightGroupViewModel> MachoSections { get; } = [];
    public ObservableCollection<WeightGroupViewModel> HembraSections { get; } = [];
    public ObservableCollection<WeightGroupViewModel> MixtoSections { get; } = [];
    public IEnumerable<WeightGroupViewModel> SectionCards => MachoSections.Concat(HembraSections).Concat(MixtoSections);
    public bool HasAnySections => MachoSections.Count + HembraSections.Count + MixtoSections.Count > 0;
    public bool HasMultipleSections => MachoSections.Count + HembraSections.Count + MixtoSections.Count > 1;
    public event Action? SectionLayoutChanged;
    public void AddSection(string sex) => AddSection(sex, markChanged: true);

    private void RefreshSectionLayout()
    {
        Notify(nameof(SectionCards));
        Notify(nameof(HasAnySections));
        Notify(nameof(HasMultipleSections));
        SectionLayoutChanged?.Invoke();
    }

    private void AddSection(string sex, bool markChanged)
    {
        var sections = SectionsFor(sex);
        var group = new WeightGroupViewModel(sex, sectionNumber: sections.Count + 1);
        group.SetGalponCode(Name);
        group.Changed += (_, _) => HandleSectionChanged(group);
        sections.Add(group);
        RefreshSectionNumbers(sections);
        if (markChanged) RaiseChanged();
    }

    public bool RemoveSection(WeightGroupViewModel section)
    {
        var sections = SectionsFor(section.Sex);
        if (!section.CanRemove || !sections.Remove(section)) return false;

        RefreshSectionNumbers(sections);
        RaiseChanged();
        return true;
    }

    private static void RefreshSectionNumbers(ObservableCollection<WeightGroupViewModel> sections)
    {
        for (var index = 0; index < sections.Count; index++)
            sections[index].SetSectionNumber(index + 1);
    }

    private void LoadSections(string sex, IReadOnlyList<SexWeightDraft> drafts)
    {
        var sections = SectionsFor(sex);
        sections.Clear();
        for (var index = 0; index < drafts.Count; index++)
        {
            var group = new WeightGroupViewModel(sex, sectionNumber: index + 1);
            group.SetGalponCode(Name);
            group.Changed += (_, _) => HandleSectionChanged(group);
            group.Load(drafts[index]);
            sections.Add(group);
        }
    }

    private void HandleSectionChanged(WeightGroupViewModel section)
    {
        RaiseChanged();
        PriceChanged?.Invoke(section);
    }

    public event Action<WeightGroupViewModel>? PriceChanged;

    public static GalponViewModel FromDraft(GalponDraft draft)
    {
        var viewModel = new GalponViewModel(draft.Name);
        if (draft.HasExplicitSections || draft.MachoSections.Count > 0)
            viewModel.LoadSections("Machos", draft.MachoSections);
        else if (HasLegacySectionData(draft.Machos))
            viewModel.LoadSections("Machos", [draft.Machos]);

        if (draft.HasExplicitSections || draft.HembraSections.Count > 0)
            viewModel.LoadSections("Hembras", draft.HembraSections);
        else if (HasLegacySectionData(draft.Hembras))
            viewModel.LoadSections("Hembras", [draft.Hembras]);

        if (draft.HasExplicitSections || draft.MixtoSections.Count > 0)
            viewModel.LoadSections("Mixto", draft.MixtoSections);
        else if (HasLegacySectionData(draft.Mixtos))
            viewModel.LoadSections("Mixto", [draft.Mixtos]);

        return viewModel;
    }

    private static bool HasLegacySectionData(SexWeightDraft draft) =>
        draft.PricePerKg != 0 ||
        draft.TotalBaskets != 0 ||
        draft.BirdsPerBasket != 8 ||
        draft.TotalBirdsOverride.HasValue ||
        draft.Taras.Any(row => row.WeightKg != 0 || row.Birds != 0) ||
        draft.Tandas.Any(row => row.BasketCount != 5 || row.GrossKg != 0);

    public GalponDraft ToDraft() => new()
    {
        Name = Name,
        Machos = MachoSections.FirstOrDefault()?.ToDraft() ?? new SexWeightDraft(),
        Hembras = HembraSections.FirstOrDefault()?.ToDraft() ?? new SexWeightDraft(),
        Mixtos = MixtoSections.FirstOrDefault()?.ToDraft() ?? new SexWeightDraft(),
        MachoSections = MachoSections.Select(section => section.ToDraft()).ToList(),
        HembraSections = HembraSections.Select(section => section.ToDraft()).ToList(),
        MixtoSections = MixtoSections.Select(section => section.ToDraft()).ToList(),
        HasExplicitSections = true
    };

    private ObservableCollection<WeightGroupViewModel> SectionsFor(string sex) => sex switch
    {
        "Machos" => MachoSections,
        "Hembras" => HembraSections,
        "Mixto" => MixtoSections,
        _ => throw new ArgumentOutOfRangeException(nameof(sex), sex, "Categoría de tarjeta no válida.")
    };
}

public sealed record DiscountTargetOption(Guid SectionId, string Galpon, string Sex, string SectionTitle)
{
    public string Label => $"{Galpon} · {SectionTitle}";
}

public sealed class GalponLayoutRowViewModel(GalponViewModel first, GalponViewModel? second = null)
{
    public GalponViewModel First { get; } = first;
    public GalponViewModel? Second { get; } = second;
    public bool HasPair => Second is not null;
}

public sealed class AdjustmentViewModel : ObservableModel
{
    private string _type;
    private string _galpon = "";
    private string _sex = "";
    private decimal _quantity;
    private decimal _kgPerUnit;
    private decimal _manualAmount;
    private decimal _calculatedAmount;
    private bool _isQuantityOverridden;
    private bool _isKgPerUnitOverridden;
    private string _reason = "";
    private bool _isIndividual;
    private bool _isAmountOverridden;
    private bool _showSectionDividerBefore;
    private Guid _selectedSectionId;

    public AdjustmentViewModel(string type, ObservableCollection<DiscountTargetOption> availableTargets)
    {
        _type = type;
        AvailableTargets = availableTargets;
    }

    public string Type { get => _type; set { if (Set(ref _type, value)) { Notify(nameof(IsBuche)); Notify(nameof(IsFixedAmount)); } } }
    public string Galpon { get => _galpon; private set { if (Set(ref _galpon, value)) Notify(nameof(ScopeLabel)); } }
    public string Sex { get => _sex; private set { if (Set(ref _sex, value)) Notify(nameof(ScopeLabel)); } }
    public Guid SectionId => SelectedSectionId;
    public ObservableCollection<DiscountTargetOption> AvailableTargets { get; }
    public Guid SelectedSectionId
    {
        get => _selectedSectionId;
        set
        {
            if (!Set(ref _selectedSectionId, value)) return;
            var target = AvailableTargets.FirstOrDefault(option => option.SectionId == value);
            if (target is null) return;
            Galpon = target.Galpon;
            Sex = target.Sex;
            Notify(nameof(ScopeLabel));
        }
    }
    public bool IsIndividual { get => _isIndividual; set { if (Set(ref _isIndividual, value)) { Notify(nameof(ScopeLabel)); Notify(nameof(ScopeActionText)); } } }
    public string ScopeLabel => IsIndividual
        ? AvailableTargets.FirstOrDefault(option => option.SectionId == SelectedSectionId)?.Label ?? "Sección individual"
        : "General";
    public string ScopeActionText => IsIndividual ? "Cambiar a general" : "Cambiar a individual";
    public bool ShowSectionDividerBefore
    {
        get => _showSectionDividerBefore;
        internal set
        {
            if (_showSectionDividerBefore == value) return;
            _showSectionDividerBefore = value;
            Notify();
        }
    }
    public decimal Quantity
    {
        get => _quantity;
        set
        {
            if (_quantity == value) return;
            _isQuantityOverridden = true;
            Set(ref _quantity, value);
        }
    }
    public decimal KgPerUnit
    {
        get => _kgPerUnit;
        set
        {
            if (_kgPerUnit == value) return;
            _isKgPerUnitOverridden = true;
            Set(ref _kgPerUnit, value);
        }
    }
    public decimal ManualAmount { get => _manualAmount; set { if (Set(ref _manualAmount, value)) Notify(nameof(Amount)); } }
    public bool IsAmountOverridden { get => _isAmountOverridden; set { if (Set(ref _isAmountOverridden, value)) Notify(nameof(Amount)); } }
    public decimal Amount
    {
        get => IsAmountOverridden ? ManualAmount : CalculatedAmount;
        set
        {
            IsAmountOverridden = true;
            ManualAmount = value;
        }
    }
    public string Reason { get => _reason; set => Set(ref _reason, value); }
    public bool IsBuche => Type == "Buche";
    public bool IsFixedAmount => Type is "Cargo" or "Desc.";
    public decimal CalculatedAmount => _calculatedAmount;

    public void ToggleScope()
    {
        if (!IsIndividual && SelectedSectionId == Guid.Empty && AvailableTargets.Count > 0)
            SelectedSectionId = AvailableTargets[0].SectionId;
        IsIndividual = !IsIndividual;
    }

    public void RefreshAutomaticInputs(GuideViewModel guide)
    {
        var target = IsIndividual ? guide.FindSection(SelectedSectionId) : null;

        if (Type == "Buche" && !_isQuantityOverridden)
        {
            var quantity = IsIndividual ? target?.TotalBirds ?? 0 : guide.TotalBirds;
            if (_quantity != quantity)
            {
                _quantity = quantity;
                Notify(nameof(Quantity));
            }
        }

        if (Type == "Reposición" && !_isKgPerUnitOverridden)
        {
            var kgPerUnit = IsIndividual ? target?.GeneralAverage ?? 0 : guide.GeneralAverage;
            if (_kgPerUnit != kgPerUnit)
            {
                _kgPerUnit = kgPerUnit;
                Notify(nameof(KgPerUnit));
            }
        }
    }

    public void RefreshCalculatedAmount(GuideDraft guide)
    {
        if (IsFixedAmount)
        {
            if (!IsAmountOverridden && _calculatedAmount != 0)
            {
                _calculatedAmount = 0;
                Notify(nameof(CalculatedAmount));
                Notify(nameof(Amount));
            }
            return;
        }
        if (IsAmountOverridden) return;

        var calculatedAmount = GuideCalculator.AdjustmentAmount(guide, ToDraft());
        if (_calculatedAmount == calculatedAmount) return;

        _calculatedAmount = calculatedAmount;
        Notify(nameof(CalculatedAmount));
        Notify(nameof(Amount));
    }

    public AdjustmentDraft ToDraft() => new()
    {
        Type = Type,
        Galpon = Galpon,
        Sex = Sex,
        SectionId = SelectedSectionId,
        IsIndividual = IsIndividual,
        IsAmountOverridden = IsAmountOverridden,
        SectionTitle = AvailableTargets.FirstOrDefault(option => option.SectionId == SelectedSectionId)?.SectionTitle ?? "",
        IsQuantityOverridden = _isQuantityOverridden,
        IsKgPerUnitOverridden = _isKgPerUnitOverridden,
        Quantity = Quantity,
        KgPerUnit = KgPerUnit,
        ManualAmount = ManualAmount,
        Reason = Reason
    };

    public static AdjustmentViewModel FromDraft(AdjustmentDraft draft, ObservableCollection<DiscountTargetOption> targets)
    {
        var viewModel = new AdjustmentViewModel(draft.Type, targets)
        {
            _quantity = draft.Quantity,
            _kgPerUnit = draft.KgPerUnit,
            _isQuantityOverridden = draft.IsQuantityOverridden,
            _isKgPerUnitOverridden = draft.IsKgPerUnitOverridden,
            ManualAmount = draft.ManualAmount,
            IsAmountOverridden = draft.IsAmountOverridden ||
                ((draft.Type is "Reposición" or "Cargo" or "Desc.") && draft.ManualAmount != 0),
            Reason = draft.Reason,
            IsIndividual = draft.IsIndividual
        };
        var target = targets.FirstOrDefault(option => option.SectionId == draft.SectionId)
            ?? targets.FirstOrDefault(option => option.Galpon == draft.Galpon && option.Sex == draft.Sex);
        if (target is not null) viewModel.SelectedSectionId = target.SectionId;
        return viewModel;
    }
}

public sealed class PaymentMethodOption : ObservableModel
{
    private bool _isChecked;

    public PaymentMethodOption(string method, bool isChecked)
    {
        Method = method;
        _isChecked = isChecked;
    }

    public string Method { get; }
    public bool IsChecked { get => _isChecked; set => Set(ref _isChecked, value); }
}

public sealed class PaymentGroupViewModel : ObservableModel
{
    public PaymentGroupViewModel(IEnumerable<string> methods, WeightGroupViewModel? section)
    {
        Section = section;
        MethodOptions = new ObservableCollection<PaymentMethodOption>(methods.Select(method => new PaymentMethodOption(method, false)));
    }

    public WeightGroupViewModel? Section { get; }
    public ObservableCollection<PaymentMethodOption> MethodOptions { get; }
    public ObservableCollection<PaymentViewModel> Entries { get; } = [];
    public bool ShowScopeLabel => Section is null;
    public string ScopeLabel => Section is null ? "General" : $"{Section.GalponCode} · {Section.SectionTitle}";

    public void RefreshMethodOptions()
    {
        foreach (var option in MethodOptions)
            option.IsChecked = Entries.Any(payment => payment.Method == option.Method);
        Notify(nameof(Entries));
    }
}

public sealed class PaymentViewModel : ObservableModel
{
    public static string[] AvailableMethods { get; } = ["Efectivo", "Yape", "BCP NC", "BCP Huevos", "Caja Ica", "Otro"];

    private string _method = "Efectivo";
    private decimal _amount;
    private string _amountInput = "";
    private string _galpon = "";
    private string _sex = "";
    private bool _isIndividual;
    private Guid _sectionId;

    public PaymentViewModel(string method = "Efectivo", WeightGroupViewModel? section = null)
    {
        _method = method;
        SetScope(section);
    }

    public string Method => _method;
    public decimal Amount { get => _amount; private set => Set(ref _amount, value); }
    public string AmountInput
    {
        get => _amountInput;
        set
        {
            if (!Set(ref _amountInput, value ?? string.Empty)) return;
            var isValid = PaymentExpression.TryEvaluate(_amountInput, out var amount);
            IsAmountExpressionValid = isValid;
            AmountError = isValid ? "" : "Revisa la expresión. Ejemplo: =500+500+500";
            Amount = isValid ? amount : 0;
            RaiseChanged();
        }
    }
    public void CommitAmountExpression()
    {
        if (!IsAmountExpressionValid || string.IsNullOrWhiteSpace(AmountInput)) return;
        AmountInput = Amount.ToString("0.00", CultureInfo.CurrentCulture);
    }
    private bool _isAmountExpressionValid = true;
    private string _amountError = "";
    public bool IsAmountExpressionValid { get => _isAmountExpressionValid; private set => Set(ref _isAmountExpressionValid, value); }
    public string AmountError { get => _amountError; private set => Set(ref _amountError, value); }
    public string Galpon { get => _galpon; private set { if (Set(ref _galpon, value)) Notify(nameof(ScopeLabel)); } }
    public string Sex { get => _sex; private set { if (Set(ref _sex, value)) Notify(nameof(ScopeLabel)); } }
    public bool IsIndividual { get => _isIndividual; private set { if (Set(ref _isIndividual, value)) Notify(nameof(ScopeLabel)); } }
    public Guid SectionId { get => _sectionId; private set => Set(ref _sectionId, value); }
    public string ScopeLabel => IsIndividual ? $"{Galpon} · {Sex}" : "General";

    public void SetScope(WeightGroupViewModel? section)
    {
        IsIndividual = section is not null;
        SectionId = section?.SectionId ?? Guid.Empty;
        Galpon = section?.GalponCode ?? "";
        Sex = section?.SectionTitle ?? "";
    }

    public PaymentDraft ToDraft() => new()
    {
        Method = Method,
        Amount = Amount,
        AmountExpression = AmountInput,
        IsIndividual = IsIndividual,
        Galpon = Galpon,
        Sex = Sex,
        SectionId = SectionId
    };

    public static PaymentViewModel FromDraft(PaymentDraft draft, IEnumerable<string> methods)
    {
        var availableMethods = methods.ToList();
        var normalizedMethod = draft.Method switch
        {
            "BCP" or "NC" => "BCP NC",
            "Huevos" => "BCP Huevos",
            _ => draft.Method
        };
        if (!availableMethods.Contains(normalizedMethod, StringComparer.Ordinal)) normalizedMethod = availableMethods.FirstOrDefault() ?? "Efectivo";
        var payment = new PaymentViewModel(normalizedMethod)
        {
            _method = normalizedMethod,
            _amount = draft.Amount,
            _amountInput = draft.AmountExpression,
            _galpon = draft.Galpon,
            _sex = draft.Sex,
            _isIndividual = draft.IsIndividual,
            _sectionId = draft.SectionId
        };
        if (string.IsNullOrWhiteSpace(payment._amountInput))
            payment._amountInput = draft.Amount == 0 ? "" : draft.Amount.ToString("0.00", CultureInfo.InvariantCulture);
        if (PaymentExpression.TryEvaluate(payment._amountInput, out var parsedAmount))
            payment._amount = parsedAmount;
        else
        {
            payment._amount = 0;
            payment._isAmountExpressionValid = false;
            payment._amountError = "Revisa la expresión. Ejemplo: =500+500+500";
        }
        return payment;
    }
}

internal static class PaymentExpression
{
    public static bool TryEvaluate(string? expression, out decimal result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(expression)) return true;
        try
        {
            var parser = new Parser(expression.Trim().TrimStart('='));
            result = parser.Parse();
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
        catch (DivideByZeroException)
        {
            return false;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    private sealed class Parser(string text)
    {
        private int _position;

        public decimal Parse()
        {
            var result = ParseExpression();
            SkipWhitespace();
            if (_position != text.Length) throw new FormatException();
            return result;
        }

        private decimal ParseExpression()
        {
            var value = ParseTerm();
            while (true)
            {
                SkipWhitespace();
                if (TryRead('+')) value += ParseTerm();
                else if (TryRead('-')) value -= ParseTerm();
                else return value;
            }
        }

        private decimal ParseTerm()
        {
            var value = ParseFactor();
            while (true)
            {
                SkipWhitespace();
                if (TryRead('*')) value *= ParseFactor();
                else if (TryRead('/')) value /= ParseFactor();
                else return value;
            }
        }

        private decimal ParseFactor()
        {
            SkipWhitespace();
            if (TryRead('+')) return ParseFactor();
            if (TryRead('-')) return -ParseFactor();
            if (TryRead('('))
            {
                var value = ParseExpression();
                SkipWhitespace();
                if (!TryRead(')')) throw new FormatException();
                return value;
            }

            var start = _position;
            while (_position < text.Length && (char.IsDigit(text[_position]) || text[_position] is '.' or ',')) _position++;
            if (start == _position) throw new FormatException();
            var token = text[start.._position].Replace(',', '.');
            if (!decimal.TryParse(token, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number))
                throw new FormatException();
            return number;
        }

        private bool TryRead(char character)
        {
            if (_position >= text.Length || text[_position] != character) return false;
            _position++;
            return true;
        }

        private void SkipWhitespace()
        {
            while (_position < text.Length && char.IsWhiteSpace(text[_position])) _position++;
        }
    }
}

public sealed class GuideViewModel : ObservableModel
{
    private readonly LocalDatabase _database;
    private readonly DispatcherTimer _saveTimer;
    private Guid _id;
    private string _guideNumber = "";
    private string _customerName = "";
    private DateTime _date = DateTime.Today;
    private string _saveStatus = "Borrador local";
    private bool _isConfirmed;
    private bool _isSectionDiscountMode;
    private bool _isIndividualPaymentMode;
    private bool _pricesCopiedFromMachos;
    private bool _areWeighingTablesExpanded = true;
    private string _currentPage = "Guide";
    private string _salesSearchText = "";
    private string _customersSearchText = "";
    private bool _isCustomerSuggestionOpen;

    public GuideViewModel(LocalDatabase database)
    {
        _database = database;
        GeneralAdjustments.CollectionChanged += (_, _) =>
        {
            Notify(nameof(HasGeneralBuche));
            Notify(nameof(HasGeneralReposition));
            Notify(nameof(HasGeneralCargo));
            Notify(nameof(HasGeneralExtraDiscount));
        };
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SaveDraft();
        };

        var savedDraft = _database.LoadLatestDraft();
        _id = savedDraft?.Id ?? Guid.NewGuid();
        if (savedDraft is null)
        {
            AddGalpon(new GalponViewModel(""), save: false);
        }
        else
        {
            _guideNumber = savedDraft.GuideNumber;
            _customerName = savedDraft.CustomerName;
            _date = savedDraft.Date.ToDateTime(TimeOnly.MinValue);
            _isConfirmed = savedDraft.IsConfirmed;
            _isSectionDiscountMode = savedDraft.SectionDiscountMode;
            _isIndividualPaymentMode = savedDraft.IndividualPaymentMode;
            _pricesCopiedFromMachos = savedDraft.PricesCopiedFromMachos;
            for (var index = 0; index < savedDraft.Galpones.Count; index++)
            {
                var galpon = savedDraft.Galpones[index];
                var galponViewModel = GalponViewModel.FromDraft(galpon);
                if (!GalponViewModel.ValidCodes.Contains(galponViewModel.Name, StringComparer.Ordinal))
                    galponViewModel.Name = GalponViewModel.ValidCodes[Math.Min(index, GalponViewModel.ValidCodes.Length - 1)];
                AddGalpon(galponViewModel, save: false);
            }

            CopyInitialMachosPricesToBlankCards();

            foreach (var adjustment in savedDraft.Adjustments)
            {
                AddAdjustment(AdjustmentViewModel.FromDraft(adjustment, DiscountTargets), save: false);
            }
            if (!_isSectionDiscountMode)
            {
                foreach (var individualDiscount in Adjustments.Where(item => item.IsIndividual).ToList())
                    RemoveAdjustmentCollections(individualDiscount);
            }

            foreach (var payment in savedDraft.Payments)
            {
                AddPaymentEntry(PaymentViewModel.FromDraft(payment, PaymentMethods), save: false);
            }
        }

        RefreshCustomerSuggestions(_customerName, openSuggestions: false);
        RefreshBusinessRecords();
    }

    public ObservableCollection<GalponViewModel> Galpones { get; } = [];
    public ObservableCollection<GalponLayoutRowViewModel> GalponLayoutRows { get; } = [];
    public ObservableCollection<AdjustmentViewModel> Adjustments { get; } = [];
    public ObservableCollection<AdjustmentViewModel> GeneralAdjustments { get; } = [];
    public ObservableCollection<DiscountTargetOption> DiscountTargets { get; } = [];
    public ObservableCollection<PaymentViewModel> Payments { get; } = [];
    public PaymentGroupViewModel GeneralPaymentGroup { get; } = new(PaymentViewModel.AvailableMethods, null);
    public ObservableCollection<ConfirmedGuideSummary> ConfirmedGuides { get; } = [];
    public ObservableCollection<ConfirmedGuideSummary> FilteredGuides { get; } = [];
    public ObservableCollection<CustomerSummary> CustomerSummaries { get; } = [];
    public ObservableCollection<CustomerSummary> FilteredCustomers { get; } = [];
    public ObservableCollection<string> CustomerNameSuggestions { get; } = [];
    public string CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (!Set(ref _currentPage, value)) return;
            Notify(nameof(IsGuidePage));
            Notify(nameof(IsSalesPage));
            Notify(nameof(IsAnalysisPage));
            Notify(nameof(IsCustomersPage));
            Notify(nameof(IsSettingsPage));
        }
    }
    public bool IsGuidePage => CurrentPage == "Guide";
    public bool IsSalesPage => CurrentPage == "Sales";
    public bool IsAnalysisPage => CurrentPage == "Analysis";
    public bool IsCustomersPage => CurrentPage == "Customers";
    public bool IsSettingsPage => CurrentPage == "Settings";
    public string SalesSearchText
    {
        get => _salesSearchText;
        set
        {
            if (!Set(ref _salesSearchText, value)) return;
            ApplySalesFilter();
        }
    }
    public string CustomersSearchText
    {
        get => _customersSearchText;
        set
        {
            if (!Set(ref _customersSearchText, value)) return;
            ApplyCustomerFilter();
        }
    }
    public int ConfirmedGuideCount => ConfirmedGuides.Count;
    public int CustomerCount => CustomerSummaries.Count;
    public decimal ConfirmedSalesTotal => ConfirmedGuides.Sum(item => item.SaleTotal);
    public decimal ConfirmedWeightTotal => ConfirmedGuides.Sum(item => item.TotalNetKg);
    public int ConfirmedBirdTotal => ConfirmedGuides.Sum(item => item.TotalBirds);
    public decimal OutstandingBalanceTotal => ConfirmedGuides.Sum(item => item.Balance);
    public bool IsSalesEmpty => FilteredGuides.Count == 0;
    public bool IsCustomersEmpty => FilteredCustomers.Count == 0;
    public string SalesEmptyMessage => ConfirmedGuides.Count == 0
        ? "Todavía no hay guías confirmadas"
        : "No hay guías que coincidan con la búsqueda";
    public string SalesEmptyDescription => ConfirmedGuides.Count == 0
        ? "Cuando confirmes una guía, aparecerá aquí con su venta, peso y saldo."
        : "Prueba con otro número de guía, cliente o fecha.";
    public string CustomersEmptyMessage => CustomerSummaries.Count == 0
        ? "Aún no hay clientes registrados"
        : "No hay clientes que coincidan con la búsqueda";
    public string CustomersEmptyDescription => CustomerSummaries.Count == 0
        ? "Los clientes aparecen aquí al confirmar sus guías."
        : "Prueba con otro nombre de cliente.";
    public string[] CustomerNames { get; } =
    [
        "Astorga", "Benito", "Billy", "Chayo", "Miguel Chiara", "David Gutierrez", "Dink7",
        "Elvira", "Emilio", "Gavilán", "Jhon Lopez", "José Luis Cuadros",
        "Juan Acuña (Coracora)", "Juan Carlos Acuña (Nazca)", "Kevin", "Maicol Ríos",
        "Marcelino Yapuchura", "María García", "Miguel Ríos", "Nicolás Castro", "Ober",
        "Orlando García", "Robert Carbajal", "Romell", "Aldo", "Granjas Amazónicas"
    ];
    public string[] PaymentMethods => PaymentViewModel.AvailableMethods;
    public string[] Sexes { get; } = ["Machos", "Hembras", "Mixto"];
    public string GuideNumber { get => _guideNumber == "0" ? "" : _guideNumber; set { if (Set(ref _guideNumber, value)) MarkDirty(); } }
    public string CustomerName
    {
        get => _customerName;
        set
        {
            if (!Set(ref _customerName, value)) return;
            MarkDirty();
            RefreshCustomerSuggestions(value, openSuggestions: true);
        }
    }
    public bool IsCustomerSuggestionOpen
    {
        get => _isCustomerSuggestionOpen;
        set => Set(ref _isCustomerSuggestionOpen, value);
    }
    public DateTime Date { get => _date; set { if (Set(ref _date, value)) MarkDirty(); } }
    public string SaveStatus { get => _saveStatus; private set => Set(ref _saveStatus, value); }
    public bool IsConfirmed { get => _isConfirmed; private set => Set(ref _isConfirmed, value); }
    public string WeighingTablesToggleText => _areWeighingTablesExpanded ? "Ocultar pesadas" : "Mostrar pesadas";
    public string WeighingTablesToggleToolTip => _areWeighingTablesExpanded ? "Ocultar todas las tablas de pesadas" : "Mostrar todas las tablas de pesadas";
    public bool ToggleWeighingTables()
    {
        _areWeighingTablesExpanded = !_areWeighingTablesExpanded;
        foreach (var section in Galpones.SelectMany(galpon => galpon.SectionCards))
            section.SetWeighingsExpanded(_areWeighingTablesExpanded);
        Notify(nameof(WeighingTablesToggleText));
        Notify(nameof(WeighingTablesToggleToolTip));
        return _areWeighingTablesExpanded;
    }
    public bool IsSectionDiscountMode
    {
        get => _isSectionDiscountMode;
        set
        {
            if (!Set(ref _isSectionDiscountMode, value)) return;
            var discountsToRemove = Adjustments
                .Where(item => item.IsIndividual != value)
                .ToList();
            foreach (var discount in discountsToRemove)
                RemoveAdjustmentCollections(discount);
            RefreshTotals();
            Notify(nameof(IsGeneralDiscountMode));
            Notify(nameof(DiscountButtonText));
            MarkDirty();
        }
    }
    public bool IsGeneralDiscountMode => !IsSectionDiscountMode;
    public string DiscountButtonText => IsSectionDiscountMode ? "General" : "Independiente";
    public bool IsIndividualPaymentMode
    {
        get => _isIndividualPaymentMode;
        set
        {
            if (!Set(ref _isIndividualPaymentMode, value)) return;
            foreach (var payment in Payments.Where(item => item.IsIndividual != value).ToList())
                RemovePaymentCollections(payment);
            Notify(nameof(IsGeneralPaymentMode));
            Notify(nameof(PaymentScopeButtonText));
            MarkDirty();
        }
    }
    public bool IsGeneralPaymentMode => !IsIndividualPaymentMode;
    public string PaymentScopeButtonText => IsIndividualPaymentMode ? "General" : "Independiente";
    public bool HasGeneralBuche => GeneralAdjustments.Any(item => item.Type == "Buche");
    public bool HasGeneralReposition => GeneralAdjustments.Any(item => item.Type == "Reposición");
    public bool HasGeneralCargo => GeneralAdjustments.Any(item => item.Type == "Cargo");
    public bool HasGeneralExtraDiscount => GeneralAdjustments.Any(item => item.Type == "Desc.");
    public bool IsEditable => true;
    public decimal SaleTotal => GuideCalculator.SaleTotal(ToDraft());
    public decimal AdjustmentTotal => GuideCalculator.AdjustmentTotal(ToDraft());
    public decimal ChargeTotal => GuideCalculator.ChargesTotal(ToDraft());
    public decimal PaymentTotal => GuideCalculator.PaymentsTotal(ToDraft());
    public decimal Balance => GuideCalculator.Balance(ToDraft());
    public decimal TotalNet => GuideCalculator.TotalNet(ToDraft());
    public int TotalBirds => GuideCalculator.TotalBirds(ToDraft());
    public decimal GeneralAverage => GuideCalculator.GeneralAverage(ToDraft());

    internal WeightGroupViewModel? FindSection(Guid sectionId) =>
        Galpones.SelectMany(galpon => galpon.SectionCards)
            .FirstOrDefault(section => section.SectionId == sectionId);

    private void HandleSectionPriceChanged(WeightGroupViewModel section)
    {
        if (_pricesCopiedFromMachos || section.Sex != "Machos" || section.PricePerKg <= 0) return;
        CopyMachosPriceToBlankCards(section.PricePerKg);
    }

    private void CopyInitialMachosPricesToBlankCards()
    {
        if (_pricesCopiedFromMachos || IsConfirmed) return;
        var firstMachosPrice = Galpones.SelectMany(galpon => galpon.MachoSections)
            .Select(section => section.PricePerKg).FirstOrDefault(price => price > 0);
        if (firstMachosPrice > 0) CopyMachosPriceToBlankCards(firstMachosPrice);
    }

    private void CopyMachosPriceToBlankCards(decimal pricePerKg)
    {
        _pricesCopiedFromMachos = true;
        foreach (var section in Galpones.SelectMany(galpon => galpon.SectionCards))
            if (section.PricePerKg == 0) section.PricePerKg = pricePerKg;
        MarkDirty();
    }

    public void AddGalpon()
    {
        var nextCode = NextAvailableGalponCode(null) ?? GalponViewModel.ValidCodes[^1];
        AddGalpon(new GalponViewModel(nextCode), save: true);
    }

    public void CommitGalponNameInput(GalponViewModel galpon)
    {
        var code = (galpon.NameInput ?? string.Empty).Trim().ToUpperInvariant();
        if (!GalponViewModel.ValidCodes.Contains(code, StringComparer.Ordinal))
        {
            galpon.CommitNameInput();
            return;
        }

        if (Galpones.Any(item => !ReferenceEquals(item, galpon) && item.Name == code))
            code = NextAvailableGalponCode(galpon) ?? galpon.Name;

        galpon.SetNameWithoutCommit(code);
    }

    private string? NextAvailableGalponCode(GalponViewModel? excluding)
    {
        var usedCodes = Galpones
            .Where(item => !ReferenceEquals(item, excluding))
            .Select(item => item.Name)
            .ToHashSet(StringComparer.Ordinal);
        return GalponViewModel.ValidCodes.FirstOrDefault(code => !usedCodes.Contains(code));
    }

    public void RemoveGalpon(GalponViewModel galpon)
    {
        if (Galpones.Count <= 1 || !Galpones.Contains(galpon)) return;
        foreach (var section in galpon.SectionCards.ToList())
        {
            foreach (var adjustment in Adjustments.Where(item => item.IsIndividual && item.SectionId == section.SectionId).ToList())
                RemoveAdjustmentCollections(adjustment);
            foreach (var payment in section.SectionPayments.ToList())
                RemovePaymentCollections(payment);
        }
        if (!Galpones.Remove(galpon)) return;
        RefreshGalponLayoutRows();
        RefreshGalponDeleteState();
        RefreshTotals();
        MarkDirty();
    }

    public void RemoveSection(WeightGroupViewModel section)
    {
        var galpon = Galpones.FirstOrDefault(item =>
            item.SectionCards.Contains(section));
        if (galpon is null || !section.CanRemove) return;

        foreach (var adjustment in Adjustments
                     .Where(item => item.IsIndividual && item.SectionId == section.SectionId)
                     .ToList())
            RemoveAdjustmentCollections(adjustment);

        foreach (var payment in section.SectionPayments.ToList())
            RemovePaymentCollections(payment);

        if (!galpon.RemoveSection(section)) return;
        RefreshTotals();
        MarkDirty();
    }

    public void AddAdjustment(string type)
    {
        var adjustment = new AdjustmentViewModel(type, DiscountTargets);
        AddAdjustment(adjustment, save: true);
    }

    public void AddAdjustment(string type, WeightGroupViewModel section)
    {
        var adjustment = new AdjustmentViewModel(type, DiscountTargets)
        {
            SelectedSectionId = section.SectionId,
            IsIndividual = true
        };
        AddAdjustment(adjustment, save: true);
    }

    public void SetSectionAdjustment(string type, WeightGroupViewModel section, bool isChecked)
    {
        var matchingAdjustments = Adjustments
            .Where(item => item.IsIndividual && item.SectionId == section.SectionId && item.Type == type)
            .ToList();

        if (isChecked)
        {
            if (matchingAdjustments.Count == 0)
            {
                AddAdjustment(type, section);
                return;
            }

            matchingAdjustments = matchingAdjustments.Skip(1).ToList();
            if (matchingAdjustments.Count == 0) return;
        }
        else if (matchingAdjustments.Count == 0)
        {
            return;
        }

        foreach (var adjustment in matchingAdjustments)
            RemoveAdjustmentCollections(adjustment);

        RefreshTotals();
        MarkDirty();
    }

    public void SetGeneralAdjustment(string type, bool isChecked)
    {
        var matchingAdjustments = GeneralAdjustments
            .Where(item => item.Type == type)
            .ToList();

        if (isChecked)
        {
            if (matchingAdjustments.Count == 0)
            {
                AddAdjustment(type);
                return;
            }

            matchingAdjustments = matchingAdjustments.Skip(1).ToList();
            if (matchingAdjustments.Count == 0) return;
        }
        else if (matchingAdjustments.Count == 0)
        {
            return;
        }

        foreach (var adjustment in matchingAdjustments)
            RemoveAdjustmentCollections(adjustment);

        RefreshTotals();
        MarkDirty();
    }

    public void RemoveAdjustment(AdjustmentViewModel adjustment)
    {
        if (!Adjustments.Remove(adjustment)) return;
        RemoveAdjustmentCollections(adjustment);
        RefreshTotals();
        MarkDirty();
    }

    private void RemoveAdjustmentCollections(AdjustmentViewModel adjustment)
    {
        Adjustments.Remove(adjustment);
        GeneralAdjustments.Remove(adjustment);
        foreach (var section in Galpones.SelectMany(galpon => galpon.SectionCards))
            section.SectionDiscounts.Remove(adjustment);
    }

    public void SetPaymentMethod(PaymentGroupViewModel group, string method, bool isChecked)
    {
        if (!PaymentMethods.Contains(method, StringComparer.Ordinal)) return;
        var current = group.Entries.FirstOrDefault(payment => payment.Method == method);
        if (isChecked && current is null)
        {
            AddPaymentEntry(new PaymentViewModel(method, group.Section), save: true);
            return;
        }
        if (!isChecked && current is not null)
        {
            RemovePaymentCollections(current);
            MarkDirty();
        }
        group.RefreshMethodOptions();
    }

    private void AddPaymentEntry(PaymentViewModel payment, bool save)
    {
        PaymentGroupViewModel? group;
        if (payment.IsIndividual)
        {
            var section = FindSection(payment.SectionId);
            if (section is null) return;
            payment.SetScope(section);
            group = section.PaymentGroup;
        }
        else
        {
            payment.SetScope(null);
            group = GeneralPaymentGroup;
        }

        var duplicate = group.Entries.FirstOrDefault(entry => entry.Method == payment.Method);
        if (duplicate is not null)
        {
            duplicate.AmountInput = (duplicate.Amount + payment.Amount).ToString("0.00", CultureInfo.InvariantCulture);
            group.RefreshMethodOptions();
            if (save) MarkDirty();
            return;
        }

        payment.Changed += (_, _) => MarkDirty();
        Payments.Add(payment);
        group.Entries.Add(payment);
        group.RefreshMethodOptions();
        if (save) MarkDirty();
    }

    private void RemovePaymentCollections(PaymentViewModel payment)
    {
        Payments.Remove(payment);
        var group = payment.IsIndividual ? FindSection(payment.SectionId)?.PaymentGroup : GeneralPaymentGroup;
        group?.Entries.Remove(payment);
        group?.RefreshMethodOptions();
    }

    public bool Confirm()
    {
        if (string.IsNullOrWhiteSpace(GuideNumber) || string.IsNullOrWhiteSpace(CustomerName))
        {
            SaveStatus = "Completa el número de guía y el cliente.";
            return false;
        }

        var wasConfirmed = IsConfirmed;
        IsConfirmed = true;
        if (SaveDraft()) return true;

        if (!wasConfirmed) IsConfirmed = false;
        return false;
    }

    public bool StartNewGuide()
    {
        _saveTimer.Stop();
        if (IsConfirmed && !SaveDraft()) return false;

        ResetGuideState();
        CurrentPage = "Guide";
        return SaveDraft();
    }

    public bool EditConfirmedGuide(Guid id)
    {
        _saveTimer.Stop();
        if (!SaveDraft()) return false;

        var guide = _database.LoadConfirmedGuide(id);
        if (guide is null)
        {
            SaveStatus = "La guía seleccionada ya no está disponible.";
            return false;
        }

        _id = guide.Id;
        _guideNumber = guide.GuideNumber;
        _customerName = guide.CustomerName;
        _date = guide.Date.ToDateTime(TimeOnly.MinValue);
        _isConfirmed = true;
        _isSectionDiscountMode = guide.SectionDiscountMode;
        _isIndividualPaymentMode = guide.IndividualPaymentMode;
        _pricesCopiedFromMachos = guide.PricesCopiedFromMachos;

        Adjustments.Clear();
        GeneralAdjustments.Clear();
        Payments.Clear();
        GeneralPaymentGroup.Entries.Clear();
        GeneralPaymentGroup.RefreshMethodOptions();
        Galpones.Clear();
        DiscountTargets.Clear();

        for (var index = 0; index < guide.Galpones.Count; index++)
        {
            var galpon = GalponViewModel.FromDraft(guide.Galpones[index]);
            if (!GalponViewModel.ValidCodes.Contains(galpon.Name, StringComparer.Ordinal))
                galpon.Name = GalponViewModel.ValidCodes[Math.Min(index, GalponViewModel.ValidCodes.Length - 1)];
            AddGalpon(galpon, save: false);
        }

        foreach (var adjustment in guide.Adjustments)
            AddAdjustment(AdjustmentViewModel.FromDraft(adjustment, DiscountTargets), save: false);
        if (!_isSectionDiscountMode)
        {
            foreach (var individualDiscount in Adjustments.Where(item => item.IsIndividual).ToList())
                RemoveAdjustmentCollections(individualDiscount);
        }

        foreach (var payment in guide.Payments)
            AddPaymentEntry(PaymentViewModel.FromDraft(payment, PaymentMethods), save: false);

        Notify(nameof(GuideNumber));
        Notify(nameof(CustomerName));
        RefreshCustomerSuggestions(_customerName, openSuggestions: false);
        Notify(nameof(Date));
        Notify(nameof(IsConfirmed));
        Notify(nameof(IsSectionDiscountMode));
        Notify(nameof(IsGeneralDiscountMode));
        Notify(nameof(DiscountButtonText));
        Notify(nameof(IsIndividualPaymentMode));
        Notify(nameof(IsGeneralPaymentMode));
        Notify(nameof(PaymentScopeButtonText));
        RefreshTotals();
        SaveStatus = "Guía confirmada · guardada en esta PC";
        CurrentPage = "Guide";
        return true;
    }

    public bool DeleteConfirmedGuide(Guid id)
    {
        _saveTimer.Stop();
        if (!_database.DeleteConfirmedGuide(id)) return false;

        if (_id == id)
        {
            ResetGuideState();
            SaveDraft();
        }

        RefreshBusinessRecords();
        return true;
    }

    private void ResetGuideState()
    {
        _id = Guid.NewGuid();

        _guideNumber = "";
        _customerName = "";
        _date = DateTime.Today;
        _isConfirmed = false;
        _isSectionDiscountMode = false;
        _isIndividualPaymentMode = false;
        _pricesCopiedFromMachos = false;

        Adjustments.Clear();
        GeneralAdjustments.Clear();
        Payments.Clear();
        GeneralPaymentGroup.Entries.Clear();
        GeneralPaymentGroup.RefreshMethodOptions();
        Galpones.Clear();
        DiscountTargets.Clear();

        Notify(nameof(GuideNumber));
        Notify(nameof(CustomerName));
        RefreshCustomerSuggestions(_customerName, openSuggestions: false);
        Notify(nameof(Date));
        Notify(nameof(IsConfirmed));
        Notify(nameof(IsSectionDiscountMode));
        Notify(nameof(IsGeneralDiscountMode));
        Notify(nameof(DiscountButtonText));
        Notify(nameof(IsIndividualPaymentMode));
        Notify(nameof(IsGeneralPaymentMode));
        Notify(nameof(PaymentScopeButtonText));

        AddGalpon(new GalponViewModel(""), save: false);
        RefreshTotals();
    }

    public bool FlushSave()
    {
        _saveTimer.Stop();
        return SaveDraft();
    }

    public void NavigateTo(string page)
    {
        if (page is "Guide" or "Sales" or "Analysis" or "Customers" or "Settings") CurrentPage = page;
    }

    public void RefreshBusinessRecords()
    {
        var guides = _database.LoadConfirmedGuides()
            .Where(guide => guide.IsConfirmed)
            .OrderByDescending(guide => guide.Date)
            .ThenByDescending(guide => guide.GuideNumber, StringComparer.Ordinal)
            .Select(guide => new ConfirmedGuideSummary(guide))
            .ToList();

        ConfirmedGuides.Clear();
        foreach (var guide in guides) ConfirmedGuides.Add(guide);

        var customers = guides
            .Where(guide => !string.IsNullOrWhiteSpace(guide.CustomerName))
            .GroupBy(guide => guide.CustomerName.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(group => new CustomerSummary(group.Key, group.ToList()))
            .OrderByDescending(customer => customer.TotalSales)
            .ThenBy(customer => customer.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        CustomerSummaries.Clear();
        foreach (var customer in customers) CustomerSummaries.Add(customer);

        Notify(nameof(ConfirmedGuideCount));
        Notify(nameof(CustomerCount));
        Notify(nameof(ConfirmedSalesTotal));
        Notify(nameof(ConfirmedWeightTotal));
        Notify(nameof(ConfirmedBirdTotal));
        Notify(nameof(OutstandingBalanceTotal));
        Notify(nameof(SalesEmptyMessage));
        Notify(nameof(CustomersEmptyMessage));
        Notify(nameof(SalesEmptyDescription));
        Notify(nameof(CustomersEmptyDescription));
        ApplySalesFilter();
        ApplyCustomerFilter();
    }

    private void ApplySalesFilter()
    {
        var query = SalesSearchText.Trim();
        var matchingGuides = ConfirmedGuides.Where(guide =>
            query.Length == 0 ||
            guide.GuideNumber.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
            CustomerNameMatches(guide.CustomerName, query) ||
            guide.Date.ToString("dd/MM/yyyy").Contains(query, StringComparison.OrdinalIgnoreCase));

        FilteredGuides.Clear();
        foreach (var guide in matchingGuides) FilteredGuides.Add(guide);
        Notify(nameof(IsSalesEmpty));
        Notify(nameof(SalesEmptyMessage));
        Notify(nameof(SalesEmptyDescription));
    }

    private void ApplyCustomerFilter()
    {
        var query = CustomersSearchText.Trim();
        var matchingCustomers = CustomerSummaries.Where(customer =>
            query.Length == 0 || CustomerNameMatches(customer.Name, query));

        FilteredCustomers.Clear();
        foreach (var customer in matchingCustomers) FilteredCustomers.Add(customer);
        Notify(nameof(IsCustomersEmpty));
        Notify(nameof(CustomersEmptyMessage));
        Notify(nameof(CustomersEmptyDescription));
    }

    private void RefreshCustomerSuggestions(string query, bool openSuggestions)
    {
        var isKnownFullName = CustomerNames.Any(name =>
            string.Equals(NormalizeCustomerText(name), NormalizeCustomerText(query), StringComparison.Ordinal));
        var matchingNames = string.IsNullOrWhiteSpace(query) || isKnownFullName
            ? CustomerNames.ToList()
            : CustomerNames.Where(name => CustomerNameMatches(name, query)).ToList();

        CustomerNameSuggestions.Clear();
        foreach (var name in matchingNames)
            CustomerNameSuggestions.Add(name);

        IsCustomerSuggestionOpen = openSuggestions &&
            !string.IsNullOrWhiteSpace(query) &&
            !isKnownFullName &&
            matchingNames.Count > 0;
    }

    private static bool CustomerNameMatches(string? customerName, string? query)
    {
        var queryTerms = NormalizeCustomerText(query)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (queryTerms.Length == 0) return true;

        var nameTerms = NormalizeCustomerText(customerName)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return queryTerms.All(queryTerm => nameTerms.Any(nameTerm =>
            nameTerm.Contains(queryTerm, StringComparison.Ordinal)));
    }

    private static string NormalizeCustomerText(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var normalized = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark)
                continue;

            normalized.Append(char.ToLowerInvariant(character));
        }

        return normalized.ToString().Normalize(NormalizationForm.FormC);
    }

    private void AddGalpon(GalponViewModel galpon, bool save)
    {
        var hadDuplicateCode = GalponViewModel.ValidCodes.Contains(galpon.Name, StringComparer.Ordinal)
            && Galpones.Any(item => item.Name == galpon.Name);
        if (hadDuplicateCode && NextAvailableGalponCode(null) is { } availableCode)
            galpon.SetNameWithoutCommit(availableCode);

        galpon.Changed += (_, _) => MarkDirty();
        galpon.PriceChanged += HandleSectionPriceChanged;
        galpon.SectionLayoutChanged += () =>
        {
            foreach (var section in galpon.SectionCards)
                section.SetWeighingsExpanded(_areWeighingTablesExpanded);
            RefreshGalponLayoutRows();
        };
        galpon.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(GalponViewModel.Name)) RefreshDiscountTargets();
        };
        galpon.MachoSections.CollectionChanged += (_, _) => RefreshDiscountTargets();
        galpon.HembraSections.CollectionChanged += (_, _) => RefreshDiscountTargets();
        galpon.MixtoSections.CollectionChanged += (_, _) => RefreshDiscountTargets();
        Galpones.Add(galpon);
        RefreshGalponLayoutRows();
        RefreshDiscountTargets();
        RefreshGalponDeleteState();
        if (save || hadDuplicateCode) MarkDirty();
        RefreshTotals();
    }

    private void RefreshGalponLayoutRows()
    {
        GalponLayoutRows.Clear();
        GalponViewModel? pendingSingle = null;

        foreach (var galpon in Galpones)
        {
            var sectionCount = galpon.MachoSections.Count + galpon.HembraSections.Count + galpon.MixtoSections.Count;
            if (sectionCount == 1)
            {
                if (pendingSingle is null)
                {
                    pendingSingle = galpon;
                }
                else
                {
                    GalponLayoutRows.Add(new GalponLayoutRowViewModel(pendingSingle, galpon));
                    pendingSingle = null;
                }

                continue;
            }

            if (pendingSingle is not null)
            {
                GalponLayoutRows.Add(new GalponLayoutRowViewModel(pendingSingle));
                pendingSingle = null;
            }

            GalponLayoutRows.Add(new GalponLayoutRowViewModel(galpon));
        }

        if (pendingSingle is not null)
            GalponLayoutRows.Add(new GalponLayoutRowViewModel(pendingSingle));
    }

    private void RefreshDiscountTargets()
    {
        DiscountTargets.Clear();
        foreach (var galpon in Galpones)
        {
            foreach (var section in galpon.SectionCards)
                DiscountTargets.Add(new DiscountTargetOption(section.SectionId, galpon.Name, section.Sex, section.SectionTitle));
        }
        foreach (var payment in Payments.Where(item => item.IsIndividual))
        {
            var section = FindSection(payment.SectionId);
            if (section is not null) payment.SetScope(section);
        }
        Notify(nameof(DiscountTargets));
    }

    private void RefreshGalponDeleteState()
    {
        for (var index = 0; index < Galpones.Count; index++)
        {
            Galpones[index].CanRemove = index > 0;
        }
    }

    private void AddAdjustment(AdjustmentViewModel adjustment, bool save)
    {
        adjustment.Changed += (_, _) => { RefreshTotals(); MarkDirty(); };
        Adjustments.Add(adjustment);
        if (adjustment.IsIndividual)
        {
            var section = Galpones.SelectMany(galpon => galpon.SectionCards)
                .FirstOrDefault(item => item.SectionId == adjustment.SectionId);
            section?.SectionDiscounts.Add(adjustment);
        }
        else
        {
            GeneralAdjustments.Add(adjustment);
        }
        if (save) MarkDirty();
        RefreshTotals();
    }

    private void MarkDirty()
    {
        SaveStatus = IsConfirmed ? "Guardando cambios locales…" : "Guardando borrador local…";
        _saveTimer.Stop();
        _saveTimer.Start();
        RefreshTotals();
    }

    private void RefreshTotals()
    {
        foreach (var adjustment in Adjustments)
        {
            adjustment.RefreshAutomaticInputs(this);
        }

        var guide = ToDraft();
        foreach (var adjustment in Adjustments)
            adjustment.RefreshCalculatedAmount(guide);

        var sections = Galpones.SelectMany(galpon => galpon.SectionCards).ToList();
        foreach (var section in sections)
            section.RefreshSaleAmount(guide);

        var positiveSectionSales = sections.Sum(section => Math.Max(0, section.SaleAmount));
        var generalPaymentTotal = GeneralPaymentGroup.Entries.Sum(payment => payment.Amount);
        foreach (var section in sections)
        {
            var paymentShare = positiveSectionSales <= 0
                ? 0
                : generalPaymentTotal * Math.Max(0, section.SaleAmount) / positiveSectionSales;
            section.RefreshPaymentSummary(paymentShare);
        }

        Notify(nameof(SaleTotal));
        Notify(nameof(AdjustmentTotal));
        Notify(nameof(ChargeTotal));
        Notify(nameof(PaymentTotal));
        Notify(nameof(Balance));
        Notify(nameof(TotalNet));
        Notify(nameof(TotalBirds));
    }

    private bool SaveDraft()
    {
        try
        {
            _database.SaveDraft(ToDraft());
            SaveStatus = IsConfirmed ? "Guía confirmada · guardada en esta PC" : "Borrador guardado en esta PC";
            if (IsConfirmed) RefreshBusinessRecords();
            return true;
        }
        catch (Microsoft.Data.Sqlite.SqliteException exception) when (exception.SqliteErrorCode == 19)
        {
            SaveStatus = "Ese número de guía ya existe.";
            return false;
        }
        catch (Microsoft.Data.Sqlite.SqliteException)
        {
            SaveStatus = "No se pudo guardar en esta PC. Intenta de nuevo.";
            return false;
        }
        catch (IOException)
        {
            SaveStatus = "No se pudo guardar. Revisa el espacio disponible.";
            return false;
        }
    }

    internal GuideDraft ToDraft() => new()
    {
        Id = _id,
        GuideNumber = GuideNumber,
        CustomerName = CustomerName,
        Date = DateOnly.FromDateTime(Date),
        Galpones = Galpones.Select(item => item.ToDraft()).ToList(),
        Adjustments = Adjustments.Select(item => item.ToDraft()).ToList(),
        Payments = Payments.Select(item => item.ToDraft()).ToList(),
        SectionDiscountMode = IsSectionDiscountMode,
        IndividualPaymentMode = IsIndividualPaymentMode,
        PricesCopiedFromMachos = _pricesCopiedFromMachos,
        IsConfirmed = IsConfirmed
    };
}

public sealed class ConfirmedGuideSummary
{
    public ConfirmedGuideSummary(GuideDraft guide)
    {
        Id = guide.Id;
        GuideNumber = string.IsNullOrWhiteSpace(guide.GuideNumber) ? "Sin número" : guide.GuideNumber;
        CustomerName = string.IsNullOrWhiteSpace(guide.CustomerName) ? "Cliente sin nombre" : guide.CustomerName.Trim();
        Date = guide.Date.ToDateTime(TimeOnly.MinValue);
        TotalNetKg = GuideCalculator.TotalNet(guide);
        TotalBirds = GuideCalculator.TotalBirds(guide);
        SaleTotal = GuideCalculator.SaleTotal(guide);
        DiscountTotal = GuideCalculator.AdjustmentTotal(guide);
        PaymentTotal = GuideCalculator.PaymentsTotal(guide);
        Balance = GuideCalculator.Balance(guide);
    }

    public Guid Id { get; }
    public string GuideNumber { get; }
    public string CustomerName { get; }
    public DateTime Date { get; }
    public decimal TotalNetKg { get; }
    public int TotalBirds { get; }
    public decimal SaleTotal { get; }
    public decimal DiscountTotal { get; }
    public decimal PaymentTotal { get; }
    public decimal Balance { get; }
}

public sealed class CustomerSummary
{
    public CustomerSummary(string name, IReadOnlyList<ConfirmedGuideSummary> guides)
    {
        Name = name;
        GuideCount = guides.Count;
        LastGuideDate = guides.Max(guide => guide.Date);
        TotalSales = guides.Sum(guide => guide.SaleTotal);
        TotalWeightKg = guides.Sum(guide => guide.TotalNetKg);
        TotalBirds = guides.Sum(guide => guide.TotalBirds);
        Balance = guides.Sum(guide => guide.Balance);
    }

    public string Name { get; }
    public int GuideCount { get; }
    public DateTime LastGuideDate { get; }
    public decimal TotalSales { get; }
    public decimal TotalWeightKg { get; }
    public int TotalBirds { get; }
    public decimal Balance { get; }
}
