namespace DeclarationService.Domain.Tax;

public class TaxCalculationResult
{
    public string CountryCode { get; set; } = "";
    public string Currency { get; set; } = "BGN";

    // Named with BGN suffix to match the TypeScript TaxCalculationResult interface
    // (Poland calculator populates these with PLN values using the same field names)
    public decimal TotalIncomeBGN { get; set; }
    public decimal SocialSecurityBGN { get; set; }
    public decimal HealthInsuranceBGN { get; set; }
    public decimal TotalTaxableIncomeBGN { get; set; }
    public decimal EstimatedTaxBGN { get; set; }
    public decimal TaxPaidBGN { get; set; }
    public decimal RemainingTaxBGN { get; set; }
    public decimal Overpayment { get; set; }

    public Dictionary<string, decimal> CurrencyBreakdown { get; set; } = new();
    public DeductionsBreakdown Deductions { get; set; } = new();

    public decimal DividendTax { get; set; }
    public decimal RentTax { get; set; }
    public decimal InterestTax { get; set; }
    public decimal PropertySaleTax { get; set; }
    public decimal EarlyFilingDiscount { get; set; }
    public decimal FinalTaxDue { get; set; }

    public CalculationConfidenceResult CalculationConfidence { get; set; } = new();
    public List<CalculationBreakdownItem> Breakdown { get; set; } = new();
}

public class DeductionsBreakdown
{
    public decimal Children { get; set; }
    public decimal Disability { get; set; }
    public decimal Mortgage { get; set; }
    public decimal Education { get; set; }
    public decimal Voluntary { get; set; }
    public decimal Donations { get; set; }
    public decimal Renovation { get; set; }
    public decimal Total { get; set; }
}

public class CalculationConfidenceResult
{
    public string Level { get; set; } = "HIGH";
    public List<string> Warnings { get; set; } = new();
}
