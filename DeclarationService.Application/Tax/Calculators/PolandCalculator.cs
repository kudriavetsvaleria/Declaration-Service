using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax.Calculators;

public class PolandCalculator : ICountryTaxCalculator
{
    private const decimal FlatTaxRate = 0.19m;
    private const decimal SolidarityThreshold = 1_000_000m;

    /// <summary>
    /// Ulga dla młodych (Art. 21 ust. 1 pkt 148 UPDOF): limit zwolnienia z PIT dla osób do 26 r.ż.
    /// 2021–2024: 85 528 PLN (= górna granica pierwszego progu podatkowego).
    /// 2025: 89 500 PLN (korekta po podwyżce kwoty wolnej w 2025).
    /// </summary>
    private static decimal GetYoungReliefLimit(int taxYear) => taxYear switch
    {
        >= 2025 => 89_500m,
        _       => 85_528m   // 2021–2024: brak zmian
    };

    /// <summary>
    /// Progressive PIT brackets (skala podatkowa, Art. 27 UPDOF).
    /// Nowy Ład (Dz.U. 2021 poz. 2105): od 2022 r. — 12%/32%, kwota wolna 30 000 PLN.
    /// Przed 2022 r. (stary ład): 17%/32%, kwota wolna 8 000 PLN.
    /// </summary>
    private static decimal CalculateProgressiveTaxForYear(decimal baseAmount, int taxYear)
    {
        var b = Math.Max(0m, baseAmount);
        if (taxYear >= 2022)
            // Art. 27 §1 UPDOF (Nowy Ład): 12% do 120 000 PLN − ulga 3 600 PLN; 32% nadwyżka
            return b <= 120_000m
                ? Math.Max(0m, b * 0.12m - 3_600m)
                : 10_800m + (b - 120_000m) * 0.32m;
        else
            // Stary ład: 17% do 85 528 PLN − ulga 525.12 PLN; 32% nadwyżka
            return b <= 85_528m
                ? Math.Max(0m, b * 0.17m - 525.12m)
                : 14_539.76m + (b - 85_528m) * 0.32m;
    }

    private static readonly HashSet<string> SelfInsuredCategories = new() { "FREELANCE", "BUSINESS", "RENT", "OTHER" };
    private static readonly HashSet<string> SpecialTaxCategories = new() { "DIVIDEND", "INTEREST", "PROPERTY_SALE" };

    public string BaseCurrency => "PLN";

    public bool CanHandle(string countryCode) =>
        string.Equals(countryCode, "PL", StringComparison.OrdinalIgnoreCase);

