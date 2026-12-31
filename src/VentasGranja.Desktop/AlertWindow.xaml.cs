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

        Resources["DialogSurfaceBrush"] = Brush(isDarkMode ? "#1D2530" : "#FFFFFF");
        Resources["DialogBorderBrush"] = Brush(isDarkMode ? "#354150" : "#E1E5E9");
        Resources["DialogTextBrush"] = Brush(isDarkMode ? "#EDF2F7" : "#202630");
        Resources["DialogMutedBrush"] = Brush(isDarkMode ? "#9AA8B7" : "#68737E");
        Resources["DialogCancelBrush"] = Brush(isDarkMode ? "#2A3544" : "#EEF2F5");
        Resources["DialogAccentBrush"] = Brush(isConfirmation
            ? (isDarkMode ? "#F07A82" : "#B83B47")
            : isSuccess
                ? (isDarkMode ? "#46D9BA" : "#16866D")
                : (isDarkMode ? "#F4B860" : "#B66A08"));
        Resources["DialogIconBackgroundBrush"] = Brush(isConfirmation
            ? (isDarkMode ? "#40252C" : "#FCEAEC")
            : isSuccess
                ? (isDarkMode ? "#193B38" : "#E8F6F1")
                : (isDarkMode ? "#403522" : "#FFF5E5"));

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
