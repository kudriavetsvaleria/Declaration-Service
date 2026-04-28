namespace DeclarationService.Domain.Tax;

public class CalculationBreakdownItem
{
    public string Section { get; set; } = ""; // income|social|deduction|tax|credit|payment|fop|summary
    public string Label { get; set; } = "";
    public decimal Amount { get; set; }
    public decimal? Rate { get; set; }
    public decimal? Base { get; set; }
    public string? Currency { get; set; }
    public string? Note { get; set; }
}
