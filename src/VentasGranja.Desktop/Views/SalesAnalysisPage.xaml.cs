using System.Windows.Controls;
using VentasGranja.Desktop.Persistence;
using VentasGranja.Desktop.ViewModels;

namespace VentasGranja.Desktop.Views;

public partial class SalesAnalysisPage : UserControl
{
    private SalesAnalysisViewModel? _viewModel;

    public SalesAnalysisPage() => InitializeComponent();

    public void Initialize(LocalDatabase database)
    {
        _viewModel = new SalesAnalysisViewModel(database);
        DataContext = _viewModel;
    }

    public void Refresh() => _viewModel?.Refresh();
}