    public TaxCalculationResult Calculate(TaxProfile profile, Dictionary<string, decimal> exchangeRates)
    {
        var breakdown = new List<CalculationBreakdownItem>();
        var currencyBreakdown = new Dictionary<string, decimal>();

        decimal totalIncomePLN = 0m;
        decimal regularIncomePLN = 0m;
        decimal specialIncomeTaxBasePLN = 0m;
        decimal taxPaidPLN = 0m;
        decimal foreignIncomePLN = 0m;
        decimal youthReliefEligibleIncomePLN = 0m;
        decimal lumpSumCoreIncomePLN = 0m;

        decimal dividendIncomePLN = 0m;
        decimal rentIncomePLN = 0m;
        decimal interestIncomePLN = 0m;
        decimal propertySaleIncomePLN = 0m;

        var yearFraction = GetResidenceFraction(profile, profile.ResidencePeriods.FirstOrDefault()?.Country ?? "PL");

        foreach (var income in profile.Incomes)
        {
            var annualAmount = GetAnnualAmount(income.GrossAmount, income.Period, income.MonthsActive, yearFraction);
            var sourceCountry = (income.SourceCountry ?? "").ToUpperInvariant();
            var currency = income.Currency ?? "PLN";

            var grossPLN = annualAmount * GetRate(currency, exchangeRates);
            taxPaidPLN += ToPLN(income.TaxWithheld, currency, income.Period, income.MonthsActive, exchangeRates, yearFraction);

            totalIncomePLN += grossPLN;
            currencyBreakdown[currency] = currencyBreakdown.GetValueOrDefault(currency) + annualAmount;

            if (!string.IsNullOrEmpty(sourceCountry) && sourceCountry != "PL")
                foreignIncomePLN += grossPLN;

            var taxRegime = profile.TaxRegime ?? "PROGRESSIVE";
            var isLumpSumRent = income.Category == "RENT" && taxRegime == "LUMP_SUM";

            if (SpecialTaxCategories.Contains(income.Category) || isLumpSumRent)
            {
                specialIncomeTaxBasePLN += grossPLN;
                if (income.Category == "DIVIDEND") dividendIncomePLN += grossPLN;
                if (income.Category == "RENT") rentIncomePLN += grossPLN;
                if (income.Category == "INTEREST") interestIncomePLN += grossPLN;
                if (income.Category == "PROPERTY_SALE") propertySaleIncomePLN += grossPLN;
            }
            else
            {
                regularIncomePLN += grossPLN;
                if (income.Category is "BUSINESS" or "FREELANCE" or "OTHER")
                    lumpSumCoreIncomePLN += grossPLN;
            }

            if (profile.Under26Relief &&
                IsUnder26OnTaxYearEnd(profile.TaxpayerBirthDate, profile.TaxYear) &&
                income.Category is "EMPLOYMENT" or "FREELANCE")
            {
                youthReliefEligibleIncomePLN += grossPLN;
            }
        }

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "income",
            Label = "Total gross income",
            Amount = totalIncomePLN,
            Currency = "PLN",
            Note = "Converted from all declared currencies."
        });

        // ZUS contributions
        decimal socialSecurityPLN = 0m;
        decimal healthInsurancePLN = 0m;

        var hasSelfInsuredIncome = profile.IsSelfInsured == "YES" ||
            profile.Incomes.Any(i => SelfInsuredCategories.Contains(i.Category));

        if (hasSelfInsuredIncome)
        {
            var paidContributions = Math.Max(0m, profile.SocialInsurance?.ContributionsPaidInPL ?? 0m);
            // ZUS split: ~70% social (składki społeczne, deductible from taxable income per Art. 26 §1 pt 2 UPDOF)
            // / 30% health (składka zdrowotna, NOT deductible from income for progressive filers
            // since the 2022 Polish Deal / Nowy Ład reform).
            socialSecurityPLN  = paidContributions * 0.70m;
            healthInsurancePLN = paidContributions * 0.30m;

            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "social",
                Label = "ZUS social contribution",
                Amount = socialSecurityPLN,
                Base = paidContributions,
                Rate = 0.70m,
                Currency = "PLN",
                Note = "Складки społeczne (~70% від загальних ZUS). Зменшують оподатковуваний дохід за ст. 26 §1 п.2 UPDOF."
            });
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "social",
                Label = "ZUS składka zdrowotna (health contribution)",
                Amount = healthInsurancePLN,
                Base = paidContributions,
                Rate = 0.30m,
                Currency = "PLN",
                Note = "Składka zdrowotna (~30%). З 2022 р. (Nowy Ład) НЕ зменшує оподатковуваний дохід при прогресивній шкалі."
            });
        }

        // KUP (employment cost deduction)
        decimal kupAmount = profile.EmploymentCostMode switch
        {
            "ACTUAL" => Math.Max(0m, profile.EmploymentCostAmount ?? 0m),
            "INCREASED" => 4500m,
            _ => 3000m
        };

        // Youth relief (ulga dla młodych)
        var youngReliefAmount =
            profile.Under26Relief && IsUnder26OnTaxYearEnd(profile.TaxpayerBirthDate, profile.TaxYear)
                ? Math.Min(youthReliefEligibleIncomePLN, GetYoungReliefLimit(profile.TaxYear))
                : 0m;

        var regularTaxableIncome = Math.Max(0m, regularIncomePLN - socialSecurityPLN - kupAmount - youngReliefAmount);

        // Foreign income exemption
        var foreignReliefMethod = profile.ForeignTaxRelief?.Method ?? "NONE";
        if (foreignReliefMethod == "EXEMPTION")
            regularTaxableIncome = Math.Max(0m, regularTaxableIncome - foreignIncomePLN);

        // Deductions
        var deductions = CalculateDeductionsPL(profile, regularTaxableIncome);
        var childTaxCredit = Math.Max(0m, deductions.Children);
        var incomeBaseDeductions = Math.Max(0m, deductions.Total - childTaxCredit);

        var taxRegimeStr = profile.TaxRegime ?? "PROGRESSIVE";
        decimal regularTaxPLN = 0m;
        decimal appliedDeduction = Math.Min(incomeBaseDeductions, regularTaxableIncome);
        var totalTaxableIncomePLN = Math.Max(0m, regularTaxableIncome - appliedDeduction);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "deduction",
            Label = "Employment costs / youth relief / foreign relief / deductions",
            Amount = appliedDeduction,
            Base = regularTaxableIncome,
            Currency = "PLN",
            Note = taxRegimeStr == "LUMP_SUM"
                ? "Ryczałt does not use income-base deductions."
                : "Applied against regular taxable income before PIT."
        });

        if (taxRegimeStr == "FLAT_RATE")
        {
            regularTaxPLN = totalTaxableIncomePLN * FlatTaxRate;
            breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Flat PIT", Amount = regularTaxPLN, Base = totalTaxableIncomePLN, Rate = FlatTaxRate, Currency = "PLN" });
        }
        else if (taxRegimeStr == "LUMP_SUM")
        {
            var lumpRate = profile.LumpSumRate ?? 0.085m;
            appliedDeduction = 0m;
            totalTaxableIncomePLN = Math.Max(0m, lumpSumCoreIncomePLN + rentIncomePLN);
            regularTaxPLN = Math.Max(0m, lumpSumCoreIncomePLN) * lumpRate;
            breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Ryczałt (podatek od przychodów ewidencjonowanych)", Amount = regularTaxPLN, Base = lumpSumCoreIncomePLN, Rate = lumpRate, Currency = "PLN", Note = "Rozliczany od przychodu (bez kosztów)." });

            // Ліміт ryczałtu: 2 000 000 EUR (Art. 6 ust. 4 ustawy z 20.11.1998 o ryczałcie).
            // Орієнтовний PLN-еквівалент (оголошується щорічно МФ): 2025 ≈ 8 569 200 PLN.
            decimal ryczaltLimitPLN = profile.TaxYear switch
            {
                >= 2025 => 8_569_200m,
                2024    => 9_218_200m,
                2023    => 9_030_600m,
                _       => 8_747_800m
            };
            if (lumpSumCoreIncomePLN > ryczaltLimitPLN)
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section  = "tax",
                    Label    = "⛔ Перевищено ліміт ryczałtu (2 000 000 EUR)",
                    Amount   = lumpSumCoreIncomePLN - ryczaltLimitPLN,
                    Currency = "PLN",
                    Note     = $"Ліміт {profile.TaxYear} р.: {ryczaltLimitPLN:N0} PLN (2 000 000 EUR). " +
                               $"Задекларовано: {lumpSumCoreIncomePLN:N0} PLN. " +
                               "Zgodnie z Art. 6 ust. 4 ustawy o ryczałcie, при перевищенні ліміту у попередньому році " +
                               "підприємець втрачає право на ryczałt з 1 січня наступного року. " +
                               "Необхідно перейти на podatek liniowy (19%) або skala podatkowa (12/32%)."
                });
        }
        else // PROGRESSIVE
        {
            if (profile.FilingMode == "JOINT_SPOUSE")
            {
                var spouseIncomePLN = Math.Max(0m, profile.SpouseAnnualIncome ?? 0m) *
                                      GetRate(profile.SpouseAnnualIncomeCurrency ?? "PLN", exchangeRates);
                var splitBase = Math.Max(0m, totalTaxableIncomePLN + spouseIncomePLN) / 2m;
                regularTaxPLN = CalculateProgressiveTaxForYear(splitBase, profile.TaxYear) * 2m;
                breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Joint filing progressive PIT", Amount = regularTaxPLN, Base = splitBase, Currency = "PLN", Note = "Income split by 2 for calculation." });
            }
            else if (profile.FilingMode == "SINGLE_PARENT")
            {
                var splitBase = Math.Max(0m, totalTaxableIncomePLN) / 2m;
                regularTaxPLN = CalculateProgressiveTaxForYear(splitBase, profile.TaxYear) * 2m;
                breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Single parent progressive PIT", Amount = regularTaxPLN, Base = splitBase, Currency = "PLN", Note = "Income split by 2 for calculation." });
            }
            else
            {
                regularTaxPLN = CalculateProgressiveTaxForYear(totalTaxableIncomePLN, profile.TaxYear);
                breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Progressive PIT", Amount = regularTaxPLN, Base = totalTaxableIncomePLN, Currency = "PLN" });
            }
        }

        // Special income taxes
        var dividendTax = dividendIncomePLN * FlatTaxRate;
        var rentTax = taxRegimeStr == "LUMP_SUM"
            ? Math.Min(rentIncomePLN, 100000m) * 0.085m + Math.Max(0m, rentIncomePLN - 100000m) * 0.125m
            : 0m;
        var interestTax = interestIncomePLN * FlatTaxRate;
        var propertySaleTax = propertySaleIncomePLN * FlatTaxRate;

        if (dividendTax > 0) breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Dividend tax", Amount = dividendTax, Base = dividendIncomePLN, Rate = FlatTaxRate, Currency = "PLN" });
        if (rentTax > 0) breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Rent tax", Amount = rentTax, Base = rentIncomePLN, Currency = "PLN", Note = "Ryczałt rent threshold applied where relevant." });
        if (interestTax > 0) breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Interest tax", Amount = interestTax, Base = interestIncomePLN, Rate = FlatTaxRate, Currency = "PLN" });
        if (propertySaleTax > 0) breakdown.Add(new CalculationBreakdownItem { Section = "tax", Label = "Property sale tax", Amount = propertySaleTax, Base = propertySaleIncomePLN, Rate = FlatTaxRate, Currency = "PLN" });

        if (taxRegimeStr == "PROGRESSIVE")
            regularTaxPLN = Math.Max(0m, regularTaxPLN - childTaxCredit);

        // Solidarity surcharge
        var solidarityTax = taxRegimeStr != "LUMP_SUM" && totalIncomePLN > SolidarityThreshold
            ? (totalIncomePLN - SolidarityThreshold) * 0.04m
            : 0m;

        if (solidarityTax > 0)
        {
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "tax",
                Label = "Solidarity surcharge (podatek solidarnościowy)",
                Amount = solidarityTax,
                Base = totalIncomePLN - SolidarityThreshold,
                Rate = 0.04m,
                Currency = "PLN",
                Note = "4% on income exceeding 1,000,000 PLN."
            });
        }

        var estimatedTaxPLN = regularTaxPLN + dividendTax + rentTax + interestTax + propertySaleTax + solidarityTax;

        // Foreign tax credit
        if (foreignReliefMethod == "CREDIT" && (profile.ForeignTaxRelief?.ForeignTaxPaid ?? 0m) > 0m)
        {
            var paidForeignTaxPLN = (profile.ForeignTaxRelief?.ForeignTaxPaid ?? 0m) *
                                     GetRate(profile.ForeignTaxRelief?.Currency ?? "PLN", exchangeRates);

            var proportionalLimit = totalIncomePLN > 0m
                ? regularTaxPLN * Math.Min(1m, foreignIncomePLN / totalIncomePLN)
                : 0m;

            var foreignTaxCreditPLN = Math.Min(paidForeignTaxPLN, Math.Min(proportionalLimit, regularTaxPLN));
            estimatedTaxPLN = Math.Max(0m, estimatedTaxPLN - foreignTaxCreditPLN);

            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "credit",
                Label = "Foreign tax credit",
                Amount = foreignTaxCreditPLN,
                Base = paidForeignTaxPLN,
                Currency = "PLN",
                Note = "Limited by proportional PIT amount."
            });
        }

        var finalTaxAfterDiscount = Math.Max(0m, estimatedTaxPLN);
        var remainingTaxPLN = finalTaxAfterDiscount - taxPaidPLN;
        var overpayment = remainingTaxPLN < 0m ? Math.Abs(remainingTaxPLN) : 0m;
        if (remainingTaxPLN < 0m) remainingTaxPLN = 0m;

        breakdown.Add(new CalculationBreakdownItem { Section = "payment", Label = "Tax already paid / withheld", Amount = taxPaidPLN, Currency = "PLN" });
        breakdown.Add(new CalculationBreakdownItem
        {
            Section = "summary",
            Label = "Final tax due",
            Amount = remainingTaxPLN,
            Currency = "PLN",
            Note = overpayment > 0m ? $"Overpayment: {overpayment:F2} PLN" : null
        });

        return new TaxCalculationResult
        {
            CountryCode = "PL",
            Currency = "PLN",
            TotalIncomeBGN = totalIncomePLN,
            SocialSecurityBGN = socialSecurityPLN,
            HealthInsuranceBGN = healthInsurancePLN,
            TotalTaxableIncomeBGN = totalTaxableIncomePLN + specialIncomeTaxBasePLN,
            EstimatedTaxBGN = estimatedTaxPLN,
            TaxPaidBGN = taxPaidPLN,
            RemainingTaxBGN = remainingTaxPLN,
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
                Total = appliedDeduction + (taxRegimeStr == "PROGRESSIVE" ? childTaxCredit : 0m)
            },
            DividendTax = dividendTax,
            RentTax = rentTax,
            InterestTax = interestTax,
            PropertySaleTax = propertySaleTax,
            EarlyFilingDiscount = 0m,
            FinalTaxDue = remainingTaxPLN,
            CalculationConfidence = new CalculationConfidenceResult { Level = "HIGH" },
            Breakdown = breakdown
        };
    }

    private static (decimal Children, decimal Disability, decimal Mortgage, decimal Education,
                    decimal Voluntary, decimal Donations, decimal Renovation, decimal Total)
        CalculateDeductionsPL(TaxProfile profile, decimal taxableIncome)
    {
        const decimal ChildBase = 1112.04m;
        const decimal ChildThird = 2000.04m;
        const decimal ChildFourthPlus = 2700.00m;

        var eligibleChildren = profile.Deductions.Children.Where(child =>
        {
            if (string.IsNullOrEmpty(child.BirthDate)) return false;
            if (!DateOnly.TryParse(child.BirthDate, out var birth)) return false;
            if (birth > DateOnly.FromDateTime(DateTime.Today)) return false;

            var taxYearEnd = new DateOnly(profile.TaxYear, 12, 31);
            var age = taxYearEnd.Year - birth.Year;
            if (birth.AddYears(age) > taxYearEnd) age--;

            if (age < 18) return true;
            return child.IsStudying == true || child.IsDisabled == true;
        }).ToList();

        var count = eligibleChildren.Count;
        decimal childrenDeduction = 0m;
        if (count >= 1) childrenDeduction += ChildBase;
        if (count >= 2) childrenDeduction += ChildBase;
        if (count >= 3) childrenDeduction += ChildThird;
        if (count >= 4) childrenDeduction += (count - 3) * ChildFourthPlus;

        var spouseEligible = profile.TaxClass is "KLASA_III" or "KLASA_IV";
        var spouseDeduction = profile.Deductions.Spouse.HasSpouse && spouseEligible
            ? Math.Min(profile.Deductions.Spouse.Amount, 1200m)
            : 0m;

        var dependentsDeduction = profile.Deductions.Dependents.HasDependents
            ? profile.Deductions.Dependents.Dependents.Sum(d => Math.Min(Math.Max(0m, d.Amount), 1200m))
            : 0m;

        // Ulga rehabilitacyjna (Art. 26 §1 pt 6 UPDOF):
        // This is an EXPENSE-BASED deduction — taxpayer deducts ACTUAL documented rehabilitation
        // expenses (transport, equipment, medication, etc.) up to category-specific limits.
        // There is NO fixed deduction by disability percentage in Polish law.
        // The user must enter their actual rehabilitation expenses via the medical deduction field.
        // We therefore apply the medical expenses field as an approximation for this deduction.
        var disabilityDeduction = 0m; // Handled via medicalDeduction below if HasDisability is set

        var medicalDeduction = profile.Deductions.Medical.HasMedicalExpenses
            ? Math.Min(Math.Max(0m, profile.Deductions.Medical.Amount), 7500m)
            : 0m;

        var educationDeduction = Math.Min(
            profile.Deductions.Education.Expenses.Sum(e => e.Amount), 4000m);

        var internetDeduction = profile.Deductions.Internet.HasInternetExpenses
            ? Math.Min(Math.Max(0m, profile.Deductions.Internet.Amount), 760m)
            : 0m;

        var totalDonations = profile.Deductions.Donations.Sum(d => d.Amount);
        var donationsDeduction = Math.Min(totalDonations, taxableIncome * 0.06m);

        // IKZE deduction (Art. 26 §1 pt 2b UPDOF): capped at 3× average monthly wage.
        // 2024 limit: ~9,388.80 PLN (self-employed: ~14,083.20 PLN with 1.5× multiplier).
        // NOTE: IKE contributions are NOT deductible from income — they reduce tax only on final withdrawal.
        var ikzeLimit = GetIkzeLimit(profile.TaxYear, profile.PlIsEntrepreneur == true);
        var pensionDeduction = profile.Deductions.Pension.HasPensionContributions
            ? Math.Min(profile.Deductions.Pension.Ikze, ikzeLimit)
            : 0m;
        // IKE is intentionally excluded — not an income-level deduction under UPDOF.

        // Mortgage interest deduction (ulga odsetkowa) was ABOLISHED in 2007 (Dz.U. 2006 nr 217 poz. 1588).
        // It applied only to loans taken before 31.12.2006. For post-2006 mortgages there is no deduction.
        // Therefore we do NOT calculate any mortgage deduction here.
        var mortgageDeduction = 0m;

        var voluntaryBucket = pensionDeduction + spouseDeduction + dependentsDeduction + medicalDeduction + internetDeduction;

        // mortgageDeduction is always 0 (abolished 2007); kept as named var for clarity
        var total = childrenDeduction + disabilityDeduction
                  + educationDeduction + voluntaryBucket + donationsDeduction;

        return (childrenDeduction, disabilityDeduction, mortgageDeduction,
                educationDeduction, voluntaryBucket, donationsDeduction, 0m, total);
    }

    private static decimal CalculateProgressiveTax(decimal baseAmount)
    {
        var b = Math.Max(0m, baseAmount);
        return b <= 120000m
            ? Math.Max(0m, b * 0.12m - 3600m)
            : 10800m + (b - 120000m) * 0.32m;
    }

    private static bool IsUnder26OnTaxYearEnd(string? birthDate, int taxYear)
    {
        if (string.IsNullOrEmpty(birthDate)) return false;
        if (!DateOnly.TryParse(birthDate, out var birth)) return false;

        var yearEnd = new DateOnly(taxYear, 12, 31);
        var age = yearEnd.Year - birth.Year;
        if (birth.AddYears(age) > yearEnd) age--;
        return age < 26;
    }

    /// <summary>
    /// Annual IKZE contribution limit (Art. 26 §1 pt 2b UPDOF).
    /// = 1.2 × average monthly wage × 12 (general) or × 1.8 (entrepreneur).
    /// Values are rounded per GUS announcements.
    /// </summary>
    private static decimal GetIkzeLimit(int taxYear, bool isEntrepreneur)
    {
        // Base limits per year (general taxpayer / entrepreneur)
        var (general, entrepreneur) = taxYear switch
        {
            >= 2025 => (10_407.60m, 15_611.40m),  // Projected; update when GUS publishes
            2024    => (9_388.80m,  14_083.20m),
            2023    => (8_322.00m,  12_483.00m),
            _       => (7_188.00m,  10_782.00m)
        };
        return isEntrepreneur ? entrepreneur : general;
    }

    private static decimal GetRate(string? currency, Dictionary<string, decimal> rates) =>
        rates.TryGetValue(currency ?? "PLN", out var r) ? r : 1m;

    private static decimal GetAnnualAmount(decimal amount, string? period, int? monthsActive, decimal yearFraction = 1m) =>
        period == "MONTH" ? amount * Math.Min(12, Math.Max(1, monthsActive ?? 12)) : amount * yearFraction;

    private static decimal ToPLN(decimal amount, string? currency, string? period, int? monthsActive, Dictionary<string, decimal> rates, decimal yearFraction = 1m) =>
        GetAnnualAmount(amount, period, monthsActive, yearFraction) * GetRate(currency, rates);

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
