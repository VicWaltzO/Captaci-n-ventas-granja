using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using VentasGranja.Desktop.Persistence;
using VentasGranja.Desktop.ViewModels;

namespace VentasGranja.Desktop;

public partial class MainWindow : Window
{
    private const uint MonitorDefaultToNearest = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect WorkArea;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    private static readonly Dictionary<string, (string Light, string Dark)> ThemePalette = new()
    {
        ["AppBackgroundBrush"] = ("#F5F6F8", "#12161D"),
        ["SidebarBrush"] = ("#FFFFFF", "#171D26"),
        ["SurfaceBrush"] = ("#FFFFFF", "#1D2530"),
        ["InputBrush"] = ("#FFFFFF", "#151B23"),
        ["FocusedInputBrush"] = ("#FFFFFF", "#253448"),
        ["AlternateSurfaceBrush"] = ("#F7FAFC", "#222C38"),
        ["BorderBrush"] = ("#E1E5E9", "#354150"),
        ["PrimaryTextBrush"] = ("#202630", "#EDF2F7"),
        ["SecondaryTextBrush"] = ("#5E6A75", "#B0BBC8"),
        ["MutedTextBrush"] = ("#68737E", "#92A0AF"),
        ["MaleHeaderBrush"] = ("#EAF1FF", "#1E3450"),
        ["MaleAccentBrush"] = ("#2059BD", "#93BEFF"),
        ["FemaleHeaderBrush"] = ("#FFF0EF", "#3F272C"),
        ["FemaleAccentBrush"] = ("#B64B4A", "#FFA29D"),
        ["QuietButtonBrush"] = ("#F7FAFF", "#263444"),
        ["QuietButtonTextBrush"] = ("#2867C1", "#A7CCFF"),
        ["QuietButtonBorderBrush"] = ("#D8E2F0", "#394A5E"),
        ["SummaryBrush"] = ("#EDF4FF", "#1D304A"),
        ["SummaryAccentBrush"] = ("#245BB0", "#A8CAFF"),
        ["BalanceBrush"] = ("#1457C7", "#B7D3FF"),
        ["PrimaryActionBrush"] = ("#2169D2", "#3D83E6"),
        ["SelectedRowBrush"] = ("#EAF1FF", "#2B4059"),
        ["SidebarIconBrush"] = ("#2867C1", "#46D9BA")
    };

    private readonly GuideViewModel _viewModel;
    private readonly LocalDatabase _database;
    private bool _isDarkMode;
    private DateTime _calendarMonth;

    public MainWindow()
    {
        InitializeComponent();
        _database = new LocalDatabase();
        _viewModel = new GuideViewModel(_database);
        DataContext = _viewModel;
        _calendarMonth = new DateTime(_viewModel.Date.Year, _viewModel.Date.Month, 1);
        ApplyTheme(_database.LoadDarkMode());
        Loaded += (_, _) => SizeToActiveMonitor();
        Closed += (_, _) => _viewModel.FlushSave();
    }

    private void SizeToActiveMonitor()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var monitor = MonitorFromWindow(handle, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == 0 || !GetMonitorInfo(monitor, ref info)) return;

        var source = PresentationSource.FromVisual(this);
        var deviceToDip = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var topLeft = deviceToDip.Transform(new Point(info.Monitor.Left, info.Monitor.Top));
        var bottomRight = deviceToDip.Transform(new Point(info.Monitor.Right, info.Monitor.Bottom));
        var screenWidth = bottomRight.X - topLeft.X;
        var screenHeight = bottomRight.Y - topLeft.Y;

