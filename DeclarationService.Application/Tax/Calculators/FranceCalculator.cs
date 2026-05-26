using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax.Calculators;

public class FranceCalculator : ICountryTaxCalculator
{
    // FR income tax brackets by tax year (income earned in that year, filed the following spring).
    // Sources: Loi de finances 2023/2024/2025 — indexed annually for inflation.
    private static (decimal From, decimal To, decimal Rate)[] GetBrackets(int taxYear) => taxYear switch
    {
        >= 2024 => new (decimal, decimal, decimal)[]   // LFI 2025: +1.8% vs 2023 income
        {
            (0m,      11497m,  0.00m),
            (11497m,  29315m,  0.11m),
            (29315m,  83823m,  0.30m),
            (83823m,  180294m, 0.41m),
            (180294m, decimal.MaxValue, 0.45m)
        },
        2023 => new (decimal, decimal, decimal)[]      // LFI 2024: +4.8% vs 2022 income
        {
            (0m,      11294m,  0.00m),
            (11294m,  28797m,  0.11m),
            (28797m,  82341m,  0.30m),
            (82341m,  177106m, 0.41m),
            (177106m, decimal.MaxValue, 0.45m)
        },
        _ => new (decimal, decimal, decimal)[]         // LFI 2023 (2022 and earlier income): +5.4%
        {
            (0m,      10777m,  0.00m),
            (10777m,  27478m,  0.11m),
            (27478m,  78570m,  0.30m),
            (78570m,  168994m, 0.41m),
            (168994m, decimal.MaxValue, 0.45m)
        }
    };

    // PFU (Prélèvement Forfaitaire Unique): 12.8% IR + 17.2% PS = 30% through 2024.
    private static decimal GetFlatInvestmentRate(int taxYear) => taxYear >= 2025 ? 0.314m : 0.30m;
    private const decimal DonationCapRatio   = 0.20m;
    private const decimal VoluntaryCap       = 12000m;
    private const decimal SalaryAllowanceMin = 504m;
    private const decimal SalaryAllowanceMax = 14171m;

    private static readonly HashSet<string> SpecialCategories =
        new() { "DIVIDEND", "INTEREST", "PROPERTY_SALE" };

    public string BaseCurrency => "EUR";

    public bool CanHandle(string countryCode) =>
        string.Equals(countryCode, "FR", StringComparison.OrdinalIgnoreCase);

    public TaxCalculationResult Calculate(TaxProfile profile, Dictionary<string, decimal> exchangeRates)
    {
        var breakdown = new List<CalculationBreakdownItem>();
        var currencyBreakdown = new Dictionary<string, decimal>();
        var yearFraction = GetResidenceFraction(profile, profile.ResidencePeriods.FirstOrDefault()?.Country ?? "FR");

        decimal totalIncomeEUR = 0m, taxPaidEUR = 0m;
        decimal specialBaseEUR = 0m, regularIncomeEUR = 0m, employmentIncomeEUR = 0m;

        foreach (var income in profile.Incomes)
        {
            var pm = GetPeriodMultiplier(income.Period, income.MonthsActive, yearFraction);
            var annualAmount = income.GrossAmount * pm;
            var grossEUR = annualAmount * GetRate(income.Currency, exchangeRates);
            totalIncomeEUR += grossEUR;
            taxPaidEUR += income.TaxWithheld * pm * GetRate(income.Currency, exchangeRates);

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

        // Salary expense allowance (abattement pour frais professionnels): 10% capped
        var salaryAllowance = employmentIncomeEUR > 0m
            ? Math.Min(Math.Max(employmentIncomeEUR * 0.1m, SalaryAllowanceMin), SalaryAllowanceMax)
            : 0m;

        var preDeductionTaxable = Math.Max(0m, regularIncomeEUR - salaryAllowance);
        var deductions = CalculateDeductions(profile, preDeductionTaxable);
        var appliedDeduction = Math.Min(preDeductionTaxable, deductions.Total);
        var taxableRegularEUR = Math.Max(0m, preDeductionTaxable - appliedDeduction);

        // Family quotient (quotient familial)
        var parts = Math.Max(1m, FamilyParts(profile));

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "deduction", Label = "Salary expense allowance / deductions / family quotient",
            Amount = appliedDeduction, Base = preDeductionTaxable, Currency = "EUR",
            Note = $"Family parts: {parts:F2}."
        });

