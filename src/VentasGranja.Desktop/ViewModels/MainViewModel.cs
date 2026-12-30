using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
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
            var tareForFiveBaskets = _group.TareTotal * 5m / _group.TotalBaskets;
            return (_group.Tandas[_index].GrossKg - tareForFiveBaskets) / (_group.BirdsPerBasket * 5m);
        }
    }

    public void Refresh()
    {
        Notify(nameof(TareKg));
        Notify(nameof(GrossKg));
        Notify(nameof(Prom));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Notify(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class WeightGroupViewModel : ObservableModel
{
    private decimal _pricePerKg;
    private int _totalBaskets;
    private int _birdsPerBasket = 8;
    private bool _isEnsuringRows;
    private bool _isLoadingRows;

    public WeightGroupViewModel(string sex, decimal pricePerKg = 0, int sectionNumber = 1)
    {
        Sex = sex;
        SectionTitle = sectionNumber == 1 ? sex : $"{sex} {sectionNumber}";
        CanRemove = sectionNumber > 1;
        _pricePerKg = pricePerKg;
        Taras.CollectionChanged += (_, _) => { if (!_isEnsuringRows && !_isLoadingRows) Refresh(); };
        Tandas.CollectionChanged += (_, _) => { if (!_isEnsuringRows && !_isLoadingRows) Refresh(); };
    }

    public string Sex { get; }
    public string SectionTitle { get; private set; }
    public bool CanRemove { get; private set; }
    public Guid SectionId { get; private set; } = Guid.NewGuid();
    public ObservableCollection<TareRowViewModel> Taras { get; } = [];
    public ObservableCollection<GrossBatchViewModel> Tandas { get; } = [];
    public ObservableCollection<WeighingRowViewModel> Weighings { get; } = [];
    public ObservableCollection<AdjustmentViewModel> SectionDiscounts { get; } = [];
    public decimal PricePerKg { get => _pricePerKg; set { if (Set(ref _pricePerKg, value)) Refresh(); } }
    public int TotalBaskets { get => _totalBaskets; set { if (Set(ref _totalBaskets, Math.Max(0, value))) Refresh(); } }
    public int BirdsPerBasket { get => _birdsPerBasket; set { if (Set(ref _birdsPerBasket, value)) Refresh(); } }
    public decimal GrossTotal => Tandas.Sum(item => item.GrossKg);
    public decimal TareTotal => Taras.Sum(item => item.WeightKg);
    public decimal NetWeight => GuideCalculator.NetWeight(ToDraft());
    public decimal SaleAmount => GuideCalculator.LotSaleAmount(ToDraft());
    public int BirdTotal => Taras.Sum(item => item.Birds);

    internal void SetSectionNumber(int sectionNumber)
    {
        var title = sectionNumber == 1 ? Sex : $"{Sex} {sectionNumber}";
        if (SectionTitle != title)
        {
            SectionTitle = title;
            Notify(nameof(SectionTitle));
        }

        var canRemove = sectionNumber > 1;
        if (CanRemove != canRemove)
        {
            CanRemove = canRemove;
            Notify(nameof(CanRemove));
        }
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
        Notify(nameof(TotalBaskets));
        foreach (var row in Weighings) row.Refresh();
        RaiseChanged();
    }

    public void Load(SexWeightDraft draft)
    {
        SectionId = draft.SectionId == Guid.Empty ? Guid.NewGuid() : draft.SectionId;
        _pricePerKg = draft.PricePerKg;
        _totalBaskets = draft.TotalBaskets > 0 ? draft.TotalBaskets : draft.Tandas.Sum(row => row.BasketCount);
        _birdsPerBasket = draft.BirdsPerBasket > 0 ? draft.BirdsPerBasket : 8;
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

