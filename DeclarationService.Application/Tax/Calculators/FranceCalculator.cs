using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax.Calculators;

/// <summary>
/// French personal income tax calculator.
/// Legal basis: CGI (Code général des impôts), Loi de finances 2023/2024/2025.
/// </summary>
public class FranceCalculator : ICountryTaxCalculator
{
    // ── Income tax brackets (tranches d'imposition) ───────────────────────────
    // Indexed annually for inflation. Source: Loi de finances initiale (LFI).
    private static (decimal From, decimal To, decimal Rate)[] GetBrackets(int taxYear) => taxYear switch
    {
        >= 2024 => new (decimal, decimal, decimal)[]   // LFI 2025: revenu 2024, +1.8% indexation
        {
            (0m,       11_497m, 0.00m),
            (11_497m,  29_315m, 0.11m),
            (29_315m,  83_823m, 0.30m),
            (83_823m, 180_294m, 0.41m),
            (180_294m, decimal.MaxValue, 0.45m)
        },
        2023 => new (decimal, decimal, decimal)[]      // LFI 2024: revenu 2023, +4.8%
        {
            (0m,       11_294m, 0.00m),
            (11_294m,  28_797m, 0.11m),
            (28_797m,  82_341m, 0.30m),
            (82_341m, 177_106m, 0.41m),
            (177_106m, decimal.MaxValue, 0.45m)
        },
        _ => new (decimal, decimal, decimal)[]         // LFI 2023: revenu 2022, +5.4%
        {
            (0m,       10_777m, 0.00m),
            (10_777m,  27_478m, 0.11m),
            (27_478m,  78_570m, 0.30m),
            (78_570m, 168_994m, 0.41m),
            (168_994m, decimal.MaxValue, 0.45m)
        }
    };

    // ── PFU — Prélèvement Forfaitaire Unique (investment income flat tax) ─────
    // 12.8% IR + 17.2% prélèvements sociaux = 30% through 2024.
    // From 2025: proposed increase to 33% for top bracket (not yet enacted as of mid-2025; keeping 30%).
    private static decimal GetPfuRate(int taxYear) => taxYear >= 2025 ? 0.30m : 0.30m;

    // ── Salary expense abatement (abattement pour frais professionnels) ───────
    // Art. 83 CGI: 10% of salary income, min 495 EUR, max 14,171 EUR (2024).
    private const decimal SalaryAllowanceRate = 0.10m;
    private const decimal SalaryAllowanceMin  = 504m;   // 2024 (updated from 495 EUR)
    private const decimal SalaryAllowanceMax  = 14_171m; // 2024

    // ── Voluntary pension deduction (PER/PERIN) ───────────────────────────────
    // Art. 163 quatervicies CGI: 10% of net professional income of the prior year.
    // Minimum floor: 4,637 EUR (2024); Maximum ceiling: 37,094 EUR (2024, ~8× PASS).
    // We use current taxable income as a proxy for prior-year income (close enough for a wizard).
    private const decimal PerDeductionRate  = 0.10m;
    private const decimal PerFloorEUR       = 4_637m;
    private const decimal PerCeilingEUR     = 37_094m;

    // ── Donation tax credit (réduction d'impôt pour dons) ─────────────────────
    // Art. 200 CGI: credit applied against tax due (NOT an income deduction).
    // Eligible donation capped at 20% of revenu net imposable.
    // 75% rate for hardship organizations (CCAS, Restos du Cœur, DV shelters — IsPublicBenefit flag)
    //   up to €2,000 threshold (raised from €1,000 by Loi de finances 2026, effective Oct 14 2025).
    // 66% rate for general public-interest organizations.
    private const decimal DonationCapRatio          = 0.20m;
    private const decimal DonationHardshipThreshold = 2_000m;
    private const decimal DonationHardshipRate      = 0.75m;
    private const decimal DonationStandardRate      = 0.66m;