        Width = screenWidth * 0.9;
        Height = screenHeight * 0.9;
        Left = topLeft.X + (screenWidth - Width) / 2;
        Top = topLeft.Y + (screenHeight - Height) / 2;
    }

    private void ApplyTheme(bool isDarkMode)
    {
        foreach (var (key, colors) in ThemePalette)
        {
            var color = (Color)ColorConverter.ConvertFromString(isDarkMode ? colors.Dark : colors.Light)!;
            Resources[key] = new SolidColorBrush(color);
        }

        _isDarkMode = isDarkMode;
        DarkThemeIcon.Visibility = isDarkMode ? Visibility.Collapsed : Visibility.Visible;
        LightThemeIcon.Visibility = isDarkMode ? Visibility.Visible : Visibility.Collapsed;
        ThemeButton.ToolTip = isDarkMode ? "Cambiar al modo claro" : "Cambiar al modo oscuro";
        AutomationProperties.SetName(ThemeButton, ThemeButton.ToolTip.ToString());
        if (DateCalendarPopup.IsOpen)
        {
            RefreshCalendar();
        }
    }

    private void ToggleTheme_Click(object sender, RoutedEventArgs e)
    {
        ApplyTheme(!_isDarkMode);
        _database.SaveDarkMode(_isDarkMode);
    }

    private void DateCalendarButton_Click(object sender, RoutedEventArgs e)
    {
        DateCalendarPopup.IsOpen = !DateCalendarPopup.IsOpen;
        if (DateCalendarPopup.IsOpen)
        {
            _calendarMonth = new DateTime(_viewModel.Date.Year, _viewModel.Date.Month, 1);
            RefreshCalendar();
        }
    }

    private void GuideNumber_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
    }

    private void GuideNumber_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (!e.DataObject.GetDataPresent(DataFormats.Text) ||
            e.DataObject.GetData(DataFormats.Text) is not string pastedText ||
            !pastedText.All(char.IsDigit))
        {
            e.CancelCommand();
        }
    }

    private void Weight_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
    {
        if (sender is not TextBox textBox) return;
        var candidate = textBox.Text.Remove(textBox.SelectionStart, textBox.SelectionLength)
            .Insert(textBox.SelectionStart, e.Text);
        e.Handled = !IsValidWeightInput(candidate);
    }

    private void Weight_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (sender is not TextBox textBox ||
            !e.DataObject.GetDataPresent(DataFormats.Text) ||
            e.DataObject.GetData(DataFormats.Text) is not string pastedText)
        {
            e.CancelCommand();
            return;
        }

        var candidate = textBox.Text.Remove(textBox.SelectionStart, textBox.SelectionLength)
            .Insert(textBox.SelectionStart, pastedText);
        if (!IsValidWeightInput(candidate)) e.CancelCommand();
    }

    private static bool IsValidWeightInput(string value) =>
        string.IsNullOrEmpty(value) || Regex.IsMatch(value, @"^\d*(?:[.,]\d{0,2})?$");

    private void PreviousCalendarMonth_Click(object sender, RoutedEventArgs e)
    {
        _calendarMonth = _calendarMonth.AddMonths(-1);
        RefreshCalendar();
    }

    private void NextCalendarMonth_Click(object sender, RoutedEventArgs e)
    {
        _calendarMonth = _calendarMonth.AddMonths(1);
        RefreshCalendar();
    }

    private void RefreshCalendar()
    {
        var culture = CultureInfo.GetCultureInfo("es-PE");
        CalendarMonthLabel.Text = culture.TextInfo.ToTitleCase(_calendarMonth.ToString("MMMM yyyy", culture));
        CalendarWeekdays.Children.Clear();
        foreach (var weekday in new[] { "Lu", "Ma", "Mi", "Ju", "Vi", "Sá", "Do" })
        {
            CalendarWeekdays.Children.Add(new TextBlock
            {
                Text = weekday,
                Foreground = (Brush)Resources["MutedTextBrush"],
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 4)
            });
        }

        CalendarDays.Children.Clear();
        var firstDay = new DateTime(_calendarMonth.Year, _calendarMonth.Month, 1);
        var mondayOffset = ((int)firstDay.DayOfWeek + 6) % 7;
        var visibleStart = firstDay.AddDays(-mondayOffset);
        var selectedDate = _viewModel.Date.Date;
        var dayButtonStyle = (Style)Resources["CalendarDayButtonStyle"];
        for (var index = 0; index < 42; index++)
        {
            var date = visibleStart.AddDays(index);
            var isSelected = date.Date == selectedDate;
            var button = new Button
            {
                Content = date.Day.ToString(culture),
                Tag = date,
                Style = dayButtonStyle,
                Background = (Brush)Resources[isSelected ? "PrimaryActionBrush" : "SurfaceBrush"],
                Foreground = isSelected
                    ? Brushes.White
                    : (Brush)Resources[date.Month == _calendarMonth.Month ? "PrimaryTextBrush" : "MutedTextBrush"],
                BorderBrush = (Brush)Resources["MaleAccentBrush"],
                BorderThickness = date.Date == DateTime.Today && !isSelected ? new Thickness(1) : new Thickness(0),
                ToolTip = date.ToString("dddd, d MMMM yyyy", culture)
            };
            button.Click += CalendarDay_Click;
            CalendarDays.Children.Add(button);
        }
    }

    private void CalendarDay_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: DateTime selectedDate })
        {
            _viewModel.Date = selectedDate;
            DateCalendarPopup.IsOpen = false;
        }
    }

    private void AddGalpon_Click(object sender, RoutedEventArgs e) => _viewModel.AddGalpon();

    private void AddMachoSection_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: GalponViewModel galpon }) galpon.AddSection("Machos");
    }

    private void AddHembraSection_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: GalponViewModel galpon }) galpon.AddSection("Hembras");
    }

    private void RemoveSection_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: WeightGroupViewModel section })
            _viewModel.RemoveSection(section);
    }

    private void MoveDiscountButtons_Click(object sender, RoutedEventArgs e) =>
        _viewModel.IsSectionDiscountMode = !_viewModel.IsSectionDiscountMode;

    // Only non-primary galpones expose this action in the template.
    private void RemoveGalpon_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: GalponViewModel galpon })
        {
            _viewModel.RemoveGalpon(galpon);
        }
    }

    private void GalponCode_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is ComboBox { DataContext: GalponViewModel galpon })
        {
            galpon.CommitNameInput();
        }
    }

    private void AddBuche_Click(object sender, RoutedEventArgs e) => _viewModel.AddAdjustment("Buche");
    private void AddReposition_Click(object sender, RoutedEventArgs e) => _viewModel.AddAdjustment("Reposición");
    private void AddSectionBuche_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: WeightGroupViewModel section }) _viewModel.AddAdjustment("Buche", section);
    }

    private void AddSectionReposition_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: WeightGroupViewModel section }) _viewModel.AddAdjustment("Reposición", section);
    }

    private void RemoveAdjustment_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: AdjustmentViewModel adjustment }) _viewModel.RemoveAdjustment(adjustment);
    }
    private void AddPayment_Click(object sender, RoutedEventArgs e) => _viewModel.AddPayment();

