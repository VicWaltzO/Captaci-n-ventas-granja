using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VentasGranja.Desktop.ViewModels;

namespace VentasGranja.Desktop.Views;

public partial class CampaignPickerWindow : Window
{
    public CampaignPickerWindow(IReadOnlyList<AnalysisCampaignOption> campaigns, bool isDarkMode)
    {
        InitializeComponent();
        SetTheme(isDarkMode);
        CampaignList.ItemsSource = campaigns;
        GalponCaption.Text = campaigns.Count > 0
            ? $"Galpón {campaigns[0].GalponName} · periodos con ventas registradas"
            : "Selecciona un galpón con ventas registradas para ver sus campañas.";
        if (campaigns.Count == 0)
        {
            CampaignList.Visibility = Visibility.Collapsed;
            EmptyMessage.Visibility = Visibility.Visible;
        }
        CampaignList.SelectionChanged += (_, _) => ChooseButton.IsEnabled = CampaignList.SelectedItem is AnalysisCampaignOption;
        Loaded += (_, _) => CampaignList.Focus();
    }

    public AnalysisCampaignOption? SelectedCampaign => CampaignList.SelectedItem as AnalysisCampaignOption;

    private void SetTheme(bool isDarkMode)
    {
        Resources["PickerSurfaceBrush"] = Brush(isDarkMode ? "#202020" : "#FFFFFF");
        Resources["PickerBorderBrush"] = Brush(isDarkMode ? "#383838" : "#DADADA");
        Resources["PickerPrimaryBrush"] = Brush(isDarkMode ? "#E5E5E5" : "#242424");
        Resources["PickerSecondaryBrush"] = Brush(isDarkMode ? "#B4B4B4" : "#626262");
        Resources["PickerAccentBrush"] = Brush(isDarkMode ? "#62BFEA" : "#176D91");
        Resources["PickerHoverBrush"] = Brush(isDarkMode ? "#292929" : "#F3F5F6");
        Resources["PickerSelectedBrush"] = Brush(isDarkMode ? "#20313A" : "#E7F1F6");
        Resources["PickerCancelBrush"] = Brush(isDarkMode ? "#292929" : "#F7F7F7");
    }

    private static SolidColorBrush Brush(string color) => new((Color)ColorConverter.ConvertFromString(color)!);

    private void Choose_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedCampaign is null) return;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DialogResult = false;
        }
        else if (e.Key == Key.Enter && SelectedCampaign is not null)
        {
            e.Handled = true;
            DialogResult = true;
        }
    }
}
