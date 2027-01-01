using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace VentasGranja.Desktop;

public partial class AlertWindow : Window
{
    private readonly bool _isConfirmation;

    public AlertWindow(string title, string message, bool isDarkMode, bool isSuccess = false, bool isConfirmation = false)
    {
        InitializeComponent();
        _isConfirmation = isConfirmation;
        DialogTitle.Text = title;
        DialogMessage.Text = message;
        DialogIcon.Text = isConfirmation ? "?" : isSuccess ? "✓" : "!";

        Resources["DialogSurfaceBrush"] = Brush(isDarkMode ? "#202020" : "#FFFFFF");
        Resources["DialogBorderBrush"] = Brush(isDarkMode ? "#383838" : "#DADADA");
        Resources["DialogTextBrush"] = Brush(isDarkMode ? "#E5E5E5" : "#242424");
        Resources["DialogMutedBrush"] = Brush(isDarkMode ? "#969696" : "#767676");
        Resources["DialogCancelBrush"] = Brush(isDarkMode ? "#292929" : "#F3F3F3");
        Resources["DialogAccentBrush"] = Brush(isConfirmation
            ? (isDarkMode ? "#E88A7D" : "#B54D4B")
            : isSuccess
                ? (isDarkMode ? "#50C9A5" : "#0C8067")
                : (isDarkMode ? "#E7B751" : "#815B10"));
        Resources["DialogIconBackgroundBrush"] = Brush(isConfirmation
            ? (isDarkMode ? "#332725" : "#F6ECEB")
            : isSuccess
                ? (isDarkMode ? "#24322E" : "#EAF4F0")
                : (isDarkMode ? "#2B2519" : "#FFF5DE"));

        if (isConfirmation)
        {
            OkButton.Content = "Eliminar guía";
            OkButton.IsCancel = false;
            OkButton.IsDefault = false;
            CancelButton.IsDefault = true;
            CancelButton.Visibility = Visibility.Visible;
            CancelButton.Focus();
        }
        else OkButton.Focus();
    }

    private static SolidColorBrush Brush(string color) => new((Color)ColorConverter.ConvertFromString(color)!);

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (_isConfirmation)
        {
            DialogResult = true;
            return;
        }

        Close();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape || (e.Key == Key.Enter && !_isConfirmation))
        {
            e.Handled = true;
            Close();
        }
    }
}
