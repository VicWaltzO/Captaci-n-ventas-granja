using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace VentasGranja.Desktop;

public partial class AlertWindow : Window
{
    public AlertWindow(string title, string message, bool isDarkMode, bool isSuccess = false)
    {
        InitializeComponent();
        DialogTitle.Text = title;
        DialogMessage.Text = message;
        DialogIcon.Text = isSuccess ? "✓" : "!";

        Resources["DialogSurfaceBrush"] = Brush(isDarkMode ? "#1D2530" : "#FFFFFF");
        Resources["DialogBorderBrush"] = Brush(isDarkMode ? "#354150" : "#E1E5E9");
        Resources["DialogTextBrush"] = Brush(isDarkMode ? "#EDF2F7" : "#202630");
        Resources["DialogMutedBrush"] = Brush(isDarkMode ? "#9AA8B7" : "#68737E");
        Resources["DialogAccentBrush"] = Brush(isSuccess ? (isDarkMode ? "#46D9BA" : "#16866D") : (isDarkMode ? "#F4B860" : "#B66A08"));
        Resources["DialogIconBackgroundBrush"] = Brush(isSuccess ? (isDarkMode ? "#193B38" : "#E8F6F1") : (isDarkMode ? "#403522" : "#FFF5E5"));

        OkButton.Focus();
    }

    private static SolidColorBrush Brush(string color) => new((Color)ColorConverter.ConvertFromString(color)!);

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Escape or Key.Enter)
        {
            e.Handled = true;
            Close();
        }
    }
}
