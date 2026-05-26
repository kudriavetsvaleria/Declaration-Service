using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax.Calculators;

public class SpainCalculator : ICountryTaxCalculator
{
    // State-level progressive brackets (tramo estatal)
    private static readonly (decimal From, decimal To, decimal Rate)[] StateBrackets =
    {
        (0m,     12450m,  0.19m),
        (12450m, 20200m,  0.24m),
        (20200m, 35200m,  0.30m),
        (35200m, 60000m,  0.37m),
        (60000m, decimal.MaxValue, 0.45m)
    };

    // Savings income brackets (rentas del ahorro) — year-specific.
    // 2023 LFI added 27%/28% top brackets for amounts above 200k/300k EUR.
    // Source: AEAT / Ley de PGE 2023.
    private static (decimal From, decimal To, decimal Rate)[] GetSavingsBrackets(int taxYear)
    {
        if (taxYear >= 2023)
            return new (decimal, decimal, decimal)[]   // 2023+: 5 brackets
            {
                (0m,      6000m,   0.19m),
                (6000m,   50000m,  0.21m),
                (50000m,  200000m, 0.23m),
                (200000m, 300000m, 0.27m),
                (300000m, decimal.MaxValue, 0.28m)
            };
        return new (decimal, decimal, decimal)[]       // ≤2022: 4 brackets (max 26%)
        {
            (0m,      6000m,   0.19m),
            (6000m,   50000m,  0.21m),
            (50000m,  200000m, 0.23m),
            (200000m, decimal.MaxValue, 0.26m)
        };
    }

