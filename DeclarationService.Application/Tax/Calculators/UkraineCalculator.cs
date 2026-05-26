using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax.Calculators;

public class UkraineCalculator : ICountryTaxCalculator
{
    private const decimal StandardPit             = 0.18m;
    private const decimal MilitaryLevyBefore2025  = 0.015m;
    private const decimal MilitaryLevyFrom2025    = 0.05m;
    private const decimal DividendResident        = 0.05m;
    private const decimal DividendNonResident     = 0.09m;
    private const decimal InterestRate            = 0.18m;
    private const decimal PropertySecondSale      = 0.05m;
    private const decimal PropertyThirdAndMore    = 0.18m;
    private const decimal DonationCapRatio        = 0.04m;
    private const decimal DisabilityDeduction     = 18000m;
    private const decimal UscMonthly              = 1760m;

    // FOP group 1
    private const decimal Fop1RevenueLimit        = 1336000m;
    private const decimal Fop1SingleTaxMonthly    = 800m;
    private const decimal Fop1MilitaryMonthly     = 800m;

    // FOP group 2
    private const decimal Fop2RevenueLimit        = 6672000m;
    private const decimal Fop2SingleTaxMonthly    = 1600m;
    private const decimal Fop2MilitaryMonthly     = 800m;

    // FOP group 3
    private const decimal Fop3RevenueLimit        = 9336000m;
    private const decimal Fop3SingleTaxRate       = 0.05m;
    private const decimal Fop3VatSingleTaxRate    = 0.03m;
    private const decimal Fop3MilitaryRate        = 0.01m;

    // FOP general system
    private const decimal FopGeneralPitRate       = 0.18m;
    private const decimal FopGeneralMilitaryRate  = 0.05m;

    private static readonly HashSet<string> StandardCategories =
        new() { "EMPLOYMENT", "FREELANCE", "BUSINESS", "RENT", "ROYALTY", "PENSION", "OTHER" };

    public string BaseCurrency => "UAH";

    public bool CanHandle(string countryCode) =>
        string.Equals(countryCode, "UA", StringComparison.OrdinalIgnoreCase);

