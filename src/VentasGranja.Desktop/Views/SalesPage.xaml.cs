using System.Windows.Controls;
using VentasGranja.Desktop.ViewModels;

namespace VentasGranja.Desktop.Views;

public partial class SalesPage : UserControl
{
    public SalesPage() => InitializeComponent();

    public event Action<ConfirmedGuideSummary>? EditGuideRequested;
    public event Action<ConfirmedGuideSummary>? DeleteGuideRequested;
    public event Action<ConfirmedGuideSummary>? ExportGuideRequested;

    private void EditGuide_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ConfirmedGuideSummary guide })
            EditGuideRequested?.Invoke(guide);
    }

    private void DeleteGuide_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ConfirmedGuideSummary guide })
            DeleteGuideRequested?.Invoke(guide);
    }

    private void ExportGuide_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ConfirmedGuideSummary guide })
            ExportGuideRequested?.Invoke(guide);
    }
}