    // Regional brackets per autonomous community (tramo autonómico, 2024)
    private static readonly Dictionary<string, (decimal From, decimal To, decimal Rate)[]> RegionalBrackets = new()
    {
        ["MAD"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12450m, 0.090m), (12450m, 17707m, 0.095m), (17707m, 33007m, 0.100m),
            (33007m, 53407m, 0.110m), (53407m, decimal.MaxValue, 0.125m)
        },
        ["CAT"] = new (decimal, decimal, decimal)[]
        {
            (0m, 17707m, 0.105m), (17707m, 33007m, 0.120m), (33007m, 53407m, 0.140m),
            (53407m, 90000m, 0.155m), (90000m, 120000m, 0.185m),
            (120000m, 175000m, 0.215m), (175000m, decimal.MaxValue, 0.255m)
        },
        ["AND"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12450m, 0.095m), (12450m, 20200m, 0.120m), (20200m, 35200m, 0.140m),
            (35200m, 60000m, 0.185m), (60000m, decimal.MaxValue, 0.225m)
        },
        ["VAL"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12450m, 0.100m), (12450m, 20200m, 0.125m), (20200m, 35200m, 0.155m),
            (35200m, 60000m, 0.195m), (60000m, 120000m, 0.235m),
            (120000m, decimal.MaxValue, 0.250m)
        },
        ["GAL"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12450m, 0.095m), (12450m, 20200m, 0.120m), (20200m, 35200m, 0.140m),
            (35200m, 60000m, 0.185m), (60000m, decimal.MaxValue, 0.225m)
        },
        ["ARA"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12450m, 0.100m), (12450m, 15320m, 0.120m), (15320m, 19291m, 0.140m),
            (19291m, 34360m, 0.165m), (34360m, 57614m, 0.200m),
            (57614m, decimal.MaxValue, 0.250m)
        },
        ["AST"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12450m, 0.100m), (12450m, 17707m, 0.120m), (17707m, 33007m, 0.140m),
            (33007m, 53407m, 0.185m), (53407m, 70000m, 0.215m),
            (70000m, 90000m, 0.225m), (90000m, decimal.MaxValue, 0.250m)
        },
        ["CAN"] = new (decimal, decimal, decimal)[]
        {
            (0m, 13050m, 0.090m), (13050m, 17707m, 0.115m), (17707m, 33007m, 0.140m),
            (33007m, 53407m, 0.185m), (53407m, decimal.MaxValue, 0.235m)
        },
        ["BAL"] = new (decimal, decimal, decimal)[]
        {
            (0m, 10000m, 0.095m), (10000m, 18000m, 0.115m), (18000m, 30000m, 0.145m),
            (30000m, 48000m, 0.195m), (48000m, 70000m, 0.225m),
            (70000m, 100000m, 0.235m), (100000m, decimal.MaxValue, 0.245m)
        },
        ["MUR"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12450m, 0.095m), (12450m, 20200m, 0.115m), (20200m, 35200m, 0.140m),
            (35200m, 60000m, 0.190m), (60000m, decimal.MaxValue, 0.235m)
        }
    };

    private static readonly Dictionary<string, string> CommunityNames = new()
    {
        ["MAD"] = "Comunidad de Madrid", ["CAT"] = "Cataluña", ["AND"] = "Andalucía",
        ["VAL"] = "Comunitat Valenciana", ["GAL"] = "Galicia", ["ARA"] = "Aragón",
        ["AST"] = "Asturias", ["CAN"] = "Canarias", ["BAL"] = "Illes Balears", ["MUR"] = "Región de Murcia"
    };

    private const decimal EmploymentAllowance = 2000m;
    private const decimal PersonalAllowance   = 5550m;
    private const decimal VoluntaryCap        = 1500m;
    private const decimal DonationCapRatio    = 0.15m;

    private static readonly HashSet<string> SpecialCategories =
        new() { "DIVIDEND", "INTEREST", "PROPERTY_SALE" };

    public string BaseCurrency => "EUR";

    public bool CanHandle(string countryCode) =>
        string.Equals(countryCode, "ES", StringComparison.OrdinalIgnoreCase);

    public TaxCalculationResult Calculate(TaxProfile profile, Dictionary<string, decimal> exchangeRates)
    {
        var breakdown = new List<CalculationBreakdownItem>();
        var currencyBreakdown = new Dictionary<string, decimal>();
        var yearFraction = GetResidenceFraction(profile, profile.ResidencePeriods.FirstOrDefault()?.Country ?? "ES");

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

        var empAllowance = employmentIncomeEUR > 0m ? EmploymentAllowance : 0m;
        var preDeductionTaxable = Math.Max(0m, regularIncomeEUR - empAllowance - PersonalAllowance);
        var deductions = CalculateDeductions(profile, preDeductionTaxable);
        var appliedDeduction = Math.Min(preDeductionTaxable, deductions.Total);
        var taxableRegularEUR = Math.Max(0m, preDeductionTaxable - appliedDeduction);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "deduction", Label = "Employment expense allowance / personal allowance / deductions",
            Amount = appliedDeduction, Base = preDeductionTaxable, Currency = "EUR"
        });

        var stateTaxEUR    = ApplyBrackets(taxableRegularEUR, StateBrackets);
        var savingsTaxEUR  = ApplyBrackets(specialBaseEUR, GetSavingsBrackets(profile.TaxYear));

        var community     = profile.AutonomousCommunity ?? "";
        var communityName = CommunityNames.TryGetValue(community, out var cn) ? cn : community;
        var hasRegional   = RegionalBrackets.TryGetValue(community, out var regBrackets);
        var regionalTaxEUR = hasRegional ? ApplyBrackets(taxableRegularEUR, regBrackets!) : 0m;

        var stateNote = hasRegional
            ? $"State tramo estatal for {communityName}."
            : "State tramo estatal only. Select autonomous community for combined IRPF total.";

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "tax", Label = "IRPF — state portion (tramo estatal)",
            Amount = stateTaxEUR, Base = taxableRegularEUR, Currency = "EUR", Note = stateNote
        });

        if (hasRegional)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "tax", Label = $"IRPF — regional portion ({communityName})",
                Amount = regionalTaxEUR, Base = taxableRegularEUR, Currency = "EUR",
                Note = $"Tramo autonómico for {communityName} (2024 rates)."
            });
        else
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "tax", Label = "IRPF — regional portion (tramo autonómico)",
                Amount = 0m, Base = taxableRegularEUR, Currency = "EUR",
                Note = "No autonomous community selected. Choose your community to compute the regional portion."
            });

        if (savingsTaxEUR > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "tax", Label = "Savings tax (rentas del ahorro)",
                Amount = savingsTaxEUR, Base = specialBaseEUR, Currency = "EUR"
            });

        var estimatedTaxEUR = stateTaxEUR + regionalTaxEUR + savingsTaxEUR;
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
            CountryCode = "ES",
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
            DividendTax = savingsTaxEUR,
            RentTax = 0m, InterestTax = 0m, PropertySaleTax = 0m, EarlyFilingDiscount = 0m,
            FinalTaxDue = remainingTaxEUR,
            CalculationConfidence = new CalculationConfidenceResult { Level = "HIGH" },
            Breakdown = breakdown
        };
    }

    private static decimal ApplyBrackets(decimal amount, (decimal From, decimal To, decimal Rate)[] brackets)
    {
        var b = Math.Max(0m, amount);
        var tax = 0m;
        foreach (var (from, to, rate) in brackets)
        {
            if (b <= from) break;
            var upper = to == decimal.MaxValue ? b : to;
            var slice = Math.Min(b, upper) - from;
            if (slice > 0m) tax += slice * rate;
        }
        return Math.Max(0m, tax);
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
            if (pct >= 75) disability = 9000m;
            else if (pct >= 33) disability = 3000m;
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
