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
    public bool IndividualPaymentMode { get; set; }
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
    public SexWeightDraft Mixtos { get; set; } = new();
    public List<SexWeightDraft> MixtoSections { get; set; } = [];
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
    public bool IsQuantityOverridden { get; set; }
    public bool IsKgPerUnitOverridden { get; set; }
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
    public string AmountExpression { get; set; } = "";
    public bool IsIndividual { get; set; }
    public string Galpon { get; set; } = "";
    public string Sex { get; set; } = "";
    public Guid SectionId { get; set; }
}

public static class GuideCalculator
{
    public static decimal NetWeight(SexWeightDraft weight) =>
        weight.Tandas.Sum(row => row.GrossKg) - weight.Taras.Sum(row => row.WeightKg);

    public static decimal LotSaleAmount(SexWeightDraft weight) => NetWeight(weight) * weight.PricePerKg;

    public static decimal SaleTotal(GuideDraft guide) => guide.Galpones.Sum(galpon =>
        AllSections(galpon).Sum(section => NetWeight(section) * section.PricePerKg));

    public static decimal SectionSaleAmount(GuideDraft guide, Guid sectionId)
    {
        var section = guide.Galpones
            .SelectMany(AllSections)
            .FirstOrDefault(item => item.SectionId == sectionId);
        if (section is null) return 0;

        var sectionSale = LotSaleAmount(section);
        var individualDiscounts = guide.Adjustments
            .Where(adjustment => adjustment.IsIndividual && adjustment.SectionId == sectionId)
            .Sum(adjustment => AdjustmentEffect(guide, adjustment));
        var guideSale = SaleTotal(guide);
        var generalDiscounts = guide.Adjustments
            .Where(adjustment => !adjustment.IsIndividual)
            .Sum(adjustment => AdjustmentEffect(guide, adjustment));
        var allocatedGeneralDiscounts = guideSale == 0 ? 0 : generalDiscounts * sectionSale / guideSale;

        return sectionSale - individualDiscounts - allocatedGeneralDiscounts;
    }

    public static decimal GeneralAverage(GuideDraft guide)
    {
        var values = guide.Galpones
            .SelectMany(AllSections)
            .SelectMany(PromValues)
            .ToList();
        var birdCount = values.Sum(value => value.BirdCount);
        return birdCount == 0
            ? 0
            : values.Sum(value => value.Average * value.BirdCount) / birdCount;
    }

    public static decimal AdjustmentTotal(GuideDraft guide) => guide.Adjustments
        .Where(adjustment => adjustment.Type != "Cargo")
        .Sum(adjustment => AdjustmentAmount(guide, adjustment));

    public static decimal ChargesTotal(GuideDraft guide) => guide.Adjustments
        .Where(adjustment => adjustment.Type == "Cargo")
        .Sum(adjustment => AdjustmentAmount(guide, adjustment));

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
        SaleTotal(guide) - AdjustmentTotal(guide) + ChargesTotal(guide) - PaymentsTotal(guide);

    private static decimal AdjustmentEffect(GuideDraft guide, AdjustmentDraft adjustment)
    {
        var amount = AdjustmentAmount(guide, adjustment);
        return adjustment.Type == "Cargo" ? -amount : amount;
    }

    public static decimal TotalNet(GuideDraft guide) => guide.Galpones.Sum(galpon =>
        AllSections(galpon).Sum(NetWeight));

    public static int TotalBirds(GuideDraft guide) => guide.Galpones.Sum(galpon =>
        AllSections(galpon).Sum(section => section.TotalBirdsOverride ?? section.TotalBaskets * section.BirdsPerBasket));

    private static IEnumerable<SexWeightDraft> AllSections(GalponDraft galpon) =>
        Sections(galpon, "Machos")
            .Concat(Sections(galpon, "Hembras"))
            .Concat(Sections(galpon, "Mixto"));

    private static IEnumerable<SexWeightDraft> Sections(GalponDraft galpon, string sex)
    {
        var sections = sex switch
        {
            "Machos" => galpon.MachoSections,
            "Hembras" => galpon.HembraSections,
            "Mixto" => galpon.MixtoSections,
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

    private static IEnumerable<(decimal Average, int BirdCount)> PromValues(SexWeightDraft section)
    {
        if (section.TotalBaskets <= 0 || section.BirdsPerBasket <= 0) yield break;

        var tareTotal = section.Taras.Sum(row => row.WeightKg);
        foreach (var weighing in section.Tandas)
        {
            var basketCount = Math.Clamp(weighing.BasketCount, 0, 5);
            if (weighing.GrossKg <= 0 || basketCount <= 0) continue;

            var tareForThisBatch = tareTotal * basketCount / section.TotalBaskets;
            var netWeight = weighing.GrossKg - tareForThisBatch;
            if (netWeight <= 0) continue;

            var birdCount = section.BirdsPerBasket * basketCount;
            yield return (netWeight / birdCount, birdCount);
        }
    }
}
