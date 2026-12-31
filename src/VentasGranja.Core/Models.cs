namespace VentasGranja.Core;

public sealed class GuideDraft
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string GuideNumber { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public List<GalponDraft> Galpones { get; set; } = [];
    public List<AdjustmentDraft> Adjustments { get; set; } = [];
    public List<PaymentDraft> Payments { get; set; } = [];
    public bool SectionDiscountMode { get; set; }
    public bool PricesCopiedFromMachos { get; set; }
    public bool IsConfirmed { get; set; }
}

public sealed class GalponDraft
{
    public string Name { get; set; } = "";
    public SexWeightDraft Machos { get; set; } = new();
    public SexWeightDraft Hembras { get; set; } = new();
    public List<SexWeightDraft> MachoSections { get; set; } = [];
    public List<SexWeightDraft> HembraSections { get; set; } = [];
    public bool HasExplicitSections { get; set; }
}

public sealed class SexWeightDraft
{
    public Guid SectionId { get; set; } = Guid.NewGuid();
    public decimal PricePerKg { get; set; }
    public int TotalBaskets { get; set; }
    public int BirdsPerBasket { get; set; } = 8;
    public int? TotalBirdsOverride { get; set; }
    public List<TareDraft> Taras { get; set; } = [];
    public List<GrossBatchDraft> Tandas { get; set; } = [];
}

public sealed class TareDraft
{
    public int Number { get; set; }
    public decimal WeightKg { get; set; }
    public int Birds { get; set; }
}

public sealed class GrossBatchDraft
{
    public int Number { get; set; }
    public int BasketCount { get; set; } = 5;
    public decimal GrossKg { get; set; }
}

public sealed class AdjustmentDraft
{
    public string Type { get; set; } = "";
    public string Galpon { get; set; } = "";
    public string Sex { get; set; } = "";
    public Guid SectionId { get; set; }
    public string SectionTitle { get; set; } = "";
    public bool IsIndividual { get; set; }
    public bool IsAmountOverridden { get; set; }
    public decimal Quantity { get; set; }
    public decimal KgPerUnit { get; set; }
    public decimal ManualAmount { get; set; }
    public string Reason { get; set; } = "";
}

public sealed class PaymentDraft
{
    public string Method { get; set; } = "Efectivo";
    public decimal Amount { get; set; }
}

public static class GuideCalculator
{
    public static decimal NetWeight(SexWeightDraft weight) =>
        weight.Tandas.Sum(row => row.GrossKg) - weight.Taras.Sum(row => row.WeightKg);

    public static decimal LotSaleAmount(SexWeightDraft weight) => NetWeight(weight) * weight.PricePerKg;

    public static decimal SaleTotal(GuideDraft guide) => guide.Galpones.Sum(galpon =>
        Sections(galpon, "Machos").Concat(Sections(galpon, "Hembras"))
            .Sum(section => NetWeight(section) * section.PricePerKg));

    public static decimal AdjustmentTotal(GuideDraft guide) => guide.Adjustments.Sum(adjustment =>
        AdjustmentAmount(guide, adjustment));

    public static decimal AdjustmentAmount(GuideDraft guide, AdjustmentDraft adjustment)
    {
        if (adjustment.IsAmountOverridden)
            return adjustment.ManualAmount;

        decimal pricePerKg;
        if (!adjustment.IsIndividual)
        {
            var netWeight = TotalNet(guide);
            pricePerKg = netWeight == 0 ? 0 : SaleTotal(guide) / netWeight;
        }
        else
        {
            var galpon = guide.Galpones.FirstOrDefault(item => item.Name == adjustment.Galpon);
            if (galpon is null) return 0;
            var weight = Sections(galpon, adjustment.Sex)
                .FirstOrDefault(section => section.SectionId == adjustment.SectionId)
                ?? Sections(galpon, adjustment.Sex).FirstOrDefault();
            if (weight is null) return 0;
            pricePerKg = weight.PricePerKg;
        }

        return adjustment.Quantity * adjustment.KgPerUnit * pricePerKg;
    }

    public static decimal PaymentsTotal(GuideDraft guide) => guide.Payments.Sum(payment => payment.Amount);

    public static decimal Balance(GuideDraft guide) =>
        SaleTotal(guide) - AdjustmentTotal(guide) - PaymentsTotal(guide);

    public static decimal TotalNet(GuideDraft guide) => guide.Galpones.Sum(galpon =>
        Sections(galpon, "Machos").Concat(Sections(galpon, "Hembras")).Sum(NetWeight));

    public static int TotalBirds(GuideDraft guide) => guide.Galpones.Sum(galpon =>
        Sections(galpon, "Machos").Concat(Sections(galpon, "Hembras"))
            .Sum(section => section.TotalBirdsOverride ?? section.TotalBaskets * section.BirdsPerBasket));

    private static IEnumerable<SexWeightDraft> Sections(GalponDraft galpon, string sex)
    {
        var sections = sex == "Machos" ? galpon.MachoSections : galpon.HembraSections;
        if (galpon.HasExplicitSections) return sections;
        if (sections.Count > 0) return sections;
        return [sex == "Machos" ? galpon.Machos : galpon.Hembras];
    }
}
