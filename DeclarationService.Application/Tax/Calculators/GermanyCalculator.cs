using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax.Calculators;

public class GermanyCalculator : ICountryTaxCalculator
{
    // EUR-centric exchange rates (matches frontend DE config)
    private static readonly Dictionary<string, decimal> ExchangeRates = new()
    {
        ["EUR"] = 1m,
        ["PLN"] = 0.23m,
        ["USD"] = 0.92m,
        ["GBP"] = 1.17m,
        ["CZK"] = 0.04m,
        ["UAH"] = 0.022m,
        ["BGN"] = 0.51m
    };

    // 2025 EStG §32a thresholds
    private const decimal BasicAllowance       = 12096m;  // Grundfreibetrag
    private const decimal ZoneOneEnd           = 17443m;
    private const decimal ZoneTwoEnd           = 68480m;
    private const decimal ZoneThreeEnd         = 277826m;
    private const decimal SolidaritySurcharge  = 0.055m;
    private const decimal SoliThreshold        = 18130m;
    private const decimal InvestmentTaxRate    = 0.26375m;
    private const decimal EmploymentAllowance  = 1230m;
    private const decimal VoluntaryCapEUR      = 27566m;
    private const decimal DonationCapRatio     = 0.20m;
    private const decimal DisabilityDeduction  = 3700m;

    private static readonly HashSet<string> SelfInsuredCategories =
        new() { "FREELANCE", "BUSINESS", "RENT", "OTHER" };
    private static readonly HashSet<string> SpecialCategories =
        new() { "DIVIDEND", "INTEREST", "PROPERTY_SALE" };

    public bool CanHandle(string countryCode) =>
        string.Equals(countryCode, "DE", StringComparison.OrdinalIgnoreCase);