    public TaxCalculationResult Calculate(TaxProfile profile, Dictionary<string, decimal> exchangeRates)
    {
        var breakdown = new List<CalculationBreakdownItem>();
        var currencyBreakdown = new Dictionary<string, decimal>();

        var militaryRate = profile.TaxYear >= 2025 ? MilitaryLevyFrom2025 : MilitaryLevyBefore2025;
        var isFop = string.Equals(profile.EntrepreneurStatus, "FOP", StringComparison.OrdinalIgnoreCase);
        var fopGroup = profile.FopGroup ?? "3";
        var yearFraction = GetResidenceFraction(profile, profile.ResidencePeriods.FirstOrDefault()?.Country ?? "UA");

        decimal totalIncomeUAH = 0m, taxPaidUAH = 0m, autoEmployerWithheld = 0m;
        decimal standardBaseUAH = 0m, dividendBaseUAH = 0m, interestBaseUAH = 0m, propertySaleBaseUAH = 0m;
        decimal dividendTaxUAH = 0m, interestTaxUAH = 0m, propertySaleTaxUAH = 0m;

        foreach (var income in profile.Incomes)
        {
            var pm = GetPeriodMultiplier(income.Period, income.MonthsActive, yearFraction);
            var annualAmount = income.GrossAmount * pm;
            var amountUAH = annualAmount * GetRate(income.Currency, exchangeRates);

            totalIncomeUAH += amountUAH;

            var isUaEmployerIncome = (income.Category is "EMPLOYMENT" or "PENSION") &&
                string.Equals(income.SourceCountry, "UA", StringComparison.OrdinalIgnoreCase);

            if (income.TaxWithheld > 0)
                // User entered explicit withheld amount
                taxPaidUAH += income.TaxWithheld * pm * GetRate(income.Currency, exchangeRates);
            else if (isUaEmployerIncome && income.HasProofOfTax)
            {
                // User confirmed employer withheld but didn't enter exact amount — auto-calculate
                var withheld = amountUAH * (StandardPit + militaryRate);
                taxPaidUAH += withheld;
                autoEmployerWithheld += withheld;
            }
            // If HasProofOfTax is false (toggle OFF) — do not assume any withholding

            var curr = income.Currency ?? "UAH";
            currencyBreakdown[curr] = currencyBreakdown.GetValueOrDefault(curr) + annualAmount;

            if (StandardCategories.Contains(income.Category))
                standardBaseUAH += amountUAH;

            if (income.Category == "DIVIDEND")
            {
                dividendBaseUAH += amountUAH;
                var isUaDividend = string.Equals(income.SourceCountry, "UA", StringComparison.OrdinalIgnoreCase);
                dividendTaxUAH += amountUAH * (isUaDividend ? DividendResident : DividendNonResident);
            }

            if (income.Category == "INTEREST")
            {
                interestBaseUAH += amountUAH;
                interestTaxUAH += amountUAH * InterestRate;
            }

            if (income.Category == "PROPERTY_SALE")
                propertySaleBaseUAH += amountUAH;
        }

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "income", Label = "Total gross income",
            Amount = totalIncomeUAH, Currency = "UAH",
            Note = "Converted from all declared currencies."
        });

        // — FOP path —
        if (isFop)
        {
            var fopRevenueUAH = profile.FopAnnualRevenue is > 0m
                ? profile.FopAnnualRevenue.Value
                : GetFopRevenueFromIncomes(profile, exchangeRates);

            decimal fopTaxUAH = 0m, fopMilitaryUAH = 0m;
            string fopNote;

            var uscMinimum = profile.TaxYear >= 2025 ? UscMonthly * 12m : 0m;
            var fopUscUAH = profile.FopUscActual.HasValue && profile.FopUscActual.Value >= 0m
                ? profile.FopUscActual.Value
                : uscMinimum;

            if (fopGroup == "1" || fopGroup == "2")
            {
                var singleTaxMonthly = fopGroup == "1" ? Fop1SingleTaxMonthly : Fop2SingleTaxMonthly;
                var militaryMonthly  = fopGroup == "1" ? Fop1MilitaryMonthly  : Fop2MilitaryMonthly;
                var revenueLimit     = fopGroup == "1" ? Fop1RevenueLimit      : Fop2RevenueLimit;

                fopTaxUAH     = singleTaxMonthly * 12m;
                fopMilitaryUAH = militaryMonthly * 12m;
                fopNote = $"Fixed monthly taxation for FOP group {fopGroup}. Revenue limit: {revenueLimit:N0} UAH.";

                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "fop", Label = $"FOP group {fopGroup} single tax",
                    Amount = fopTaxUAH, Base = fopRevenueUAH, Currency = "UAH",
                    Note = $"Fixed monthly tax of {singleTaxMonthly:F2} UAH × 12 months."
                });
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "fop", Label = $"FOP group {fopGroup} military levy",
                    Amount = fopMilitaryUAH, Base = fopRevenueUAH, Currency = "UAH",
                    Note = $"Fixed monthly levy of {militaryMonthly:F2} UAH × 12 months."
                });
                if (fopRevenueUAH > revenueLimit)
                    breakdown.Add(new CalculationBreakdownItem
                    {
                        Section = "fop", Label = "Revenue limit exceeded",
                        Amount = fopRevenueUAH - revenueLimit, Currency = "UAH",
                        Note = $"Declared revenue exceeds the group {fopGroup} annual limit."
                    });
            }
            else if (fopGroup == "3")
            {
                var singleTaxRate = profile.FopVatRegistered ? Fop3VatSingleTaxRate : Fop3SingleTaxRate;
                fopTaxUAH      = fopRevenueUAH * singleTaxRate;
                fopMilitaryUAH = fopRevenueUAH * Fop3MilitaryRate;
                fopNote = $"Group 3 at {singleTaxRate * 100:F0}% single tax{(profile.FopVatRegistered ? " with VAT" : " without VAT")} and 1% military levy.";

                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "fop", Label = "FOP group 3 single tax",
                    Amount = fopTaxUAH, Rate = singleTaxRate, Base = fopRevenueUAH, Currency = "UAH"
                });
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "fop", Label = "FOP group 3 military levy",
                    Amount = fopMilitaryUAH, Rate = Fop3MilitaryRate, Base = fopRevenueUAH, Currency = "UAH"
                });
                if (fopRevenueUAH > Fop3RevenueLimit)
                    breakdown.Add(new CalculationBreakdownItem
                    {
                        Section = "fop", Label = "Revenue limit exceeded",
                        Amount = fopRevenueUAH - Fop3RevenueLimit, Currency = "UAH",
                        Note = "Declared revenue exceeds the group 3 annual limit."
                    });
            }
            else // GENERAL
            {
                var fopExpenses = Math.Max(0m, profile.FopAnnualExpenses ?? 0m);
                var taxableBase = Math.Max(0m, fopRevenueUAH - fopExpenses);
                fopTaxUAH      = taxableBase * FopGeneralPitRate;
                fopMilitaryUAH = taxableBase * FopGeneralMilitaryRate;
                fopNote = "General system: personal income tax on net income plus military levy.";

                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "fop", Label = "General system taxable base",
                    Amount = taxableBase, Base = fopRevenueUAH, Currency = "UAH",
                    Note = $"Revenue minus declared expenses ({fopExpenses:F2} UAH)."
                });
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "fop", Label = "General system PIT",
                    Amount = fopTaxUAH, Base = taxableBase, Rate = FopGeneralPitRate, Currency = "UAH"
                });
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "fop", Label = "General system military levy",
                    Amount = fopMilitaryUAH, Base = taxableBase, Rate = FopGeneralMilitaryRate, Currency = "UAH"
                });
            }

            if (fopUscUAH > 0m)
            {
                var uscIsActual = profile.FopUscActual.HasValue && profile.FopUscActual.Value >= 0m;
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "fop", Label = "Unified Social Contribution (ЄСВ)",
                    Amount = fopUscUAH, Currency = "UAH",
                    Note = uscIsActual
                        ? $"Actual ЄСВ entered by user. Statutory minimum: {UscMonthly:N0} UAH/month × 12 = {uscMinimum:N0} UAH."
                        : $"Statutory minimum: 22% of min wage (8,000 UAH) = {UscMonthly:N0} UAH/month × 12. Enter actual paid amount for precision."
                });
            }

            var estimatedFopTax = fopTaxUAH + fopMilitaryUAH + fopUscUAH;
            var remainingFop    = Math.Max(0m, estimatedFopTax - taxPaidUAH);
            var overpaymentFop  = Math.Max(0m, taxPaidUAH - estimatedFopTax);

            if (autoEmployerWithheld > 0m)
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "payment", Label = "Утримано роботодавцем (ПДФО + ВЗ)",
                    Amount = autoEmployerWithheld, Currency = "UAH",
                    Note = "Розраховано: 18% ПДФО + 5% ВЗ з доходу від роботодавця-резидента України."
                });
            breakdown.Add(new CalculationBreakdownItem { Section = "payment", Label = "Tax already paid / withheld", Amount = taxPaidUAH, Currency = "UAH" });
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "summary", Label = "Final tax due", Amount = remainingFop, Currency = "UAH",
                Note = fopNote + (overpaymentFop > 0m ? $" Overpayment: {overpaymentFop:F2} UAH." : "")
            });

            var socialUAH = Math.Max(0m, profile.SocialInsurance?.ContributionsPaidInUkraine ?? 0m);

            return new TaxCalculationResult
            {
                CountryCode = "UA", Currency = "UAH",
                TotalIncomeBGN = totalIncomeUAH, SocialSecurityBGN = socialUAH, HealthInsuranceBGN = 0m,
                TotalTaxableIncomeBGN = fopRevenueUAH,
                EstimatedTaxBGN = estimatedFopTax, TaxPaidBGN = taxPaidUAH,
                RemainingTaxBGN = remainingFop, Overpayment = overpaymentFop,
                CurrencyBreakdown = currencyBreakdown,
                Deductions = new DeductionsBreakdown { Total = 0m },
                DividendTax = 0m, RentTax = 0m, InterestTax = 0m, PropertySaleTax = 0m, EarlyFilingDiscount = 0m,
                FinalTaxDue = remainingFop,
                CalculationConfidence = new CalculationConfidenceResult { Level = "HIGH" },
                Breakdown = breakdown
            };
        }

        // — Standard (non-FOP) path —

        // Property sale tax from detailed asset list if available
        if (profile.UkraineAssets?.SoldAssetsDetails?.Count > 0)
        {
            for (var i = 0; i < profile.UkraineAssets.SoldAssetsDetails.Count; i++)
            {
                var sale = profile.UkraineAssets.SoldAssetsDetails[i];
                var saleAmount = Math.Max(0m, sale.SaleAmount);
                propertySaleTaxUAH += CalculatePropertySalePit(saleAmount, i + 1);
                taxPaidUAH += Math.Max(0m, sale.TaxPaidInUkraine);
            }
        }
        else if (propertySaleBaseUAH > 0m)
        {
            propertySaleTaxUAH += CalculatePropertySalePit(propertySaleBaseUAH, 1);
        }

        var deductions    = CalculateDeductions(profile, standardBaseUAH);
        var appliedDeduction = Math.Min(standardBaseUAH, deductions.Total);
        var taxableStandardUAH = Math.Max(0m, standardBaseUAH - appliedDeduction);

        var standardPitUAH = taxableStandardUAH * StandardPit;
        var totalPitUAH    = standardPitUAH + dividendTaxUAH + interestTaxUAH + propertySaleTaxUAH;

        var militaryTaxBase = taxableStandardUAH + dividendBaseUAH + interestBaseUAH + propertySaleBaseUAH;
        var militaryLevyUAH = militaryTaxBase * militaryRate;

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "deduction", Label = "Standard deductions",
            Amount = appliedDeduction, Base = standardBaseUAH, Currency = "UAH",
            Note = "Includes Ukrainian deductions and credits allowed on the standard system."
        });
        breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "PIT", Amount = standardPitUAH, Base = taxableStandardUAH, Rate = StandardPit, Currency = "UAH" });
        if (dividendTaxUAH > 0m)
            breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Dividend tax", Amount = dividendTaxUAH, Base = dividendBaseUAH, Currency = "UAH" });
        if (interestTaxUAH > 0m)
            breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Interest tax", Amount = interestTaxUAH, Base = interestBaseUAH, Rate = InterestRate, Currency = "UAH" });
        if (propertySaleTaxUAH > 0m)
            breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Property sale tax", Amount = propertySaleTaxUAH, Base = propertySaleBaseUAH, Currency = "UAH" });
        breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Military levy", Amount = militaryLevyUAH, Base = militaryTaxBase, Rate = militaryRate, Currency = "UAH" });

        decimal foreignTaxCreditUAH = 0m;
        if (profile.ForeignTaxRelief?.Method == "CREDIT" && profile.ForeignTaxRelief.ForeignTaxPaid > 0m)
        {
            foreignTaxCreditUAH = Math.Min(
                profile.ForeignTaxRelief.ForeignTaxPaid * GetRate(profile.ForeignTaxRelief.Currency, exchangeRates),
                totalPitUAH);
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "credit", Label = "Foreign tax credit",
                Amount = foreignTaxCreditUAH, Base = profile.ForeignTaxRelief.ForeignTaxPaid, Currency = "UAH",
                Note = "Limited to total PIT."
            });
        }

        var estimatedTaxUAH = Math.Max(0m, totalPitUAH - foreignTaxCreditUAH) + militaryLevyUAH;
        var remaining    = estimatedTaxUAH - taxPaidUAH;
        var overpayment  = remaining < 0m ? Math.Abs(remaining) : 0m;
        var remainingTaxUAH = Math.Max(0m, remaining);

        if (autoEmployerWithheld > 0m)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "payment", Label = "Утримано роботодавцем (ПДФО + ВЗ)",
                Amount = autoEmployerWithheld, Currency = "UAH",
                Note = "Розраховано: 18% ПДФО + 5% ВЗ з доходу від роботодавця-резидента України."
            });
        breakdown.Add(new CalculationBreakdownItem { Section = "payment", Label = "Tax already paid / withheld", Amount = taxPaidUAH, Currency = "UAH" });
        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "summary", Label = "Final tax due", Amount = remainingTaxUAH, Currency = "UAH",
            Note = overpayment > 0m ? $"Overpayment: {overpayment:F2} UAH" : null
        });

        var socialContrib = Math.Max(0m, profile.SocialInsurance?.ContributionsPaidInUkraine ?? 0m);

        return new TaxCalculationResult
        {
            CountryCode = "UA", Currency = "UAH",
            TotalIncomeBGN = totalIncomeUAH, SocialSecurityBGN = socialContrib, HealthInsuranceBGN = 0m,
            TotalTaxableIncomeBGN = taxableStandardUAH + dividendBaseUAH + interestBaseUAH + propertySaleBaseUAH,
            EstimatedTaxBGN = estimatedTaxUAH, TaxPaidBGN = taxPaidUAH,
            RemainingTaxBGN = remainingTaxUAH, Overpayment = overpayment,
            CurrencyBreakdown = currencyBreakdown,
            Deductions = new DeductionsBreakdown
            {
                Children = 0m, Disability = deductions.Disability, Mortgage = 0m,
                Education = deductions.Education, Voluntary = deductions.Voluntary,
                Donations = deductions.Donations, Renovation = 0m, Total = appliedDeduction
            },
            DividendTax = dividendTaxUAH, RentTax = 0m, InterestTax = interestTaxUAH,
            PropertySaleTax = propertySaleTaxUAH, EarlyFilingDiscount = 0m,
            FinalTaxDue = remainingTaxUAH,
            CalculationConfidence = new CalculationConfidenceResult { Level = "HIGH" },
            Breakdown = breakdown
        };
    }

    private static decimal CalculatePropertySalePit(decimal amount, int ordinal)
    {
        if (ordinal <= 1) return 0m;
        if (ordinal == 2) return amount * PropertySecondSale;
        return amount * PropertyThirdAndMore;
    }

    private static decimal GetFopRevenueFromIncomes(TaxProfile profile, Dictionary<string, decimal> rates)
    {
        var yf = GetResidenceFraction(profile, profile.ResidencePeriods.FirstOrDefault()?.Country ?? "UA");
        var categories = new HashSet<string> { "BUSINESS", "FREELANCE", "OTHER" };
        return profile.Incomes
            .Where(i => categories.Contains(i.Category))
            .Sum(i =>
            {
                var pm = GetPeriodMultiplier(i.Period, i.MonthsActive, yf);
                return i.GrossAmount * pm * GetRate(i.Currency, rates);
            });
    }

    private static (decimal Disability, decimal Education, decimal Voluntary, decimal Donations, decimal Total)
        CalculateDeductions(TaxProfile profile, decimal taxableIncome)
    {
        var donations = Math.Min(
            profile.Deductions.Donations.Sum(d => Math.Max(0m, d.Amount)),
            Math.Max(0m, taxableIncome) * DonationCapRatio);

        var education = profile.Deductions.Education.Expenses
            .Sum(e => Math.Max(0m, e.Amount));
        // Ukraine education cap = 100% of taxable income
        education = Math.Min(education, Math.Max(0m, taxableIncome));

        var voluntary = Math.Max(0m, profile.Deductions.VoluntaryContributions.Pension)
                      + Math.Max(0m, profile.Deductions.VoluntaryContributions.Health);

        var disability = 0m;
        if (profile.Deductions.HasDisability && (profile.Deductions.DisabilityPercentage ?? 0) >= 50)
            disability = DisabilityDeduction;

        var total = donations + education + voluntary + disability;
        return (disability, education, voluntary, donations, total);
    }

    private static decimal GetRate(string? currency, Dictionary<string, decimal> rates) =>
        rates.TryGetValue(currency ?? "UAH", out var r) ? r : 1m;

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
