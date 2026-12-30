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

