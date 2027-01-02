using System.Globalization;
using System.Windows;
using SkiaSharp;
using VentasGranja.Core;

namespace VentasGranja.Desktop.Services;

public static class ClientSalePdfExporter
{
    private const float PageWidth = 595f;
    private const float PageHeight = 842f;
    private const float Margin = 36f;
    private const float ContentWidth = PageWidth - Margin * 2;

    private static readonly SKColor Ink = new(35, 43, 43);
    private static readonly SKColor Muted = new(104, 114, 112);
    private static readonly SKColor Accent = new(205, 127, 23);
    private static readonly SKColor Rule = new(224, 228, 226);
    private static readonly SKColor Soft = new(247, 248, 246);
    private static readonly SKColor WarmSoft = new(255, 248, 233);
    private static readonly SKColor Positive = new(28, 117, 86);

    public static void Export(GuideDraft guide, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(guide);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        using var document = SKDocument.CreatePdf(outputPath);
        var canvas = document.BeginPage(PageWidth, PageHeight);
        canvas.Clear(SKColors.White);

        using var regular = LoadFont(SKFontStyle.Normal);
        using var semibold = LoadFont(SKFontStyle.Bold);

        DrawHeader(canvas, guide, regular, semibold);
        DrawCustomerAndBalance(canvas, guide, regular, semibold);
        var tableBottom = DrawSectionTable(canvas, guide, regular, semibold);
        DrawSummaryAndPayments(canvas, guide, regular, semibold, tableBottom);

        document.EndPage();
        document.Close();
    }

    private static void DrawHeader(SKCanvas canvas, GuideDraft guide, SKTypeface regular, SKTypeface semibold)
    {
        var logoUri = new Uri("pack://application:,,,/Assets/Brand/huevos-wordmark.png", UriKind.Absolute);
        var logoResource = Application.GetResourceStream(logoUri)
            ?? throw new InvalidOperationException("No se encontró el logotipo de la empresa.");
        using (logoResource.Stream)
        using (var logo = SKBitmap.Decode(logoResource.Stream))
        {
            if (logo is not null)
            {
                var bounds = Contain(logo.Width, logo.Height, new SKRect(Margin, 28, Margin + 138, 91));
                canvas.DrawBitmap(logo, bounds, SKSamplingOptions.Default);
            }
        }

        DrawText(canvas, "RESUMEN DE VENTA", PageWidth - Margin, 44, 14, semibold, Ink, SKTextAlign.Right);
        DrawText(canvas, $"Guía {Clean(guide.GuideNumber, "Sin número")}", PageWidth - Margin, 66, 10, regular, Muted, SKTextAlign.Right);
        DrawLine(canvas, Margin, 102, PageWidth - Margin, 102, Rule, 0.8f);
    }

    private static void DrawCustomerAndBalance(SKCanvas canvas, GuideDraft guide, SKTypeface regular, SKTypeface semibold)
    {
        DrawText(canvas, "CLIENTE", Margin, 120, 7.4f, semibold, Muted);
        DrawText(canvas, Clean(guide.CustomerName, "Cliente sin nombre"), Margin, 138, 11.5f, semibold, Ink);

        DrawText(canvas, "FECHA", PageWidth - Margin - 126, 120, 7.4f, semibold, Muted);
        var spanish = CultureInfo.GetCultureInfo("es-PE");
        DrawText(canvas, guide.Date.ToDateTime(TimeOnly.MinValue).ToString("dd 'de' MMMM 'de' yyyy", spanish), PageWidth - Margin - 126, 138, 9.3f, regular, Ink);

        var balance = GuideCalculator.Balance(guide);
        var status = balance > 0 ? "SALDO PENDIENTE" : balance < 0 ? "A FAVOR DEL CLIENTE" : "GUÍA CANCELADA";
        var balanceColor = balance < 0 ? Positive : Ink;
        var balanceBox = new SKRect(Margin, 156, PageWidth - Margin, 231);
        using (var fill = Fill(WarmSoft))
            canvas.DrawRoundRect(balanceBox, 6, 6, fill);
        using (var edge = Stroke(new SKColor(239, 225, 192), 0.8f))
            canvas.DrawRoundRect(balanceBox, 6, 6, edge);

        DrawText(canvas, status, Margin + 16, 180, 8.2f, semibold, Accent);
        DrawText(canvas, "Importe por pagar", Margin + 16, 200, 8f, regular, Muted);
        DrawText(canvas, Money(Math.Abs(balance)), PageWidth - Margin - 16, 205, 24, semibold, balanceColor, SKTextAlign.Right);
    }

