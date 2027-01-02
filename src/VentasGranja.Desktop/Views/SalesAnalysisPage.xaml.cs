using System.Windows.Controls;
using System.Windows;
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

    private void CampaignScope_Checked(object sender, RoutedEventArgs e)
    {
        if (_viewModel is null) return;

        var campaigns = _viewModel.GetCampaignOptions();
        var background = Window.GetWindow(this)?.Resources["AppBackgroundBrush"] as System.Windows.Media.SolidColorBrush;
        var isDarkMode = background is not null && background.Color.R < 80;
        var dialog = new CampaignPickerWindow(campaigns, isDarkMode)
        {
            Owner = Window.GetWindow(this)
        };

        if (dialog.ShowDialog() == true && dialog.SelectedCampaign is { } campaign)
            _viewModel.SelectCampaign(campaign);
        else
            _viewModel.AutoPeriodToGalpon = false;
    }
}