    public TaxCalculationResult Calculate(TaxProfile profile)
    {
        var breakdown = new List<CalculationBreakdownItem>();
        var currencyBreakdown = new Dictionary<string, decimal>();

        decimal totalIncomeEUR = 0m, taxPaidEUR = 0m;
        decimal specialBaseEUR = 0m, regularIncomeEUR = 0m, employmentIncomeEUR = 0m;

        foreach (var income in profile.Incomes)
        {
            var pm = GetPeriodMultiplier(income.Period, income.MonthsActive);
            var annualAmount = income.GrossAmount * pm;
            var grossEUR = annualAmount * GetRate(income.Currency);
            totalIncomeEUR += grossEUR;
            taxPaidEUR += income.TaxWithheld * pm * GetRate(income.Currency);

            var curr = income.Currency ?? "EUR";
            currencyBreakdown[curr] = currencyBreakdown.GetValueOrDefault(curr) + annualAmount;

            if (SpecialCategories.Contains(income.Category))
                specialBaseEUR += grossEUR;
            else
            {
                regularIncomeEUR += grossEUR;
                if (income.Category == "EMPLOYMENT") employmentIncomeEUR += grossEUR;
            }
        }

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "income", Label = "Total gross income",
            Amount = totalIncomeEUR, Currency = "EUR",
            Note = "Converted from all declared currencies."
        });

        // Social insurance (self-insured: split contributions 55/45)
        var hasSelfInsured = profile.IsSelfInsured == "YES" ||
            profile.Incomes.Any(i => SelfInsuredCategories.Contains(i.Category));
        decimal socialSecurityEUR = 0m, healthInsuranceEUR = 0m;
        if (hasSelfInsured)
        {
            var paid = Math.Max(0m, profile.SocialInsurance?.ContributionsPaidInPL ?? 0m);
            socialSecurityEUR = paid * 0.55m;
            healthInsuranceEUR = paid * 0.45m;
            if (paid > 0)
            {
                breakdown.Add(new CalculationBreakdownItem { Section = "social", Label = "Social contribution", Amount = socialSecurityEUR, Base = paid, Rate = 0.55m, Currency = "EUR" });
                breakdown.Add(new CalculationBreakdownItem { Section = "social", Label = "Health contribution", Amount = healthInsuranceEUR, Base = paid, Rate = 0.45m, Currency = "EUR" });
            }
        }

        var empAllowance = employmentIncomeEUR > 0m ? EmploymentAllowance : 0m;
        var preDeductionTaxable = Math.Max(0m, regularIncomeEUR - socialSecurityEUR - healthInsuranceEUR - empAllowance);
        var deductions = CalculateDeductions(profile, preDeductionTaxable);
        var appliedDeduction = Math.Min(preDeductionTaxable, deductions.Total);
        var taxableRegularEUR = Math.Max(0m, preDeductionTaxable - appliedDeduction);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "deduction", Label = "Employment allowance / deductions",
            Amount = appliedDeduction, Base = preDeductionTaxable, Currency = "EUR"
        });

        var regularTaxEUR = ProgressiveTax(taxableRegularEUR);
        var soliEUR = regularTaxEUR > SoliThreshold ? (regularTaxEUR - SoliThreshold) * SolidaritySurcharge : 0m;
        var investmentTaxEUR = specialBaseEUR * InvestmentTaxRate;

        breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Progressive income tax", Amount = regularTaxEUR, Base = taxableRegularEUR, Currency = "EUR" });
        if (soliEUR > 0)
            breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Solidarity surcharge", Amount = soliEUR, Base = regularTaxEUR, Rate = SolidaritySurcharge, Currency = "EUR" });
        if (investmentTaxEUR > 0)
            breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Investment income tax (Abgeltungssteuer)", Amount = investmentTaxEUR, Base = specialBaseEUR, Rate = InvestmentTaxRate, Currency = "EUR" });

        var estimatedTaxEUR = regularTaxEUR + soliEUR + investmentTaxEUR;
        var remaining = estimatedTaxEUR - taxPaidEUR;
        var overpayment = remaining < 0m ? Math.Abs(remaining) : 0m;
        var remainingTaxEUR = Math.Max(0m, remaining);

        breakdown.Add(new CalculationBreakdownItem { Section = "payment", Label = "Tax already paid / withheld", Amount = taxPaidEUR, Currency = "EUR" });
        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "summary", Label = "Final tax due", Amount = remainingTaxEUR, Currency = "EUR",
            Note = overpayment > 0m ? $"Overpayment: {overpayment:F2} EUR" : null
        });

        return new TaxCalculationResult
        {
            CountryCode = "DE",
            Currency = "EUR",
            TotalIncomeBGN = totalIncomeEUR,
            SocialSecurityBGN = socialSecurityEUR,
            HealthInsuranceBGN = healthInsuranceEUR,
            TotalTaxableIncomeBGN = taxableRegularEUR + specialBaseEUR,
            EstimatedTaxBGN = estimatedTaxEUR,
            TaxPaidBGN = taxPaidEUR,
            RemainingTaxBGN = remainingTaxEUR,
            Overpayment = overpayment,
            CurrencyBreakdown = currencyBreakdown,
            Deductions = new DeductionsBreakdown
            {
                Children = 0m, Disability = deductions.Disability, Mortgage = 0m,
                Education = 0m, Voluntary = deductions.Voluntary,
                Donations = deductions.Donations, Renovation = 0m, Total = appliedDeduction
            },
            DividendTax = investmentTaxEUR,
            RentTax = 0m, InterestTax = 0m, PropertySaleTax = 0m, EarlyFilingDiscount = 0m,
            FinalTaxDue = remainingTaxEUR,
            CalculationConfidence = new CalculationConfidenceResult { Level = "HIGH" },
            Breakdown = breakdown
        };
    }

    // EStG §32a 2025 — polynomial formula (matches frontend de/calculations.ts exactly)
    private static decimal ProgressiveTax(decimal baseAmount)
    {
        var b = Math.Max(0m, baseAmount);
        if (b <= BasicAllowance) return 0m;

        if (b <= ZoneOneEnd)
        {
            var y = (b - BasicAllowance) / 10000m;
            return (979.18m * y + 1400m) * y;
        }

        var taxAtB2 = (decimal)((double)((979.18m * ((ZoneOneEnd - BasicAllowance) / 10000m)) + 1400m) * (double)((ZoneOneEnd - BasicAllowance) / 10000m));

        if (b <= ZoneTwoEnd)
        {
            var z = (b - ZoneOneEnd) / 10000m;
            return (192.59m * z + 2397m) * z + taxAtB2;
        }

        var taxAtB3 = (decimal)((double)((192.59m * ((ZoneTwoEnd - ZoneOneEnd) / 10000m)) + 2397m) * (double)((ZoneTwoEnd - ZoneOneEnd) / 10000m)) + taxAtB2;
        var c3 = 0.42m * ZoneTwoEnd - taxAtB3;

        if (b <= ZoneThreeEnd)
            return 0.42m * b - c3;

        var taxAtB4 = 0.42m * ZoneThreeEnd - c3;
        var c4 = 0.45m * ZoneThreeEnd - taxAtB4;
        return 0.45m * b - c4;
    }

    private static (decimal Disability, decimal Voluntary, decimal Donations, decimal Total)
        CalculateDeductions(TaxProfile profile, decimal taxableIncome)
    {
        var donations = Math.Min(
            profile.Deductions.Donations.Sum(d => Math.Max(0m, d.Amount)),
            Math.Max(0m, taxableIncome) * DonationCapRatio);

        var voluntary = Math.Min(
            Math.Max(0m, profile.Deductions.VoluntaryContributions.Pension) +
            Math.Max(0m, profile.Deductions.VoluntaryContributions.Health),
            VoluntaryCapEUR);

        var disability = 0m;
        if (profile.Deductions.HasDisability && (profile.Deductions.DisabilityPercentage ?? 0) >= 50)
            disability = DisabilityDeduction;

        var total = donations + voluntary + disability;
        return (disability, voluntary, donations, total);
    }

    private static decimal GetRate(string? currency) =>
        ExchangeRates.TryGetValue(currency ?? "EUR", out var r) ? r : 1m;

    private static decimal GetPeriodMultiplier(string? period, int? monthsActive) =>
        period == "MONTH" ? Math.Min(12, Math.Max(1, monthsActive ?? 12)) : 1m;
}
