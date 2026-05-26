using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax.Calculators;

public class BulgariaCalculator : ICountryTaxCalculator
{
    private const decimal TaxRate = 0.10m;
    private const decimal SocialSecurityRate = 0.1318m;
    private const decimal HealthInsuranceRate = 0.032m;
    private const decimal NetToGrossMultiplier = 1.358m;
    private const decimal InterestTaxFreeLimit = 500m;
    private const int MinMonthlyIncome = 933;
    private const int MaxMonthlyIncome = 3750;

    private static readonly HashSet<string> EmployerPaidCategories = new() { "EMPLOYMENT", "PENSION" };
    private static readonly HashSet<string> SelfInsuredCategories = new() { "FREELANCE", "RENT", "ROYALTY", "OTHER" };

    public string BaseCurrency => "BGN";

    public bool CanHandle(string countryCode) =>
        string.Equals(countryCode, "BG", StringComparison.OrdinalIgnoreCase);

    public TaxCalculationResult Calculate(TaxProfile profile, Dictionary<string, decimal> exchangeRates)
    {
        var breakdown = new List<CalculationBreakdownItem>();
        var currencyBreakdown = new Dictionary<string, decimal>();
        var yearFraction = GetResidenceFraction(profile, profile.ResidencePeriods.FirstOrDefault()?.Country ?? "BG");

        decimal totalIncomeBGN = 0m;
        decimal taxPaidBGN = 0m;
        decimal employerPaidTaxBGN = 0m;

        foreach (var income in profile.Incomes)
        {
            var rate = GetRate(income.Currency, exchangeRates);
            var isEmployerPaid = EmployerPaidCategories.Contains(income.Category);
            var periodMultiplier = GetPeriodMultiplier(income.Period, income.MonthsActive, yearFraction);
            var annualAmount = income.GrossAmount * periodMultiplier;

            decimal grossBGN;
            if (isEmployerPaid)
            {
                var netBGN = annualAmount * rate;
                grossBGN = netBGN * NetToGrossMultiplier;
                var withheld = income.TaxWithheld > 0
                    ? income.TaxWithheld * periodMultiplier * rate
                    : grossBGN * TaxRate;
                employerPaidTaxBGN += withheld;
            }
            else
            {
                grossBGN = annualAmount * rate;
                var paidBGN = income.TaxWithheld * periodMultiplier * rate;
                taxPaidBGN += paidBGN;
            }

            totalIncomeBGN += grossBGN;

            var curr = income.Currency ?? "BGN";
            currencyBreakdown[curr] = currencyBreakdown.GetValueOrDefault(curr) + annualAmount;
        }

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "income",
            Label = "Total gross income",
            Amount = totalIncomeBGN,
            Currency = "BGN",
            Note = "Converted from all entered currencies using country exchange rates."
        });

        taxPaidBGN += employerPaidTaxBGN;

        if (employerPaidTaxBGN > 0)
        {
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "payment",
                Label = "Employer-paid tax withheld",
                Amount = employerPaidTaxBGN,
                Rate = TaxRate,
                Currency = "BGN",
                Note = "Calculated from net income categories and included as already paid."
            });
        }

        // Social security (self-insured only)
        var hasSelfInsuredIncome = profile.IsSelfInsured == "YES" ||
            profile.Incomes.Any(i => SelfInsuredCategories.Contains(i.Category));

        decimal socialSecurityBGN = 0m;
        decimal healthInsuranceBGN = 0m;

        if (hasSelfInsuredIncome)
        {
            var selfInsuredIncome = profile.Incomes
                .Where(i => SelfInsuredCategories.Contains(i.Category))
                .Sum(i =>
                {
                    var r = GetRate(i.Currency, exchangeRates);
                    var pm = GetPeriodMultiplier(i.Period, i.MonthsActive, yearFraction);
                    return i.GrossAmount * pm * r;
                });

            var monthlyAverage = selfInsuredIncome / 12m;
            var insurableMonthly = Math.Max(MinMonthlyIncome, Math.Min(MaxMonthlyIncome, monthlyAverage));
            var annualInsurable = insurableMonthly * 12m;

            var calculatedSS = annualInsurable * SocialSecurityRate;
            var calculatedHI = annualInsurable * HealthInsuranceRate;

            var paidContributions = profile.SocialInsurance?.ContributionsPaidInBG ?? 0m;
            var paidSS = paidContributions * 0.70m;
            var paidHI = paidContributions * 0.30m;

            socialSecurityBGN = Math.Max(0m, calculatedSS - paidSS);
            healthInsuranceBGN = Math.Max(0m, calculatedHI - paidHI);

            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "social",
                Label = "Social security contribution",
                Base = annualInsurable,
                Rate = SocialSecurityRate,
                Amount = socialSecurityBGN,
                Currency = "BGN",
                Note = "Calculated from monthly-average insurable income after deducting already paid contributions."
            });
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "social",
                Label = "Health insurance contribution",
                Base = annualInsurable,
                Rate = HealthInsuranceRate,
                Amount = healthInsuranceBGN,
                Currency = "BGN",
                Note = "Calculated on the same insurable base as social security."
            });
        }

        // Special income buckets
        decimal dividendIncomeBGN = 0m, rentIncomeBGN = 0m, interestIncomeBGN = 0m,
                propertySaleIncomeBGN = 0m, otherIncomeBGN = 0m;

        foreach (var income in profile.Incomes)
        {
            var r = GetRate(income.Currency, exchangeRates);
            var pm = GetPeriodMultiplier(income.Period, income.MonthsActive, yearFraction);
            var incomeBGN = income.GrossAmount * pm * r;

            switch (income.Category)
            {
                case "DIVIDEND": dividendIncomeBGN += incomeBGN; break;
                case "RENT": rentIncomeBGN += incomeBGN; break;
                case "INTEREST": interestIncomeBGN += incomeBGN; break;
                case "PROPERTY_SALE": propertySaleIncomeBGN += incomeBGN; break;
                default: otherIncomeBGN += incomeBGN; break;
            }
        }

        var dividendTax = dividendIncomeBGN * 0.05m;
        var rentAfterDeduction = rentIncomeBGN * 0.90m;
        var rentTax = rentAfterDeduction * TaxRate;
        var taxableInterest = Math.Max(0m, interestIncomeBGN - InterestTaxFreeLimit);
        var interestTax = taxableInterest * TaxRate;
        var propertySaleTax = propertySaleIncomeBGN * TaxRate;

        var regularTaxableIncome = Math.Max(0m, otherIncomeBGN - socialSecurityBGN - healthInsuranceBGN);

        var deductions = CalculateDeductions(profile, regularTaxableIncome);

        var maxAllowedDeduction = regularTaxableIncome * 0.50m;
        var appliedDeduction = Math.Min(deductions.Total, maxAllowedDeduction);
        var totalTaxableIncomeBGN = Math.Max(0m, regularTaxableIncome - appliedDeduction);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "deduction",
            Label = "Children / disability / mortgage / education / voluntary / donations / renovation",
            Base = regularTaxableIncome,
            Amount = appliedDeduction,
            Currency = "BGN",
            Note = $"Applied deduction limited to 50% of regular taxable income ({maxAllowedDeduction:F2} BGN max)."
        });

        var estimatedTaxBGN = totalTaxableIncomeBGN * TaxRate + dividendTax + rentTax + interestTax + propertySaleTax;

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "tax",
            Label = "Standard PIT",
            Base = totalTaxableIncomeBGN,
            Rate = TaxRate,
            Amount = totalTaxableIncomeBGN * TaxRate,
            Currency = "BGN"
        });
        if (dividendTax > 0)
            breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Dividend tax", Base = dividendIncomeBGN, Rate = 0.05m, Amount = dividendTax, Currency = "BGN" });
        if (rentTax > 0)
            breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Rent tax", Base = rentAfterDeduction, Rate = TaxRate, Amount = rentTax, Currency = "BGN", Note = "10% standard rent deduction applied before tax." });
        if (interestTax > 0)
            breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Interest tax", Base = taxableInterest, Rate = TaxRate, Amount = interestTax, Currency = "BGN", Note = $"Interest above {InterestTaxFreeLimit:F2} BGN taxed at 10%." });
        if (propertySaleTax > 0)
            breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Property sale tax", Base = propertySaleIncomeBGN, Rate = TaxRate, Amount = propertySaleTax, Currency = "BGN" });

        var finalTaxAfterDiscount = Math.Max(0m, estimatedTaxBGN);

        var remainingTaxBGN = finalTaxAfterDiscount - taxPaidBGN;
        var overpayment = remainingTaxBGN < 0m ? Math.Abs(remainingTaxBGN) : 0m;
        if (remainingTaxBGN < 0m) remainingTaxBGN = 0m;

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "payment",
            Label = "Tax already paid / withheld",
            Amount = taxPaidBGN,
            Currency = "BGN",
            Note = "Includes employer-paid tax and any withheld/paid tax entered by the user."
        });
        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "summary",
            Label = "Final tax due",
            Amount = remainingTaxBGN,
            Currency = "BGN",
            Note = overpayment > 0 ? $"Overpayment: {overpayment:F2} BGN" : "No overpayment."
        });

        return new TaxCalculationResult
        {
            CountryCode = "BG",
            Currency = "BGN",
            TotalIncomeBGN = totalIncomeBGN,
            SocialSecurityBGN = socialSecurityBGN,
            HealthInsuranceBGN = healthInsuranceBGN,
            TotalTaxableIncomeBGN = totalTaxableIncomeBGN + dividendIncomeBGN + rentAfterDeduction + taxableInterest + propertySaleIncomeBGN,
            EstimatedTaxBGN = estimatedTaxBGN,
            TaxPaidBGN = taxPaidBGN,
            RemainingTaxBGN = remainingTaxBGN,
            Overpayment = overpayment,
            CurrencyBreakdown = currencyBreakdown,
            Deductions = new DeductionsBreakdown
            {
                Children = deductions.Children,
                Disability = deductions.Disability,
                Mortgage = deductions.Mortgage,
                Education = deductions.Education,
                Voluntary = deductions.Voluntary,
                Donations = deductions.Donations,
                Renovation = deductions.Renovation,
                Total = appliedDeduction
            },
            DividendTax = dividendTax,
            RentTax = rentTax,
            InterestTax = interestTax,
            PropertySaleTax = propertySaleTax,
            EarlyFilingDiscount = 0m,
            FinalTaxDue = remainingTaxBGN,
            CalculationConfidence = new CalculationConfidenceResult { Level = "HIGH" },
            Breakdown = breakdown
        };
    }

    private static (decimal Children, decimal Disability, decimal Mortgage, decimal Education,
                    decimal Voluntary, decimal Donations, decimal Renovation, decimal Total)
        CalculateDeductions(TaxProfile profile, decimal taxableIncome)
    {
        var eligibleChildren = profile.Deductions.Children.Where(child =>
        {
            var age = GetChildAge(child.BirthDate, profile.TaxYear);
            if (age == null) return false;
            if (age < 18) return true;
            return (child.IsWorking != true && child.IsStudying != true) || child.IsDisabled == true;
        }).ToList();

        var childrenCount = eligibleChildren.Count;
        decimal childrenDeduction = childrenCount switch
        {
            1 => 6000m,
            2 => 12000m,
            >= 3 => 18000m,
            _ => 0m
        };
        childrenDeduction += eligibleChildren.Count(c => c.IsDisabled == true) * 12000m;

        decimal disabilityDeduction = 0m;
        if (profile.Deductions.HasDisability && profile.Deductions.DisabilityPercentage >= 50)
            disabilityDeduction = 7920m;

        decimal mortgageDeduction = 0m;
        if (profile.Deductions.MortgageInterest.HasMortgage &&
            profile.Deductions.MortgageInterest.IsYoungFamily &&
            profile.Deductions.MortgageInterest.PropertyType == "PRIMARY")
            mortgageDeduction = Math.Min(profile.Deductions.MortgageInterest.InterestPaid, 10000m);

        var educationDeduction = Math.Min(
            profile.Deductions.Education.Expenses.Sum(e => e.Amount), 5000m);

        var voluntaryDeduction = profile.Deductions.VoluntaryContributions.Pension +
                                  profile.Deductions.VoluntaryContributions.Health;

        var donationsDeduction = profile.Deductions.Donations.Sum(d =>
        {
            var deductionRate = d.IsPublicBenefit == true ? 0.50m : 0.30m;
            return d.Amount * deductionRate;
        });

        var renovationDeduction = profile.Deductions.HomeRenovation.HasRenovation
            ? Math.Min(profile.Deductions.HomeRenovation.Amount, 5000m)
            : 0m;

        var total = childrenDeduction + disabilityDeduction + mortgageDeduction +
                    educationDeduction + voluntaryDeduction + donationsDeduction + renovationDeduction;

        return (childrenDeduction, disabilityDeduction, mortgageDeduction,
                educationDeduction, voluntaryDeduction, donationsDeduction, renovationDeduction, total);
    }

    private static int? GetChildAge(string birthDate, int taxYear)
    {
        if (string.IsNullOrEmpty(birthDate)) return null;
        if (!DateOnly.TryParse(birthDate, out var birth)) return null;
        if (birth > DateOnly.FromDateTime(DateTime.Today)) return null;

        var taxYearEnd = new DateOnly(taxYear, 12, 31);
        var age = taxYearEnd.Year - birth.Year;
        if (birth.AddYears(age) > taxYearEnd) age--;
        return age;
    }

    private static decimal GetRate(string? currency, Dictionary<string, decimal> rates) =>
        rates.TryGetValue(currency ?? "BGN", out var r) ? r : 1m;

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