        // Progressive tax on income-per-part, then multiply back
        var regularTaxEUR = ProgressiveTax(taxableRegularEUR / parts, profile.TaxYear) * parts;
        var investmentTaxEUR = specialBaseEUR * GetFlatInvestmentRate(profile.TaxYear);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "tax", Label = "Progressive income tax",
            Amount = regularTaxEUR, Base = taxableRegularEUR / parts, Currency = "EUR",
            Note = $"Calculated using {parts:F2} family parts."
        });
        if (investmentTaxEUR > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "tax", Label = "Investment income tax (PFU)",
                Amount = investmentTaxEUR, Base = specialBaseEUR, Rate = GetFlatInvestmentRate(profile.TaxYear), Currency = "EUR"
            });

        var estimatedTaxEUR = regularTaxEUR + investmentTaxEUR;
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
            CountryCode = "FR",
            Currency = "EUR",
            TotalIncomeBGN = totalIncomeEUR,
            SocialSecurityBGN = 0m,
            HealthInsuranceBGN = 0m,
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

    private static decimal ProgressiveTax(decimal baseAmount, int taxYear)
    {
        var b = Math.Max(0m, baseAmount);
        var tax = 0m;
        foreach (var (from, to, rate) in GetBrackets(taxYear))
        {
            if (b <= from) break;
            var upper = to == decimal.MaxValue ? b : to;
            var slice = Math.Min(b, upper) - from;
            if (slice > 0m) tax += slice * rate;
        }
        return Math.Max(0m, tax);
    }

    // Quotient familial — number of fiscal parts
    private static decimal FamilyParts(TaxProfile profile)
    {
        var childrenCount = profile.Deductions.Children.Count;
        var childParts = childrenCount <= 2 ? childrenCount * 0.5m : 1m + (childrenCount - 2);

        return profile.FilingMode switch
        {
            "JOINT_SPOUSE"  => 2m + childParts,
            "SINGLE_PARENT" => 1.5m + childParts,
            _               => 1m + childParts
        };
    }

    private static (decimal Disability, decimal Voluntary, decimal Donations, decimal Total)
        CalculateDeductions(TaxProfile profile, decimal taxableIncome)
    {
        var donations = Math.Min(
            profile.Deductions.Donations.Sum(d => Math.Max(0m, d.Amount)),
            Math.Max(0m, taxableIncome) * DonationCapRatio);

        var voluntary = Math.Min(
            Math.Max(0m, profile.Deductions.VoluntaryContributions.Pension),
            VoluntaryCap);

        var disability = 0m;
        if (profile.Deductions.HasDisability)
        {
            var pct = profile.Deductions.DisabilityPercentage ?? 0;
            if (pct >= 80)
                disability = Math.Max(taxableIncome * 0.20m, 5400m);
            else if (pct >= 50)
                disability = Math.Max(taxableIncome * 0.10m, 2700m);
        }

        var total = donations + voluntary + disability;
        return (disability, voluntary, donations, total);
    }

    private static decimal GetRate(string? currency, Dictionary<string, decimal> rates) =>
        rates.TryGetValue(currency ?? "EUR", out var r) ? r : 1m;

    private static decimal GetPeriodMultiplier(string? period, int? monthsActive, decimal yearFraction = 1m) =>
        period == "MONTH" ? Math.Min(12, Math.Max(1, monthsActive ?? 12)) : yearFraction;

    private static decimal GetResidenceFraction(TaxProfile profile, string countryCode)
    {
        var cc = countryCode.ToUpperInvariant();
        var days = 0;
        foreach (var p in profile.ResidencePeriods)
        {
            if (!string.Equals(p.Country, cc, StringComparison.OrdinalIgnoreCase)) continue;
            if (!DateTime.TryParse(p.Start, out var start) || !DateTime.TryParse(p.End, out var end)) continue;
            days += Math.Max(0, (end - start).Days + 1);
        }
        var daysInYear = DateTime.IsLeapYear(profile.TaxYear) ? 366m : 365m;
        return Math.Min(1m, Math.Max(0m, days / daysInYear));
    }
}
