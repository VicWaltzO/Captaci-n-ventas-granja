using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using VentasGranja.Desktop.Persistence;
using VentasGranja.Desktop.Services;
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
        ["AppBackgroundBrush"] = ("#F3F3F3", "#151515"),
        ["SidebarBrush"] = ("#FAFAFA", "#1B1B1B"),
        ["SurfaceBrush"] = ("#FFFFFF", "#202020"),
        ["InputBrush"] = ("#FAFAFA", "#292929"),
        ["FocusedInputBrush"] = ("#FFFFFF", "#303030"),
        ["AlternateSurfaceBrush"] = ("#F5F5F5", "#272727"),
        ["BorderBrush"] = ("#DADADA", "#383838"),
        ["PrimaryTextBrush"] = ("#242424", "#E5E5E5"),
        ["SecondaryTextBrush"] = ("#626262", "#B4B4B4"),
        ["MutedTextBrush"] = ("#767676", "#8C8C8C"),
        ["FieldFocusBrush"] = ("#368B79", "#4BB69B"),
        ["CellFocusBrush"] = ("#278C78", "#40B99B"),
        ["MaleHeaderBrush"] = ("#E7F1F6", "#20313A"),
        ["MaleAccentBrush"] = ("#176D91", "#62BFEA"),
        ["MaleGlowBrush"] = ("#397D95", "#3A849F"),
        ["MaleAddSectionSurfaceBrush"] = ("#E7F1F6", "#20313A"),
        ["MaleAddSectionAccentBrush"] = ("#176D91", "#62BFEA"),
        ["GalponAddSectionSurfaceBrush"] = ("#F1F1F1", "#ECECEC"),
        ["GalponAddSectionAccentBrush"] = ("#252525", "#252525"),
        ["FemaleHeaderBrush"] = ("#F6ECEB", "#332725"),
        ["FemaleAccentBrush"] = ("#B54D4B", "#E88A7D"),
        ["FemaleGlowBrush"] = ("#9D5750", "#A8655C"),
        ["FemaleAddSectionSurfaceBrush"] = ("#F6ECEB", "#332725"),
        ["FemaleAddSectionAccentBrush"] = ("#B54D4B", "#E88A7D"),
        ["MixtoHeaderBrush"] = ("#F0EAF7", "#30263A"),
        ["MixtoAccentBrush"] = ("#7045A0", "#C59AEF"),
        ["MixtoGlowBrush"] = ("#397045A0", "#3AC59AEF"),
        ["MixtoAddSectionSurfaceBrush"] = ("#F0EAF7", "#30263A"),
        ["MixtoAddSectionAccentBrush"] = ("#7045A0", "#C59AEF"),
        ["PaymentCheckBoxBrush"] = ("#777E83", "#B7BCC0"),
        ["PaymentCashBrush"] = ("#556B2F", "#A3B572"),
        ["PaymentYapeBrush"] = ("#7641A8", "#BC89E7"),
        ["PaymentBcpNcBrush"] = ("#8B6BB1", "#C0A3DE"),
        ["PaymentBcpEggsBrush"] = ("#A96809", "#F0B44D"),
        ["PaymentCajaIcaBrush"] = ("#B33A3A", "#E67C7C"),
        ["PaymentOtherBrush"] = ("#4B5158", "#E6E6E6"),
        ["QuietButtonBrush"] = ("#F7F7F7", "#262626"),
        ["QuietButtonTextBrush"] = ("#454545", "#D5D5D5"),
        ["QuietButtonBorderBrush"] = ("#DADADA", "#3A3A3A"),
        ["SummaryBrush"] = ("#F2F2F2", "#252525"),
        ["SummaryAccentBrush"] = ("#5C6664", "#B8B8B8"),
        ["BalanceBrush"] = ("#222A28", "#EAEAEA"),
        ["PrimaryActionBrush"] = ("#148261", "#25A880"),
        ["ConfirmTextBrush"] = ("#FFFFFF", "#08251B"),
        ["SyncBadgeBrush"] = ("#FFF5DE", "#2B2519"),
        ["SyncTextBrush"] = ("#815B10", "#E7B751"),
        ["SelectedRowBrush"] = ("#E8F1EE", "#303936"),
        ["SidebarIconBrush"] = ("#797979", "#969696"),
        ["GuideNavAccentBrush"] = ("#0C8067", "#50C9A5"),
        ["SalesNavAccentBrush"] = ("#38689A", "#7EA9D8"),
        ["AnalysisNavAccentBrush"] = ("#98681F", "#D9AD64"),
        ["CustomersNavAccentBrush"] = ("#72568D", "#B093D0"),
        ["SettingsNavAccentBrush"] = ("#8A6A36", "#D9B25F")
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
        SalesAnalysisPageView.Initialize(_database);
        SalesPageView.EditGuideRequested += SalesPage_EditGuideRequested;
        SalesPageView.DeleteGuideRequested += SalesPage_DeleteGuideRequested;
        SalesPageView.ExportGuideRequested += SalesPage_ExportGuideRequested;
        _calendarMonth = new DateTime(_viewModel.Date.Year, _viewModel.Date.Month, 1);
        ApplyTheme(_database.LoadDarkMode());
        Loaded += (_, _) => SizeToActiveMonitor();
        Closed += (_, _) => _viewModel.FlushSave();
    }

    private void WindowMinimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void WindowMaximize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void WindowClose_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowMaximizeGlyph is null || WindowMaximizeButton is null) return;

        var isMaximized = WindowState == WindowState.Maximized;
        WindowMaximizeGlyph.Data = Geometry.Parse(isMaximized
            ? "M7,9 H17 V19 H7 Z M9,7 V5 H19 V15 H17"
            : "M5,5 H19 V19 H5 Z");
        WindowMaximizeButton.ToolTip = isMaximized ? "Restaurar" : "Maximizar";
    }

    private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!_viewModel.IsGuidePage) return;

        var nestedScrollViewer = e.OriginalSource is DependencyObject source
            ? FindAncestor<ScrollViewer>(source)
            : null;
        if (nestedScrollViewer is not null && nestedScrollViewer != GuideContentScrollViewer)
        {
            var canScrollNested = e.Delta > 0
                ? nestedScrollViewer.VerticalOffset > 0
                : nestedScrollViewer.VerticalOffset < nestedScrollViewer.ScrollableHeight;
            if (canScrollNested) return;
        }

        var scrollLines = Math.Max(1, SystemParameters.WheelScrollLines);
        var offset = GuideContentScrollViewer.VerticalOffset - e.Delta / 120d * scrollLines * 24;
        GuideContentScrollViewer.ScrollToVerticalOffset(offset);
        e.Handled = true;
    }

    private void GuideContentScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        GalponLayoutRowViewModel? activeRow = null;
        const double galponHeaderHeight = 48;
        foreach (var row in _viewModel.GalponLayoutRows)
        {
            if (GalponLayoutRowsControl.ItemContainerGenerator.ContainerFromItem(row) is not FrameworkElement container)
                continue;

            try
            {
                var top = container.TransformToAncestor(GuideContentScrollViewer).Transform(new Point(0, 0)).Y;
                // Keep the sticky selector hidden while the real selector is still visible.
                if (top < -galponHeaderHeight && top + container.ActualHeight > 0)
                {
                    activeRow = row;
                    break;
                }
            }
            catch (InvalidOperationException)
            {
                continue;
            }
        }

        if (!ReferenceEquals(StickyGalponHeader.Content, activeRow))
            StickyGalponHeader.Content = activeRow;

        var stickyVisibility = activeRow is null ? Visibility.Collapsed : Visibility.Visible;
        if (StickyGalponHeader.Visibility != stickyVisibility)
            StickyGalponHeader.Visibility = stickyVisibility;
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
        UpdateNavigationState();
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

    private void NavigateSection_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string section }) return;
        _viewModel.NavigateTo(section);
        if (section == "Analysis") SalesAnalysisPageView.Refresh();
        UpdateNavigationState();
    }

    private void ImportBackup_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Importar respaldo de Ventas Granja",
            Filter = "Respaldo de Ventas Granja (*.db)|*.db",
            DefaultExt = ".db",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            _viewModel.FlushSave();
            var result = _database.ImportConfirmedGuides(dialog.FileName);
            _viewModel.RefreshBusinessRecords();

            var message = $"Se agregaron {result.ImportedCount} guías confirmadas. " +
                $"Se omitieron {result.SkippedDuplicateCount} duplicadas. " +
                "El borrador actual se conservó.";
            new AlertWindow("Importación completada", message, _isDarkMode, isSuccess: true)
            {
                Owner = this
            }.ShowDialog();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SqliteException or JsonException or ArgumentException)
        {
            new AlertWindow("No se pudo importar el respaldo", exception.Message, _isDarkMode)
            {
                Owner = this
            }.ShowDialog();
        }
    }

    private void ExportBackup_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Guardar respaldo de Ventas Granja",
            Filter = "Respaldo de Ventas Granja (*.db)|*.db",
            DefaultExt = ".db",
            AddExtension = true,
            CheckPathExists = true,
            OverwritePrompt = true,
            FileName = $"VentasGranja-respaldo-{DateTime.Now:yyyyMMdd-HHmm}.db",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };

        if (dialog.ShowDialog(this) != true) return;

        if (!_viewModel.FlushSave())
        {
            new AlertWindow("No se pudo exportar el respaldo", _viewModel.SaveStatus, _isDarkMode)
            {
                Owner = this
            }.ShowDialog();
            return;
        }

        try
        {
            _database.ExportBackup(dialog.FileName);
            var sizeMb = new FileInfo(dialog.FileName).Length / 1024d / 1024d;
            var message = $"Se guardó una copia completa en:\n{dialog.FileName}\n\nTamaño: {sizeMb:N1} MB.";
            new AlertWindow("Respaldo exportado", message, _isDarkMode, isSuccess: true)
            {
                Owner = this
            }.ShowDialog();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SqliteException or ArgumentException)
        {
            new AlertWindow("No se pudo exportar el respaldo", exception.Message, _isDarkMode)
            {
                Owner = this
            }.ShowDialog();
        }
    }

    private void SalesPage_EditGuideRequested(ConfirmedGuideSummary guide)
    {
        if (!_viewModel.EditConfirmedGuide(guide.Id))
        {
            new AlertWindow("No se pudo abrir la guía", _viewModel.SaveStatus, _isDarkMode)
            {
                Owner = this
            }.ShowDialog();
            return;
        }

        _calendarMonth = new DateTime(_viewModel.Date.Year, _viewModel.Date.Month, 1);
        GuideContentScrollViewer.ScrollToTop();
        UpdateNavigationState();
    }

    private void SalesPage_ExportGuideRequested(ConfirmedGuideSummary guide)
    {
        var fullGuide = _database.LoadConfirmedGuide(guide.Id);
        if (fullGuide is null)
        {
            new AlertWindow("No se pudo exportar la guía", "El registro ya no está disponible. Actualiza la lista e inténtalo de nuevo.", _isDarkMode)
            {
                Owner = this
            }.ShowDialog();
            return;
        }

        var safeCustomer = string.Concat(fullGuide.CustomerName.Select(character =>
            System.IO.Path.GetInvalidFileNameChars().Contains(character) ? '-' : character));
        var dialog = new SaveFileDialog
        {
            Title = "Guardar resumen de venta en PDF",
            Filter = "Documento PDF (*.pdf)|*.pdf",
            DefaultExt = ".pdf",
            AddExtension = true,
            CheckPathExists = true,
            OverwritePrompt = true,
            FileName = $"Guia-{fullGuide.GuideNumber}-{safeCustomer}-{fullGuide.Date:yyyyMMdd}.pdf",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            ClientSalePdfExporter.Export(fullGuide, dialog.FileName);
            new AlertWindow("PDF listo", $"Se guardó el resumen de la guía {fullGuide.GuideNumber} en:\n{dialog.FileName}", _isDarkMode, isSuccess: true)
            {
                Owner = this
            }.ShowDialog();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            new AlertWindow("No se pudo crear el PDF", exception.Message, _isDarkMode)
            {
                Owner = this
            }.ShowDialog();
        }
    }

    private void SalesPage_DeleteGuideRequested(ConfirmedGuideSummary guide)
    {
        var confirmation = new AlertWindow(
            "Eliminar guía",
            $"¿Eliminar la guía {guide.GuideNumber} de {guide.CustomerName}? Se borrarán sus datos de venta y no se podrán recuperar.",
            _isDarkMode,
            isConfirmation: true)
        {
            Owner = this
        };

        if (confirmation.ShowDialog() != true) return;

        if (!_viewModel.DeleteConfirmedGuide(guide.Id))
        {
            new AlertWindow("No se pudo eliminar la guía", "El registro ya no está disponible. Actualiza la lista e inténtalo de nuevo.", _isDarkMode)
            {
                Owner = this
            }.ShowDialog();
        }
    }

    private void UpdateNavigationState()
    {
        SetNavigationItem(GuideNavBackground, GuideNavIcon, GuideNavLabel, _viewModel.IsGuidePage, "GuideNavAccentBrush");
        SetNavigationItem(SalesNavBackground, SalesNavIcon, SalesNavLabel, _viewModel.IsSalesPage, "SalesNavAccentBrush");
        SetNavigationItem(AnalysisNavBackground, AnalysisNavIcon, AnalysisNavLabel, _viewModel.IsAnalysisPage, "AnalysisNavAccentBrush");
        SetNavigationItem(CustomersNavBackground, CustomersNavIcon, CustomersNavLabel, _viewModel.IsCustomersPage, "CustomersNavAccentBrush");
        SetNavigationItem(SettingsNavBackground, SettingsNavIcon, SettingsNavLabel, _viewModel.IsSettingsPage, "SettingsNavAccentBrush");
    }

    private void SetNavigationItem(Border background, Shape icon, TextBlock label, bool isActive, string accentBrushKey)
    {
        background.Background = isActive ? (Brush)Resources["SelectedRowBrush"] : Brushes.Transparent;
        var foreground = (Brush)Resources[isActive ? accentBrushKey : "SidebarIconBrush"];
        icon.Stroke = foreground;
        label.Foreground = foreground;
        label.FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal;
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

    private void CustomerNameTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _viewModel.IsCustomerSuggestionOpen)
        {
            _viewModel.IsCustomerSuggestionOpen = false;
            e.Handled = true;
            return;
        }

        if (e.Key != Key.Enter || !_viewModel.IsCustomerSuggestionOpen || _viewModel.CustomerNameSuggestions.Count == 0)
            return;

        ApplyCustomerSuggestion(_viewModel.CustomerNameSuggestions[0]);
        e.Handled = true;
    }

    private void CustomerSuggestionsButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.CustomerNameSuggestions.Clear();
        foreach (var customerName in _viewModel.CustomerNames)
            _viewModel.CustomerNameSuggestions.Add(customerName);
        _viewModel.IsCustomerSuggestionOpen = _viewModel.CustomerNameSuggestions.Count > 0;
    }

    private void CustomerSuggestion_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: string customerName })
            ApplyCustomerSuggestion(customerName);
    }

    private void CustomerSuggestionsPopup_Closed(object? sender, EventArgs e)
    {
        _viewModel.IsCustomerSuggestionOpen = false;
    }

    private void ApplyCustomerSuggestion(string customerName)
    {
        _viewModel.CustomerName = customerName;
        _viewModel.IsCustomerSuggestionOpen = false;
        CustomerNameTextBox.CaretIndex = CustomerNameTextBox.Text.Length;
        CustomerNameTextBox.Focus();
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

    private void AddMixtoSection_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: GalponViewModel galpon }) galpon.AddSection("Mixto");
    }

    private void RemoveSection_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: WeightGroupViewModel section })
            _viewModel.RemoveSection(section);
    }

    private void ScopeSelector_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { Tag: string scope }) return;
        switch (scope)
        {
            case "Discount.General":
                _viewModel.IsSectionDiscountMode = false;
                break;
            case "Discount.Individual":
                _viewModel.IsSectionDiscountMode = true;
                break;
            case "Payment.General":
                _viewModel.IsIndividualPaymentMode = false;
                break;
            case "Payment.Individual":
                _viewModel.IsIndividualPaymentMode = true;
                break;
        }
    }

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
            _viewModel.CommitGalponNameInput(galpon);
        }
    }

    private void GeneralDiscountToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox checkBox ||
            checkBox.Tag is not string type ||
            checkBox.IsChecked is not bool isChecked)
            return;

        _viewModel.SetGeneralAdjustment(type, isChecked);
    }

    private void SectionDiscountToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox checkBox ||
            checkBox.DataContext is not WeightGroupViewModel section ||
            checkBox.Tag is not string type ||
            checkBox.IsChecked is not bool isChecked)
            return;

        _viewModel.SetSectionAdjustment(type, section, isChecked);
    }

    private void RemoveAdjustment_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: AdjustmentViewModel adjustment }) _viewModel.RemoveAdjustment(adjustment);
    }
    private void PaymentMethodToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox checkBox ||
            checkBox.DataContext is not PaymentMethodOption option ||
            FindAncestor<ItemsControl>(checkBox)?.DataContext is not PaymentGroupViewModel group)
            return;

        _viewModel.SetPaymentMethod(group, option.Method, checkBox.IsChecked == true);
    }

    private void PaymentAmount_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox { DataContext: PaymentViewModel payment })
            payment.CommitAmountExpression();
    }

    private void AddWeighingRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: WeightGroupViewModel weightGroup })
        {
            weightGroup.AddWeighingRow();
        }
    }

    private void ToggleWeighingTables_Click(object sender, RoutedEventArgs e)
    {
        var expand = _viewModel.ToggleWeighingTables();
        var panels = FindVisualChildren<FrameworkElement>(GalponLayoutRowsControl)
            .Where(panel => panel.Name == "WeighingsPanel")
            .ToList();
        foreach (var panel in panels)
            AnimateWeighingsPanel(panel, expand);
    }

    private static void AnimateWeighingsPanel(FrameworkElement panel, bool expand)
    {
        var currentHeight = panel.ActualHeight;
        var wasVisible = panel.Visibility == Visibility.Visible;
        var currentOpacity = panel.Opacity;
        var scale = panel.RenderTransform as ScaleTransform;
        if (scale is null || scale.IsFrozen)
            scale = scale?.Clone() ?? new ScaleTransform(1, 1);
        var currentScaleY = scale.ScaleY;

        panel.RenderTransform = scale;
        panel.BeginAnimation(FrameworkElement.HeightProperty, null);
        panel.BeginAnimation(UIElement.OpacityProperty, null);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);

        if (expand)
        {
            panel.Visibility = Visibility.Visible;
            panel.Height = double.NaN;
            var availableWidth = panel.Parent is FrameworkElement parent && parent.ActualWidth > 0
                ? parent.ActualWidth
                : Math.Max(panel.ActualWidth, 1);
            panel.Measure(new Size(availableWidth, double.PositiveInfinity));
            var expandedHeight = Math.Max(panel.DesiredSize.Height, currentHeight);

            panel.Height = wasVisible ? currentHeight : 0;
            panel.Opacity = wasVisible ? currentOpacity : 0;
            scale.ScaleY = wasVisible ? currentScaleY : 0.94;

            var heightAnimation = new DoubleAnimation(panel.Height, expandedHeight, TimeSpan.FromMilliseconds(340))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            heightAnimation.Completed += (_, _) => ResetWeighingsPanelAnimation(panel, scale, collapsed: false);
            panel.BeginAnimation(FrameworkElement.HeightProperty, heightAnimation);
            panel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(panel.Opacity, 1, TimeSpan.FromMilliseconds(260))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(scale.ScaleY, 1, TimeSpan.FromMilliseconds(340))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
            return;
        }

        if (!wasVisible || currentHeight <= 0)
        {
            panel.Visibility = Visibility.Collapsed;
            ResetWeighingsPanelAnimation(panel, scale, collapsed: true);
            return;
        }

        panel.Height = currentHeight;
        panel.Opacity = currentOpacity;
        scale.ScaleY = currentScaleY;
        var collapseAnimation = new DoubleAnimation(currentHeight, 0, TimeSpan.FromMilliseconds(300))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        };
        collapseAnimation.Completed += (_, _) => ResetWeighingsPanelAnimation(panel, scale, collapsed: true);
        panel.BeginAnimation(FrameworkElement.HeightProperty, collapseAnimation);
        panel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(currentOpacity, 0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(currentScaleY, 0.94, TimeSpan.FromMilliseconds(300))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        });
    }

    private static void ResetWeighingsPanelAnimation(FrameworkElement panel, ScaleTransform scale, bool collapsed)
    {
        if (collapsed) panel.Visibility = Visibility.Collapsed;
        panel.BeginAnimation(FrameworkElement.HeightProperty, null);
        panel.BeginAnimation(UIElement.OpacityProperty, null);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        panel.Height = double.NaN;
        panel.Opacity = 1;
        scale.ScaleY = 1;
    }

    private void WeighingCell_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox || FindAncestor<DataGridCell>(textBox) is not { } cell ||
            FindAncestor<DataGrid>(textBox) is not { } grid)
            return;

        if (e.Key == Key.Delete)
        {
            if (textBox.DataContext is WeighingRowViewModel row)
            {
                if (cell.Column.DisplayIndex == 1) row.TareKg = 0;
                else if (cell.Column.DisplayIndex == 2) row.GrossKg = 0;
                textBox.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
            }
            e.Handled = true;
            return;
        }

        var rowIndex = grid.Items.IndexOf(cell.DataContext);
        var columnIndex = cell.Column.DisplayIndex;
        var nextRow = rowIndex;
        var nextColumn = columnIndex;
        switch (e.Key)
        {
            case Key.Enter:
                nextRow += Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1;
                break;
            case Key.Up:
                nextRow--;
                break;
            case Key.Down:
                nextRow++;
                break;
            case Key.Left when columnIndex == 2:
                nextColumn = 1;
                break;
            case Key.Left:
                nextRow--;
                nextColumn = 2;
                break;
            case Key.Right when columnIndex == 1:
                nextColumn = 2;
                break;
            case Key.Right:
                nextRow++;
                nextColumn = 1;
                break;
            default:
                return;
        }

        if (nextRow < 0 || nextColumn is not (1 or 2)) return;
        e.Handled = true;
        NavigateWeighingCell(grid, nextRow, nextColumn);
    }

    private static void NavigateWeighingCell(DataGrid grid, int rowIndex, int columnIndex)
    {
        if (grid.DataContext is WeightGroupViewModel group)
            while (group.Weighings.Count <= rowIndex) group.AddWeighingRow();
        if (rowIndex >= grid.Items.Count) return;

        var item = grid.Items[rowIndex];
        var column = grid.Columns.FirstOrDefault(candidate => candidate.DisplayIndex == columnIndex);
        if (column is null) return;

        grid.ScrollIntoView(item, column);
        grid.SelectedItem = item;
        grid.CurrentCell = new DataGridCellInfo(item, column);
        grid.UpdateLayout();

        if (grid.ItemContainerGenerator.ContainerFromIndex(rowIndex) is not DataGridRow row) return;
        var cells = FindVisualChild<DataGridCellsPresenter>(row);
        var targetCell = cells is null
            ? null
            : Enumerable.Range(0, cells.Items.Count)
                .Select(index => cells.ItemContainerGenerator.ContainerFromIndex(index) as DataGridCell)
                .FirstOrDefault(candidate => candidate?.Column.DisplayIndex == columnIndex);
        if (targetCell is null) return;

        targetCell.Focus();
        if (FindVisualChild<TextBox>(targetCell) is not { } targetTextBox) return;
        targetTextBox.Focus();
        targetTextBox.SelectAll();
    }

    private static T? FindAncestor<T>(DependencyObject? element) where T : DependencyObject
    {
        var current = element;
        while (current is not null)
        {
            if (current is T match) return match;
            try
            {
                current = VisualTreeHelper.GetParent(current);
            }
            catch (InvalidOperationException)
            {
                current = LogicalTreeHelper.GetParent(current);
            }
        }
        return null;
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match) return match;
            if (FindVisualChild<T>(child) is { } descendant) return descendant;
        }
        return null;
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        if (parent is T match) yield return match;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            foreach (var descendant in FindVisualChildren<T>(VisualTreeHelper.GetChild(parent, index)))
                yield return descendant;
        }
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.Confirm())
        {
            new AlertWindow("Pesaje guardado", "Puedes seguir editando la guía; los cambios se guardan automáticamente.", _isDarkMode, isSuccess: true)
            {
                Owner = this
            }.ShowDialog();
        }
        else
        {
            new AlertWindow("No se pudo confirmar", _viewModel.SaveStatus, _isDarkMode)
            {
                Owner = this
            }.ShowDialog();
        }
    }

    private void StartNewGuide_Click(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.StartNewGuide())
        {
            new AlertWindow("No se pudo iniciar la nueva guía", _viewModel.SaveStatus, _isDarkMode)
            {
                Owner = this
            }.ShowDialog();
            return;
        }

        _calendarMonth = new DateTime(_viewModel.Date.Year, _viewModel.Date.Month, 1);
        GuideContentScrollViewer.ScrollToTop();
    }
}