    // ── Quotient familial plafonnement ────────────────────────────────────────
    // The tax benefit per extra half-part cannot exceed 1,759 EUR (2024 income / LFI 2025).
    // Art. 197 CGI.
    private static decimal GetQfCapPerHalfPart(int taxYear) => taxYear >= 2024 ? 1_759m : 1_678m;

    // ── Micro-entrepreneur social contribution rates ───────────────────────────
    // Source: URSSAF, taux 2024 (versement libératoire ou cotisations globales).
    // Calculated on chiffre d'affaires (turnover).
    private static decimal GetMicroContributionRate(string? activityType) => activityType switch
    {
        "COMMERCIAL" => 0.123m,  // Vente de marchandises (BIC) — 12.3%
        "LIBERAL"    => 0.211m,  // Professions libérales affiliées CIPAV — 21.1%
        _            => 0.212m   // Prestations de services (BIC/BNC) — 21.2%
    };

    private static readonly HashSet<string> SpecialCategories =
        new() { "DIVIDEND", "INTEREST", "PROPERTY_SALE" };

    public string CountryCode  => "FR";
    public string BaseCurrency => "EUR";

    public TaxCalculationResult Calculate(TaxProfile profile, Dictionary<string, decimal> exchangeRates)
    {
        var breakdown         = new List<CalculationBreakdownItem>();
        var currencyBreakdown = new Dictionary<string, decimal>();
        var yearFraction      = GetResidenceFraction(profile, profile.ResidencePeriods.FirstOrDefault()?.Country ?? "FR");

        decimal totalIncomeEUR      = 0m;
        decimal taxPaidEUR          = 0m;
        decimal specialBaseEUR      = 0m;
        decimal regularIncomeEUR    = 0m;
        decimal employmentIncomeEUR = 0m;

        // Detect micro-entrepreneur before the income loop to avoid double-counting:
        // If status is MICRO_ENTREPRENEUR, self-employed revenue is handled separately (with abatement)
        // via SelfEmployedRevenue field. FREELANCE/BUSINESS entries in Incomes must be skipped.
        var isMicro = string.Equals(profile.SelfEmployedStatus, "MICRO_ENTREPRENEUR",
                          StringComparison.OrdinalIgnoreCase)
                      && (profile.SelfEmployedRevenue ?? 0m) > 0;

        foreach (var income in profile.Incomes)
        {
            var pm           = GetPeriodMultiplier(income.Period, income.MonthsActive, yearFraction);
            var annualAmount = income.GrossAmount * pm;
            var grossEUR     = annualAmount * GetRate(income.Currency, exchangeRates);

            totalIncomeEUR += grossEUR;
            taxPaidEUR     += income.TaxWithheld * pm * GetRate(income.Currency, exchangeRates);

            var curr = income.Currency ?? "EUR";
            currencyBreakdown[curr] = currencyBreakdown.GetValueOrDefault(curr) + annualAmount;

            if (SpecialCategories.Contains(income.Category))
            {
                specialBaseEUR += grossEUR;
            }
            else if (isMicro && income.Category is "FREELANCE" or "BUSINESS")
            {
                // Skip: micro-entrepreneur revenue is declared via SelfEmployedRevenue and
                // processed below with the statutory abatement. Including it here would double-count.
                // The grossEUR is still added to totalIncomeEUR above for display purposes only.
            }
            else
            {
                regularIncomeEUR += grossEUR;
                if (income.Category == "EMPLOYMENT") employmentIncomeEUR += grossEUR;
            }
        }

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "income",
            Label    = "Revenus bruts totaux / Total gross income",
            Amount   = totalIncomeEUR,
            Currency = "EUR",
            Note     = "Converti depuis toutes les devises déclarées."
        });

        // ── Social contributions for micro-entrepreneur ───────────────────────
        // If the taxpayer is a micro-entrepreneur (auto-entrepreneur), social contributions
        // are a flat % of turnover (chiffre d'affaires), calculated by URSSAF.
        // These are NOT deductible from income tax base under the micro regime.
        decimal selfEmployedContribEUR = 0m;

        if (isMicro)
        {
            var revenue = profile.SelfEmployedRevenue!.Value
                        * GetRate(profile.SelfEmployedCurrency, exchangeRates);
            var rate    = GetMicroContributionRate(profile.SelfEmployedActivityType);
            selfEmployedContribEUR = revenue * rate;

            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "social",
                Label    = "Cotisations sociales micro-entrepreneur (URSSAF)",
                Base     = revenue,
                Rate     = rate,
                Amount   = selfEmployedContribEUR,
                Currency = "EUR",
                Note     = $"Taux {rate * 100:F1}% selon activité ({profile.SelfEmployedActivityType ?? "SERVICES"}). " +
                           "Calculées sur le CA HT. Non déductibles du revenu imposable en régime micro."
            });

            // Add micro revenue to regular income (with micro abatement already implicit in the regime)
            // Under micro regime, taxable income = CA × (1 - standard abatement rate)
            // Abatement: 71% (vente), 50% (services BIC), 34% (BNC liberal)
            decimal abatementRate = profile.SelfEmployedActivityType switch
            {
                "COMMERCIAL" => 0.71m,
                "LIBERAL"    => 0.34m,
                _            => 0.50m
            };
            var microTaxableIncome = revenue * (1m - abatementRate);
            regularIncomeEUR += microTaxableIncome;

            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "income",
                Label    = $"Revenu micro-entrepreneur (après abattement {abatementRate * 100:F0}%)",
                Base     = revenue,
                Amount   = microTaxableIncome,
                Currency = "EUR",
                Note     = $"Abattement forfaitaire {abatementRate * 100:F0}% (Art. 50-0 ou 102 ter CGI)."
            });
        }
        else if (profile.IsSelfInsured == "YES" && (profile.SocialInsurance?.ContributionsPaidInFR ?? 0m) > 0)
        {
            // Regular TNS (travailleur non salarié): contributions are deductible
            var paid = profile.SocialInsurance!.ContributionsPaidInFR!.Value;
            selfEmployedContribEUR = paid;
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "social",
                Label    = "Cotisations sociales TNS (déductibles du revenu)",
                Amount   = paid,
                Currency = "EUR",
                Note     = "Cotisations RSI/SSI déductibles du bénéfice professionnel (Art. 154 bis CGI)."
            });
            regularIncomeEUR = Math.Max(0m, regularIncomeEUR - paid);
        }

        // ── Salary expense abatement (abattement 10%) ─────────────────────────
        var salaryAllowance = employmentIncomeEUR > 0m
            ? Math.Min(Math.Max(employmentIncomeEUR * SalaryAllowanceRate, SalaryAllowanceMin), SalaryAllowanceMax)
            : 0m;

        var preDeductionTaxable = Math.Max(0m, regularIncomeEUR - salaryAllowance);
        var deductions          = CalculateDeductions(profile, preDeductionTaxable);
        var appliedDeduction    = Math.Min(preDeductionTaxable, deductions.Total);
        var taxableRegularEUR   = Math.Max(0m, preDeductionTaxable - appliedDeduction);
        var donationsCredit     = CalculateDonationsCredit(profile, taxableRegularEUR);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "deduction",
            Label    = "Abattement frais professionnels 10% + déductions diverses",
            Amount   = salaryAllowance + appliedDeduction,
            Base     = regularIncomeEUR,
            Currency = "EUR",
            Note     = $"Abattement salarial {salaryAllowance:F2} EUR + déductions {appliedDeduction:F2} EUR."
        });

        // ── Quotient familial ─────────────────────────────────────────────────
        var parts     = Math.Max(1m, FamilyParts(profile));
        var capHalf   = GetQfCapPerHalfPart(profile.TaxYear);
        var baseParts = profile.FilingMode == "JOINT_SPOUSE" ? 2m : 1.5m; // 2 (couple) or 1.5 (parent isolé)
        if (profile.FilingMode == "INDIVIDUAL") baseParts = 1m;

        // Calculate tax without family parts (reference for cap)
        var taxNoChildren     = ProgressiveTax(taxableRegularEUR / baseParts, profile.TaxYear) * baseParts;
        // Tax with full quotient familial (uncapped)
        var taxWithQFUncapped = ProgressiveTax(taxableRegularEUR / parts, profile.TaxYear) * parts;

        // Extra half-parts from children
        var extraHalfParts    = (parts - baseParts) * 2m;
        var maxBenefit        = extraHalfParts * capHalf;
        var actualBenefit     = Math.Max(0m, taxNoChildren - taxWithQFUncapped);
        var cappedBenefit     = Math.Min(actualBenefit, maxBenefit);

        // Final tax after capped quotient familial
        var regularTaxEUR = Math.Max(0m, taxNoChildren - cappedBenefit);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "tax",
            Label    = $"Impôt sur le revenu (quotient familial {parts:F1} parts)",
            Amount   = regularTaxEUR,
            Base     = taxableRegularEUR / parts,
            Currency = "EUR",
            Note     = $"Plafonnement avantage familial: max {maxBenefit:F2} EUR " +
                       $"({extraHalfParts:F1} demi-parts × {capHalf:F0} EUR, Art. 197 CGI). " +
                       $"Avantage appliqué: {cappedBenefit:F2} EUR."
        });

        // ── PFU on investment income ──────────────────────────────────────────
        var pfuRate          = GetPfuRate(profile.TaxYear);
        var investmentTaxEUR = specialBaseEUR * pfuRate;

        if (investmentTaxEUR > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = $"PFU — Prélèvement Forfaitaire Unique ({pfuRate * 100:F0}%)",
                Amount   = investmentTaxEUR,
                Base     = specialBaseEUR,
                Rate     = pfuRate,
                Currency = "EUR",
                Note     = "12.8% IR + 17.2% prélèvements sociaux. Dividendes, intérêts, plus-values."
            });

        if (donationsCredit > 0m)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "credit",
                Label    = "Réduction d'impôt — dons aux œuvres (Art. 200 CGI)",
                Amount   = donationsCredit,
                Currency = "EUR",
                Note     = "75% sur les 2 000 premiers EUR (organismes d'aide aux personnes en difficulté) " +
                           "ou 66% pour les autres organismes d'intérêt général. Plafond: 20% du revenu net imposable."
            });

        var estimatedTaxEUR = Math.Max(0m, regularTaxEUR + investmentTaxEUR - donationsCredit);
        var remaining       = estimatedTaxEUR - taxPaidEUR;
        var overpayment     = remaining < 0m ? Math.Abs(remaining) : 0m;
        var remainingTaxEUR = Math.Max(0m, remaining);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "payment",
            Label    = "Impôt déjà payé / Tax already paid or withheld",
            Amount   = taxPaidEUR,
            Currency = "EUR"
        });
        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "summary",
            Label    = "Reste à payer / Final tax due",
            Amount   = remainingTaxEUR,
            Currency = "EUR",
            Note     = overpayment > 0m ? $"Remboursement: {overpayment:F2} EUR" : null
        });

        return new TaxCalculationResult
        {
            CountryCode           = "FR",
            Currency              = "EUR",
            TotalIncomeBGN        = totalIncomeEUR,
            SocialSecurityBGN     = selfEmployedContribEUR,
            HealthInsuranceBGN    = 0m,
            TotalTaxableIncomeBGN = taxableRegularEUR + specialBaseEUR,
            EstimatedTaxBGN       = estimatedTaxEUR,
            TaxPaidBGN            = taxPaidEUR,
            RemainingTaxBGN       = remainingTaxEUR,
            Overpayment           = overpayment,
            CurrencyBreakdown     = currencyBreakdown,
            Deductions            = new DeductionsBreakdown
            {
                Children   = 0m,
                Disability = deductions.Disability,
                Mortgage   = 0m,
                Education  = 0m,
                Voluntary  = deductions.Voluntary,
                Donations  = donationsCredit,
                Renovation = 0m,
                Total      = appliedDeduction
            },
            DividendTax         = investmentTaxEUR,
            RentTax             = 0m,
            InterestTax         = 0m,
            PropertySaleTax     = 0m,
            EarlyFilingDiscount = 0m,
            FinalTaxDue         = remainingTaxEUR,
            CalculationConfidence = new CalculationConfidenceResult { Level = "HIGH" },
            Breakdown           = breakdown
        };
    }

    // ── Progressive tax (per income share, then ×parts) ───────────────────────
    private static decimal ProgressiveTax(decimal baseAmount, int taxYear)
    {
        var b   = Math.Max(0m, baseAmount);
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

    // ── Quotient familial — number of fiscal parts ────────────────────────────
    // Art. 194 CGI. First two children: 0.5 part each; 3rd+: 1 part each.
    private static decimal FamilyParts(TaxProfile profile)
    {
        var n          = profile.Deductions.Children.Count;
        var childParts = n <= 2 ? n * 0.5m : 1m + (n - 2);

        return profile.FilingMode switch
        {
            "JOINT_SPOUSE"  => 2m + childParts,
            "SINGLE_PARENT" => 1.5m + childParts,
            _               => 1m + childParts
        };
    }

    // ── Income deductions ─────────────────────────────────────────────────────
    private static (decimal Disability, decimal Voluntary, decimal Total)
        CalculateDeductions(TaxProfile profile, decimal taxableIncome)
    {
        // Art. 163 quatervicies CGI — épargne retraite (PER/PERP/PERIN)
        // Cap = max(floor, min(10% × income, ceiling))
        var perCap = Math.Max(PerFloorEUR, Math.Min(Math.Max(0m, taxableIncome) * PerDeductionRate, PerCeilingEUR));
        var voluntary = Math.Min(Math.Max(0m, profile.Deductions.VoluntaryContributions.Pension), perCap);

        // Art. 157 bis CGI — disability: percentage-based floor deduction
        var disability = 0m;
        if (profile.Deductions.HasDisability)
        {
            var pct = profile.Deductions.DisabilityPercentage ?? 0;
            if (pct >= 80)
                disability = Math.Max(taxableIncome * 0.20m, 5_400m);
            else if (pct >= 50)
                disability = Math.Max(taxableIncome * 0.10m, 2_700m);
        }

        var total = voluntary + disability;
        return (disability, voluntary, total);
    }

    // ── Donations tax credit — Art. 200 CGI ───────────────────────────────────
    // This is a réduction d'impôt (deducted from tax due), NOT an income deduction.
    private static decimal CalculateDonationsCredit(TaxProfile profile, decimal taxableIncome)
    {
        var hardshipTotal = profile.Deductions.Donations
            .Where(d => d.IsPublicBenefit == true)
            .Sum(d => Math.Max(0m, d.Amount));
        var standardTotal = profile.Deductions.Donations
            .Where(d => d.IsPublicBenefit != true)
            .Sum(d => Math.Max(0m, d.Amount));
        var total = hardshipTotal + standardTotal;
        if (total <= 0m) return 0m;

        // Cap eligible donation amount at 20% of revenu net imposable
        var cap = Math.Max(0m, taxableIncome) * DonationCapRatio;
        if (total > cap)
        {
            var ratio = cap / total;
            hardshipTotal *= ratio;
            standardTotal *= ratio;
        }

        // 75% on first €2,000 of hardship donations, 66% on the rest
        var hardshipCredit = Math.Min(hardshipTotal, DonationHardshipThreshold) * DonationHardshipRate
                           + Math.Max(0m, hardshipTotal - DonationHardshipThreshold) * DonationStandardRate;
        var standardCredit = standardTotal * DonationStandardRate;

        return hardshipCredit + standardCredit;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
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