    private static float DrawSectionTable(SKCanvas canvas, GuideDraft guide, SKTypeface regular, SKTypeface semibold)
    {
        var rows = BuildRows(guide);
        DrawText(canvas, "DETALLE POR GALPÓN", Margin, 253, 11, semibold, Ink);
        DrawText(canvas, "Registro de peso y venta", PageWidth - Margin, 253, 7.3f, regular, Muted, SKTextAlign.Right);

        const float tableTop = 265;
        const float headerHeight = 19;
        var x = Margin;
        var widths = new[] { 55f, 90f, 48f, 62f, 62f, 62f, 144f };
        using (var headerFill = Fill(Soft))
            canvas.DrawRect(new SKRect(Margin, tableTop, PageWidth - Margin, tableTop + headerHeight), headerFill);

        var headers = new[] { "GALPÓN", "CATEGORÍA", "AVES", "TARA kg", "BRUTO kg", "NETO kg", "VENTA S/" };
        for (var column = 0; column < widths.Length; column++)
        {
            var alignRight = column >= 2;
            var textX = alignRight ? x + widths[column] - 5 : x + 5;
            DrawText(canvas, headers[column], textX, tableTop + 13, 6.8f, semibold, Muted, alignRight ? SKTextAlign.Right : SKTextAlign.Left);
            x += widths[column];
        }
        DrawLine(canvas, Margin, tableTop + headerHeight, PageWidth - Margin, tableTop + headerHeight, Rule, 0.8f);

        var rowHeight = rows.Count switch
        {
            <= 0 => 22f,
            <= 12 => 22f,
            <= 24 => 14.5f,
            _ => 10.2f
        };
        var fontSize = rows.Count > 24 ? 5.5f : rows.Count > 12 ? 7f : 8f;
        var detailFontSize = rows.Count > 24 ? 4.05f : rows.Count > 12 ? 5f : 5.8f;
        var y = tableTop + headerHeight;

        if (rows.Count == 0)
        {
            DrawText(canvas, "Sin detalle de pesaje registrado", Margin + 5, y + 15, 7.8f, regular, Muted);
            y += rowHeight;
        }
        else
        {
            for (var index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                var rowTop = y;
                if (index % 2 == 1)
                {
                    using var alternate = Fill(new SKColor(250, 251, 250));
                    canvas.DrawRect(new SKRect(Margin, rowTop, PageWidth - Margin, rowTop + rowHeight), alternate);
                }

                var baseline = rows.Count > 24 ? rowTop + 4.1f : rowTop + (rows.Count > 12 ? 6.8f : 10.4f);
                var rowValues = new[]
                {
                    row.Galpon,
                    row.Category,
                    row.Birds.ToString("N0", CultureInfo.GetCultureInfo("es-PE")),
                    Number(row.TareKg),
                    Number(row.GrossKg),
                    Number(row.NetKg),
                    Money(row.Sale)
                };
                x = Margin;
                for (var column = 0; column < widths.Length; column++)
                {
                    var alignRight = column >= 2;
                    var textX = alignRight ? x + widths[column] - 5 : x + 5;
                    DrawText(canvas, FitText(rowValues[column], widths[column] - 10, fontSize, regular), textX, baseline, fontSize, column == 6 ? semibold : regular, Ink, alignRight ? SKTextAlign.Right : SKTextAlign.Left);
                    x += widths[column];
                }

                var detailBaseline = rows.Count > 24 ? rowTop + 9f : rowTop + rowHeight - 1.4f;
                DrawText(canvas, FitText(row.WeighingDetails, ContentWidth - 10, detailFontSize, regular), Margin + 5, detailBaseline, detailFontSize, regular, Muted);
                DrawLine(canvas, Margin, rowTop + rowHeight, PageWidth - Margin, rowTop + rowHeight, Rule, 0.45f);
                y += rowHeight;
            }
        }

        return y;
    }

