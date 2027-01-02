using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using VentasGranja.Desktop.ViewModels;

namespace VentasGranja.Desktop.Views;

public enum AnalyticsChartMode
{
    Columns,
    GroupedColumns,
    Bars
}

public sealed class AnalyticsChart : FrameworkElement
{
    public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(
        nameof(Points), typeof(IReadOnlyList<SalesAnalysisPoint>), typeof(AnalyticsChart),
        new FrameworkPropertyMetadata(Array.Empty<SalesAnalysisPoint>(), FrameworkPropertyMetadataOptions.AffectsRender, OnPointsChanged));

    public static readonly DependencyProperty ModeProperty = DependencyProperty.Register(
        nameof(Mode), typeof(AnalyticsChartMode), typeof(AnalyticsChart),
        new FrameworkPropertyMetadata(AnalyticsChartMode.Columns, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AxisBrushProperty = DependencyProperty.Register(
        nameof(AxisBrush), typeof(Brush), typeof(AnalyticsChart),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LabelBrushProperty = DependencyProperty.Register(
        nameof(LabelBrush), typeof(Brush), typeof(AnalyticsChart),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<SalesAnalysisPoint> Points
    {
        get => (IReadOnlyList<SalesAnalysisPoint>)GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    public AnalyticsChartMode Mode
    {
        get => (AnalyticsChartMode)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    public Brush AxisBrush
    {
        get => (Brush)GetValue(AxisBrushProperty);
        set => SetValue(AxisBrushProperty, value);
    }

    public Brush LabelBrush
    {
        get => (Brush)GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    private string? _activeTooltipText;

    public AnalyticsChart()
    {
        MouseMove += Chart_MouseMove;
        MouseLeave += Chart_MouseLeave;
        ToolTipService.SetInitialShowDelay(this, 100);
        ToolTipService.SetShowDuration(this, 30000);
        ToolTipService.SetPlacement(this, PlacementMode.Mouse);
    }

    private static void OnPointsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((AnalyticsChart)sender).SetChartToolTip(null);

    private void Chart_MouseMove(object sender, MouseEventArgs e)
    {
        var position = e.GetPosition(this);
        var text = Mode switch
        {
            AnalyticsChartMode.Columns => ColumnToolTip(position),
            AnalyticsChartMode.GroupedColumns => GroupedColumnToolTip(position),
            _ => null
        };
        SetChartToolTip(text);
    }

    private void Chart_MouseLeave(object sender, MouseEventArgs e) => SetChartToolTip(null);

    private string? ColumnToolTip(Point position)
    {
        if (Points.Count == 0 || ActualWidth < 20 || ActualHeight < 20) return null;
        var top = 18d;
        var bottom = ActualHeight - 25;
        var plotHeight = Math.Max(1, bottom - top);
        var plotWidth = Math.Max(1, ActualWidth - 12);
        var maximum = Math.Max(1, Points.Max(point => point.Value));
        var cellWidth = plotWidth / Points.Count;
        var barWidth = Math.Clamp(cellWidth * 0.48, 8, 34);

        for (var index = 0; index < Points.Count; index++)
        {
            var point = Points[index];
            if (point.Value <= 0) continue;
            var height = plotHeight * (double)(point.Value / maximum);
            var x = 7 + index * cellWidth + (cellWidth - barWidth) / 2;
            var rect = new Rect(x, bottom - height, barWidth, height);
            if (!rect.Contains(position)) continue;
            return $"{point.Label}\nVenta total: {point.DisplayValue}\nPeso asignado: {point.WeightDisplayValue}";
        }

        return null;
    }

    private string? GroupedColumnToolTip(Point position)
    {
        if (Points.Count == 0 || ActualWidth < 20 || ActualHeight < 20) return null;
        var top = 18d;
        var bottom = ActualHeight - 25;
        var plotHeight = Math.Max(1, bottom - top);
        var plotWidth = Math.Max(1, ActualWidth - 12);
        var maximum = Math.Max(1, Points.Max(point => Math.Max(point.Value, point.SecondaryValue)));
        var cellWidth = plotWidth / Points.Count;
        var pairWidth = Math.Clamp(cellWidth * 0.58, 12, 46);
        var barWidth = Math.Max(4, (pairWidth - 3) / 2);

        for (var index = 0; index < Points.Count; index++)
        {
            var point = Points[index];
            var center = 7 + index * cellWidth + cellWidth / 2;
            var firstX = center - pairWidth / 2;
            var secondX = firstX + barWidth + 3;
            if (point.Value > 0 && ColumnRect(firstX, barWidth, point.Value, maximum, plotHeight, bottom).Contains(position))
                return $"{point.Label}\nBuche: {point.DisplayValue}\nPeso asignado: {point.WeightDisplayValue}";
            if (point.SecondaryValue > 0 && ColumnRect(secondX, barWidth, point.SecondaryValue, maximum, plotHeight, bottom).Contains(position))
                return $"{point.Label}\nReposición: {point.SecondaryDisplayValue}\nPeso asignado: {point.SecondaryWeightDisplayValue}";
        }

        return null;
    }

    private static Rect ColumnRect(double x, double width, decimal value, decimal maximum, double plotHeight, double bottom)
    {
        var height = plotHeight * (double)(value / maximum);
        return new Rect(x, bottom - height, width, height);
    }

    private void SetChartToolTip(string? text)
    {
        if (string.Equals(_activeTooltipText, text, StringComparison.Ordinal)) return;
        _activeTooltipText = text;
        if (string.IsNullOrWhiteSpace(text))
        {
            ToolTip = null;
            return;
        }

        ToolTip = new ToolTip
        {
            Content = new TextBlock
            {
                Text = text,
                TextWrapping = TextWrapping.Wrap,
                FontFamily = new FontFamily("./Assets/Fonts/#Plus Jakarta Sans"),
                FontSize = 10,
                LineHeight = 16
            },
            Background = TryFindResource("SurfaceBrush") as Brush ?? Brushes.White,
            Foreground = LabelBrush,
            BorderBrush = AxisBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 7, 10, 7),
            Placement = PlacementMode.Mouse
        };
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (ActualWidth < 20 || ActualHeight < 20 || Points.Count == 0) return;

        if (Mode == AnalyticsChartMode.Columns)
            DrawColumns(drawingContext);
        else if (Mode == AnalyticsChartMode.GroupedColumns)
            DrawGroupedColumns(drawingContext);
        else
            DrawBars(drawingContext);
    }

    private void DrawColumns(DrawingContext context)
    {
        var top = 18d;
        var bottom = ActualHeight - 25;
        var plotHeight = Math.Max(1, bottom - top);
        var plotWidth = Math.Max(1, ActualWidth - 12);
        var maximum = Math.Max(1, Points.Max(point => point.Value));

        for (var row = 0; row <= 3; row++)
        {
            var y = top + plotHeight * row / 3;
            context.DrawLine(new Pen(AxisBrush, 0.55), new Point(7, y), new Point(ActualWidth - 5, y));
        }

        var cellWidth = plotWidth / Points.Count;
        var barWidth = Math.Clamp(cellWidth * 0.48, 8, 34);
        for (var index = 0; index < Points.Count; index++)
        {
            var point = Points[index];
            var height = point.Value <= 0 ? 0 : plotHeight * (double)(point.Value / maximum);
            var x = 7 + index * cellWidth + (cellWidth - barWidth) / 2;
            var y = bottom - height;
            if (height > 0.5)
            {
                var bar = new SolidColorBrush(point.Color);
                bar.Freeze();
                context.DrawRoundedRectangle(bar, null, new Rect(x, y, barWidth, height), 2, 2);
                DrawText(context, Compact(point.Value), x + barWidth / 2, Math.Max(0, y - 15), Math.Max(cellWidth - 2, 20), 7.2, LabelBrush, centered: true);
            }
            DrawText(context, point.Label, x + barWidth / 2, bottom + 6, Math.Max(cellWidth - 2, 20), 8, LabelBrush, centered: true);
        }
    }

    private void DrawBars(DrawingContext context)
    {
        var top = 4d;
        var rowHeight = Math.Max(1, (ActualHeight - 8) / Points.Count);
        var labelWidth = Math.Clamp(ActualWidth * 0.28, 64, 112);
        var valueWidth = Math.Clamp(ActualWidth * 0.25, 54, 82);
        var barLeft = labelWidth + 8;
        var barWidth = Math.Max(1, ActualWidth - barLeft - valueWidth - 10);
        var maximum = Math.Max(1, Points.Max(point => point.Value));

        for (var index = 0; index < Points.Count; index++)
        {
            var point = Points[index];
            var rowTop = top + index * rowHeight;
            var barHeight = Math.Min(17, Math.Max(7, rowHeight * 0.42));
            var barY = rowTop + (rowHeight - barHeight) / 2;
            var labelY = rowTop + Math.Max(0, (rowHeight - 13) / 2);
            DrawText(context, point.Label, 0, labelY, labelWidth, 8.6, LabelBrush);

            var labelColor = (LabelBrush as SolidColorBrush)?.Color ?? Colors.Gray;
            var background = new SolidColorBrush(Color.FromArgb(34, labelColor.R, labelColor.G, labelColor.B));
            background.Freeze();
            context.DrawRoundedRectangle(background, null, new Rect(barLeft, barY, barWidth, barHeight), 2, 2);
            var fillWidth = point.Value <= 0 ? 0 : barWidth * (double)(point.Value / maximum);
            if (fillWidth > 0.5)
            {
                var fill = new SolidColorBrush(point.Color);
                fill.Freeze();
                context.DrawRoundedRectangle(fill, null, new Rect(barLeft, barY, fillWidth, barHeight), 2, 2);
            }

            DrawText(context, point.DisplayValue, ActualWidth - valueWidth, labelY, valueWidth, 7.5, LabelBrush, rightAligned: true);
        }
    }

    private void DrawGroupedColumns(DrawingContext context)
    {
        var top = 18d;
        var bottom = ActualHeight - 25;
        var plotHeight = Math.Max(1, bottom - top);
        var plotWidth = Math.Max(1, ActualWidth - 12);
        var maximum = Math.Max(1, Points.Max(point => Math.Max(point.Value, point.SecondaryValue)));

        for (var row = 0; row <= 3; row++)
        {
            var y = top + plotHeight * row / 3;
            context.DrawLine(new Pen(AxisBrush, 0.55), new Point(7, y), new Point(ActualWidth - 5, y));
        }

        var cellWidth = plotWidth / Points.Count;
        var pairWidth = Math.Clamp(cellWidth * 0.58, 12, 46);
        var barWidth = Math.Max(4, (pairWidth - 3) / 2);
        for (var index = 0; index < Points.Count; index++)
        {
            var point = Points[index];
            var center = 7 + index * cellWidth + cellWidth / 2;
            DrawGroupedColumn(context, point.Value, maximum, center - pairWidth / 2, barWidth, plotHeight, bottom, top, point.Color, cellWidth);
            DrawGroupedColumn(context, point.SecondaryValue, maximum, center - pairWidth / 2 + barWidth + 3, barWidth, plotHeight, bottom, top, point.SecondaryColor, cellWidth);
            DrawText(context, point.Label, center, bottom + 6, Math.Max(cellWidth - 2, 20), 8, LabelBrush, centered: true);
        }
    }

    private void DrawGroupedColumn(
        DrawingContext context, decimal value, decimal maximum, double x, double width,
        double plotHeight, double bottom, double top, Color color, double cellWidth)
    {
        var height = value <= 0 ? 0 : plotHeight * (double)(value / maximum);
        var y = bottom - height;
        if (height <= 0.5) return;

        var bar = new SolidColorBrush(color);
        bar.Freeze();
        context.DrawRoundedRectangle(bar, null, new Rect(x, y, width, height), 2, 2);
        DrawText(context, Compact(value), x + width / 2, Math.Max(0, y - 14), Math.Max(cellWidth / 2 - 1, 18), 6.6, LabelBrush, centered: true);
    }

    private void DrawText(DrawingContext context, string text, double x, double y, double maxWidth, double size, Brush brush, bool centered = false, bool rightAligned = false)
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.GetCultureInfo("es-PE"),
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily("./Assets/Fonts/#Plus Jakarta Sans"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
            size,
            brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip)
        {
            MaxTextWidth = Math.Max(1, maxWidth),
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis
        };

        if (centered) x -= Math.Min(formatted.Width, maxWidth) / 2;
        if (rightAligned) x += maxWidth - Math.Min(formatted.Width, maxWidth);
        context.DrawText(formatted, new Point(x, y));
    }

    private static string Compact(decimal value)
    {
        if (value >= 1_000_000) return $"{value / 1_000_000m:0.#} M";
        if (value >= 1_000) return $"{value / 1_000m:0.#} k";
        return value.ToString("N0", CultureInfo.GetCultureInfo("es-PE"));
    }
}