    private static void DrawSummaryAndPayments(SKCanvas canvas, GuideDraft guide, SKTypeface regular, SKTypeface semibold, float tableBottom)
    {
        var top = Math.Max(tableBottom + 14, 611);
        var sections = guide.Galpones.SelectMany(AllSections).ToList();
        var metrics = new (string Label, string Value)[]
        {
            ("AVES", GuideCalculator.TotalBirds(guide).ToString("N0", CultureInfo.GetCultureInfo("es-PE"))),
            ("PESO BRUTO", Number(sections.Sum(section => section.Tandas.Sum(row => row.GrossKg)))),
            ("TOTAL TARA", Number(sections.Sum(section => section.Taras.Sum(row => row.WeightKg)))),
            ("PESO NETO", Number(GuideCalculator.TotalNet(guide))),
            ("PROMEDIO", $"{GuideCalculator.GeneralAverage(guide):N1} kg/ave")
        };

        using (var fill = Fill(Soft))
            canvas.DrawRoundRect(new SKRect(Margin, top, PageWidth - Margin, top + 42), 5, 5, fill);

        var metricWidth = ContentWidth / metrics.Length;
        for (var index = 0; index < metrics.Length; index++)
        {
            var left = Margin + index * metricWidth + 9;
            DrawText(canvas, metrics[index].Label, left, top + 15, 6.2f, semibold, Muted);
            DrawText(canvas, metrics[index].Value, left, top + 31, 7.8f, semibold, Ink);
        }

        var financialTop = top + 58;
        var adjustmentTotal = GuideCalculator.AdjustmentTotal(guide);
        var chargeTotal = GuideCalculator.ChargesTotal(guide);
        var financialItems = new (string Label, string Amount)[]
        {
            ("Venta por lotes", Money(GuideCalculator.SaleTotal(guide))),
            ("Descuentos", $"−{Money(adjustmentTotal)}"),
            ("Cargos", $"+{Money(chargeTotal)}"),
            ("Pagos registrados", $"−{Money(GuideCalculator.PaymentsTotal(guide))}")
        };

        var itemWidth = ContentWidth / 2;
        for (var index = 0; index < financialItems.Length; index++)
        {
            var column = index % 2;
            var row = index / 2;
            var left = Margin + column * itemWidth;
            var baseline = financialTop + row * 17;
            DrawText(canvas, financialItems[index].Label, left, baseline, 7.2f, regular, Muted);
            DrawText(canvas, financialItems[index].Amount, left + itemWidth - 2, baseline, 8f, semibold, Ink, SKTextAlign.Right);
        }

        var adjustmentDetails = BuildShortDiscountDetails(guide);
        DrawText(canvas, "AJUSTES", Margin, financialTop + 37, 6.4f, semibold, Muted);
        DrawText(canvas, FitText(adjustmentDetails, ContentWidth - 57, 6.5f, regular), Margin + 57, financialTop + 37, 6.5f, regular, Ink);

        var methodAmounts = guide.Payments
            .Where(payment => payment.Amount != 0)
            .GroupBy(payment => payment.Method, StringComparer.Ordinal)
            .Select(group => $"{group.Key} {Money(group.Sum(payment => payment.Amount))}")
            .ToList();
        var methodText = methodAmounts.Count == 0 ? "Sin pagos registrados" : string.Join("   ·   ", methodAmounts);
        var paymentTop = financialTop + 52;
        DrawText(canvas, "MEDIOS DE PAGO", Margin, paymentTop, 6.4f, semibold, Muted);
        DrawText(canvas, FitText(methodText, ContentWidth, 7f, regular), Margin + 86, paymentTop, 7f, regular, Ink);

        DrawLine(canvas, Margin, 811, PageWidth - Margin, 811, Rule, 0.6f);
        DrawText(canvas, "Documento informativo de venta", Margin, 826, 6.8f, regular, Muted);
        DrawText(canvas, "Gracias por su compra", PageWidth - Margin, 826, 6.8f, regular, Muted, SKTextAlign.Right);
    }

    private static List<SectionRow> BuildRows(GuideDraft guide)
    {
        return guide.Galpones
            .SelectMany(galpon => AllSections(galpon).Select(section => new SectionEntry(galpon.Name, CategoryOf(galpon, section), section)))
            .GroupBy(entry => (entry.Galpon, entry.Category))
            .Select(group => new SectionRow(
                Clean(group.Key.Galpon, "—"),
                group.Key.Category,
                group.Sum(entry => entry.Section.TotalBirdsOverride ?? entry.Section.TotalBaskets * entry.Section.BirdsPerBasket),
                group.Sum(entry => entry.Section.Taras.Sum(row => row.WeightKg)),
                group.Sum(entry => entry.Section.Tandas.Sum(row => row.GrossKg)),
                group.Sum(entry => GuideCalculator.NetWeight(entry.Section)),
                group.Sum(entry => GuideCalculator.LotSaleAmount(entry.Section)),
                BuildWeighingDetails(group.Select(entry => entry.Section))))
            .OrderBy(row => row.Galpon, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(row => row.Category, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static string BuildWeighingDetails(IEnumerable<SexWeightDraft> sections)
    {
        var sectionList = sections.ToList();
        var tareValues = sectionList
            .SelectMany(section => section.Taras)
            .Where(row => row.WeightKg > 0)
            .OrderBy(row => row.Number)
            .Select(row => row.WeightKg)
            .ToList();
        var grossValues = sectionList
            .SelectMany(section => section.Tandas)
            .Where(row => row.GrossKg > 0)
            .OrderBy(row => row.Number)
            .Select(row => row.GrossKg)
            .ToList();
        var weighingCount = Math.Max(tareValues.Count, grossValues.Count);
        var previewLimit = weighingCount > 24 ? 8 : weighingCount > 12 ? 10 : 14;
        return $"Pesadas · T: {FormatSeries(tareValues, previewLimit)} · B: {FormatSeries(grossValues, previewLimit)}";
    }

    private static string FormatSeries(IReadOnlyList<decimal> values, int previewLimit)
    {
        if (values.Count == 0) return "—";
        var shown = values.Take(previewLimit).Select(value => value.ToString("0.0", CultureInfo.GetCultureInfo("es-PE")));
        var rest = values.Count > previewLimit ? $" +{values.Count - previewLimit}" : string.Empty;
        return string.Join(",", shown) + rest;
    }

    private static string BuildShortDiscountDetails(GuideDraft guide)
    {
        var details = guide.Adjustments
            .Where(adjustment => adjustment.Type is "Buche" or "Reposición")
            .Select(adjustment =>
            {
                var code = adjustment.Type == "Buche" ? "B" : "R";
                var quantity = adjustment.Quantity.ToString("0.##", CultureInfo.GetCultureInfo("es-PE"));
                var scope = adjustment.IsIndividual
                    ? $"{Clean(adjustment.Galpon, "Galpón")} {ShortSex(adjustment.Sex)}"
                    : "General";
                var weight = adjustment.KgPerUnit > 0 ? $" · {adjustment.KgPerUnit.ToString("0.00", CultureInfo.GetCultureInfo("es-PE"))} kg" : string.Empty;
                var amount = Money(GuideCalculator.AdjustmentAmount(guide, adjustment));
                return $"{code}{quantity} · {scope}{weight} · {amount}";
            })
            .ToList();

        return details.Count == 0 ? "Sin buche o reposición" : string.Join("   ·   ", details);
    }

    private static string ShortSex(string sex) => sex switch
    {
        "Machos" => "Macho",
        "Hembras" => "Hembra",
        "Mixto" => "Mixto",
        _ => sex
    };

    private static IEnumerable<SexWeightDraft> AllSections(GalponDraft galpon) =>
        Sections(galpon, "Machos")
            .Concat(Sections(galpon, "Hembras"))
            .Concat(Sections(galpon, "Mixto"));

    private static IEnumerable<SexWeightDraft> Sections(GalponDraft galpon, string sex)
    {
        var sections = sex switch
        {
            "Machos" => galpon.MachoSections ?? [],
            "Hembras" => galpon.HembraSections ?? [],
            "Mixto" => galpon.MixtoSections ?? [],
            _ => []
        };

        if (galpon.HasExplicitSections) return sections;
        if (sections.Count > 0) return sections;
        return [sex switch
        {
            "Machos" => galpon.Machos,
            "Hembras" => galpon.Hembras,
            _ => galpon.Mixtos
        }];
    }

    private static string CategoryOf(GalponDraft galpon, SexWeightDraft section)
    {
        if ((galpon.MachoSections ?? []).Any(item => item.SectionId == section.SectionId) || (!galpon.HasExplicitSections && section.SectionId == galpon.Machos.SectionId)) return "Machos";
        if ((galpon.HembraSections ?? []).Any(item => item.SectionId == section.SectionId) || (!galpon.HasExplicitSections && section.SectionId == galpon.Hembras.SectionId)) return "Hembras";
        return "Mixto";
    }

    private static SKTypeface LoadFont(SKFontStyle style)
    {
        if (style.Weight >= (int)SKFontStyleWeight.SemiBold)
            return SKTypeface.FromFamilyName("Arial", style);

        try
        {
            var fontUri = new Uri("pack://application:,,,/Assets/Fonts/PlusJakartaSans-Variable.ttf", UriKind.Absolute);
            var fontResource = Application.GetResourceStream(fontUri);
            if (fontResource is not null)
            {
                using (fontResource.Stream)
                    return SKTypeface.FromStream(fontResource.Stream) ?? SKTypeface.FromFamilyName("Arial", style);
            }
        }
        catch (InvalidOperationException)
        {
            // Fall back to a Windows system font when the app resource is unavailable.
        }
        return SKTypeface.FromFamilyName("Arial", style);
    }

    private static SKRect Contain(int sourceWidth, int sourceHeight, SKRect bounds)
    {
        var scale = Math.Min(bounds.Width / sourceWidth, bounds.Height / sourceHeight);
        var width = sourceWidth * scale;
        var height = sourceHeight * scale;
        var left = bounds.MidX - width / 2;
        var top = bounds.MidY - height / 2;
        return new SKRect(left, top, left + width, top + height);
    }

    private static string FitText(string value, float maxWidth, float size, SKTypeface typeface)
    {
        if (string.IsNullOrEmpty(value)) return value;
        using var paint = TextPaint(Ink);
        using var font = new SKFont(typeface, size) { Subpixel = true };
        if (font.MeasureText(value, paint) <= maxWidth) return value;

        const string ellipsis = "…";
        var length = value.Length;
        while (length > 0 && font.MeasureText(value[..length] + ellipsis, paint) > maxWidth)
            length--;
        return length == 0 ? ellipsis : value[..length].TrimEnd() + ellipsis;
    }

    private static void DrawText(SKCanvas canvas, string text, float x, float y, float size, SKTypeface typeface, SKColor color, SKTextAlign align = SKTextAlign.Left)
    {
        using var font = new SKFont(typeface, size) { Subpixel = true };
        using var paint = TextPaint(color);
        canvas.DrawText(text, x, y, align, font, paint);
    }

    private static SKPaint TextPaint(SKColor color) => new()
    {
        Color = color,
        IsAntialias = true
    };

    private static void DrawLine(SKCanvas canvas, float x1, float y1, float x2, float y2, SKColor color, float width)
    {
        using var paint = Stroke(color, width);
        canvas.DrawLine(x1, y1, x2, y2, paint);
    }

    private static SKPaint Fill(SKColor color) => new() { Color = color, IsAntialias = true, Style = SKPaintStyle.Fill };
    private static SKPaint Stroke(SKColor color, float width) => new() { Color = color, StrokeWidth = width, IsAntialias = true, Style = SKPaintStyle.Stroke };
    private static string Number(decimal value) => value.ToString("N1", CultureInfo.GetCultureInfo("es-PE"));
    private static string Money(decimal value) => $"S/ {value.ToString("N2", CultureInfo.GetCultureInfo("es-PE"))}";
    private static string Clean(string? value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    private sealed record SectionEntry(string Galpon, string Category, SexWeightDraft Section);
    private sealed record SectionRow(string Galpon, string Category, int Birds, decimal TareKg, decimal GrossKg, decimal NetKg, decimal Sale, string WeighingDetails);
}
