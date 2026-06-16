using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax.Calculators;

/// <summary>
/// Bulgarian personal income tax calculator.
/// Legal basis: ЗДДФЛ (Закон за данъците върху доходите на физическите лица), 2024 edition.
/// </summary>
public class BulgariaCalculator : ICountryTaxCalculator
{
    // Art. 48 ЗДДФЛ — flat PIT rate
    private const decimal TaxRate = 0.10m;

    // Social security rates for self-insured persons (самоосигуряващи се лица).
    // Source: КСО + ЗЗДРАВНО, 2024.
    // Self-insured pay BOTH employer and employee shares on their chosen insurable base.
    //   ДОО (pension):   14.8% (born after 1959)  + ДЗПО 5% = 19.8% total
    //   ДОО (pension):   19.8% (born before 1960, no ДЗПО)   = 19.8% total
    // Both birth-year groups pay the same combined 19.8% pension rate.
    private const decimal PensionRate        = 0.198m;  // ДОО + ДЗПО combined (self-insured, both shares)
    private const decimal HealthInsuranceRate = 0.08m;  // НЗОК full rate (Art. 40 ЗЗО, self-insured)

    // Employee-side social contribution rates (withheld from gross salary by employer).
    // Source: КСО чл. 6, ал. 3; ЗЗО чл. 40, ал. 1, т. 1; 2024 rates.
    //   ДОО employee share:   7.58% (born after 1959)
    //   ДЗПО employee share:  2.20% (born after 1959, КСО чл. 157, ал. 3)
    //   НЗОК employee share:  3.20%
    //   Total employee:      12.98%
    private const decimal EmployeeSocialRate = 0.1298m;

    // Monthly insurable income thresholds (BGN), 2024 values.
    // Updated from 01.04.2025 — handled dynamically via GetInsurableThresholds().
    private const int DefaultMinMonthlyIncome = 933;
    private const int DefaultMaxMonthlyIncome = 3750;

    // Art. 48 ал. 2 ЗДДФЛ — ET (Едноличен търговец) flat PIT rate (15%).
    // Distinct from the general 10% rate that applies to Свободна практика and all other income.
    private const decimal EtTaxRate = 0.15m;

    // Art. 29 ал. 1 т. 3 ЗДДФЛ — normative expense deduction for liberal professions
    // (свободна практика, freelance, royalties): 25% of gross income.
    private const decimal SvobodnaNormativeExpensePct = 0.25m;

    // ТЗПБ — задължителна застраховка "Трудова злополука и професионална болест" (КСО чл. 12).
    // Paid by self-insured persons at a rate announced annually by the Council of Ministers.
    // Average rate for most activity groups: ~0.7% of insurable income.
    private const decimal AccidentInsuranceRate = 0.007m;

    // Art. 38а ЗДДФЛ (in force since 01.01.2020):
    // Bank-deposit interest in licensed EU/EEA credit institutions → 8% final withholding tax.
    // Withheld at source by the bank; NOT included in the annual tax return.
    private const decimal BankInterestFinalRate = 0.08m;

    // Art. 38 §1 ЗДДФЛ — dividend tax (final withholding tax).
    // The statutory rate remains 5% as of 2024; no rate increase has been enacted.
    // Source: ЗДДФЛ чл. 38, ал. 1 (действаща редакция ДВ бр. 98/2018).
    // Note: A proposal to raise to 7% for 2025 income was discussed but not enacted as of mid-2025.
    private static decimal GetDividendRate(int taxYear) => taxYear switch
    {
        _  => 0.05m    // 5% — чл. 38, ал. 1 ЗДДФЛ (всі роки, включаючи 2024)
    };

    // Art. 22г ЗДДФЛ — home renovation deduction (in force since 2019).
    // Maximum 2,000 BGN per year for labour paid to VAT-registered contractors.
    private const decimal RenovationDeductionLimit = 2000m;

    private static readonly HashSet<string> EmployerPaidCategories   = new() { "EMPLOYMENT", "PENSION" };
    private static readonly HashSet<string> SelfInsuredCategories    = new() { "FREELANCE", "RENT", "ROYALTY", "OTHER" };

    // Static fallback rates (BGN per 1 unit of each currency).
    // Used when the live rate service is unavailable or does not return a rate for the currency.
    private static readonly Dictionary<string, decimal> FallbackRates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["BGN"] = 1m, ["EUR"] = 1.95583m, ["USD"] = 1.80m,
        ["GBP"] = 2.31m, ["PLN"] = 0.45m, ["UAH"] = 0.045m, ["CZK"] = 0.078m
    };

    // ── Year-dependent deduction limits (чл. 22в, 18, 22г ЗДДФЛ) ─────────────
    /// <summary>
    /// Children tax deduction (чл. 22в ЗДДФЛ).
    /// Major reform in 2023: amounts increased ~10× (ДВ бр. 17/2023).
    /// </summary>
    private static (decimal One, decimal Two, decimal ThreePlus, decimal DisabledBonus)
        GetChildDeductionAmounts(int taxYear) => taxYear >= 2023
            ? (6_000m, 12_000m, 18_000m, 12_000m)   // 2023+: нові суми (ДВ бр. 17/2023)
            : (600m,   1_200m,  1_800m,  2_400m);    // до 2022: старі суми

    /// <summary>
    /// Disability deduction (чл. 18 ЗДДФЛ, ≥50% disability).
    /// 2023+: 7 920 BGN; 2022: 7 140 BGN; 2021: 6 660 BGN.
    /// </summary>
    private static decimal GetDisabilityDeduction(int taxYear) => taxYear switch
    {
        >= 2023 => 7_920m,
        2022    => 7_140m,
        2021    => 6_660m,
        _       => 6_660m
    };

    /// <summary>
    /// Education expense deduction max (чл. 22в ЗДДФЛ).
    /// 2023+: 5 000 BGN; до 2022: 1 000 BGN.
    /// </summary>
    private static decimal GetEducationDeductionMax(int taxYear) =>
        taxYear >= 2023 ? 5_000m : 1_000m;

    public string CountryCode   => "BG";
    public string BaseCurrency  => "BGN";

    public TaxCalculationResult Calculate(TaxProfile profile, Dictionary<string, decimal> exchangeRates)
    {
        // Self-employed persons (Свободна практика / ET) have a distinct tax path:
        // revenue declared via SelfEmployedRevenue, not via the Incomes list.
        var status = profile.SelfEmployedStatus ?? "";
        if (status is "SVOBODNA_PRAKTIKA" or "ET_BG")
            return CalculateSelfEmployed(profile, exchangeRates);
        var breakdown      = new List<CalculationBreakdownItem>();
        var currencyBreakdown = new Dictionary<string, decimal>();
        var yearFraction   = GetResidenceFraction(profile, profile.ResidencePeriods.FirstOrDefault()?.Country ?? "BG");
        var (minMonthly, maxMonthly) = GetInsurableThresholds(profile.TaxYear);

        decimal totalIncomeBGN      = 0m;
        decimal taxPaidBGN          = 0m;
        decimal employerPaidTaxBGN  = 0m;

        // ── Separate income buckets ────────────────────────────────────────────
        decimal employmentIncomeBGN  = 0m;
        decimal selfInsuredIncomeBGN = 0m;
        decimal dividendIncomeBGN    = 0m;
        decimal bankInterestBGN      = 0m;  // 8% final tax — withheld at source, just for display
        decimal otherInterestBGN     = 0m;  // 10% regular PIT
        decimal rentIncomeBGN        = 0m;
        decimal propertySaleIncomeBGN= 0m;
        int residentialOtherExemptCount = 0; // tracks up to 2 RESIDENTIAL_OTHER exemptions (Art. 13 §1 т.2)

        // ── Process each income item ───────────────────────────────────────────
        foreach (var income in profile.Incomes)
        {
            var rate             = GetRate(income.Currency, exchangeRates);
            var pm               = GetPeriodMultiplier(income.Period, income.MonthsActive, yearFraction);
            var annualAmount     = income.GrossAmount * pm;
            var isEmployerPaid   = EmployerPaidCategories.Contains(income.Category);

            decimal grossBGN;
            if (isEmployerPaid)
            {
                // User enters NET salary; reconstruct GROSS using what was withheld.
                var netBGN   = annualAmount * rate;
                var pitPaid  = income.PitPaid == true;
                var esvPaid  = income.EsvPaid == true;

                // Net-to-Gross for EMPLOYMENT (КСО чл.6 + ЗЗО чл.40 + ЗДДФЛ чл.42).
                // Bulgarian PIT is calculated on GROSS minus employee social contributions
                // (not on full gross), so the deductions are NOT independent:
                //   social = gross × 12.98%
                //   PIT    = (gross − social) × 10% = gross × (1 − 0.1298) × 0.10 = gross × 0.08702
                //   net    = gross × (1 − 0.1298) × (1 − 0.10) = gross × 0.78318
                // → gross = net / ((1 − EmployeeSocialRate) × (1 − TaxRate))
                grossBGN = (pitPaid, esvPaid) switch
                {
                    (true, true)   => netBGN / ((1m - EmployeeSocialRate) * (1m - TaxRate)),
                    (true, false)  => netBGN / (1m - TaxRate),          // only PIT withheld
                    (false, true)  => netBGN / (1m - EmployeeSocialRate), // only social withheld
                    (false, false) => netBGN                              // entered as gross
                };

                // Credit withheld PIT
                if (pitPaid)
                {
                    var withheld = income.TaxWithheld > 0
                        ? income.TaxWithheld * pm * rate
                        : grossBGN * TaxRate;
                    employerPaidTaxBGN += withheld;
                }

                employmentIncomeBGN += grossBGN;
            }
            else
            {
                grossBGN = annualAmount * rate;
                taxPaidBGN += income.TaxWithheld * pm * rate;
            }

            totalIncomeBGN += grossBGN;

            var curr = income.Currency ?? "BGN";
            currencyBreakdown[curr] = currencyBreakdown.GetValueOrDefault(curr) + annualAmount;

            // Bucket assignment
            switch (income.Category)
            {
                case "DIVIDEND":
                    dividendIncomeBGN += grossBGN;
                    break;
                case "INTEREST":
                    // Bank deposits → 8% final tax (withheld at source, not in annual return)
                    // Other interest (P2P, bonds) → regular 10% PIT
                    if (string.Equals(income.InterestType, "BANK_DEPOSIT", StringComparison.OrdinalIgnoreCase))
                        bankInterestBGN += grossBGN;
                    else
                        otherInterestBGN += grossBGN;
                    break;
                case "RENT":
                    rentIncomeBGN += grossBGN;
                    break;
                case "PROPERTY_SALE":
                    // Determine if exempt (Art. 13 para 1 pt 1/2 ЗДДФЛ).
                    // Tax base = sale price − acquisition cost (Art. 33 ал. 1 ЗДДФЛ).
                    // If purchase price is unknown, the full sale amount is taxed (conservative).
                    if (!IsPropertySaleExempt(income, breakdown, ref residentialOtherExemptCount))
                    {
                        var purchaseBGN = (income.PropertyPurchasePrice ?? 0m) * rate;
                        var gainBGN     = Math.Max(0m, grossBGN - purchaseBGN);
                        propertySaleIncomeBGN += gainBGN;
                        if (purchaseBGN > 0m)
                            breakdown.Add(new CalculationBreakdownItem
                            {
                                Section  = "deduction",
                                Label    = "Придобивна стойност на имота (Art. 33 ал. 1 ЗДДФЛ)",
                                Base     = grossBGN,
                                Amount   = purchaseBGN,
                                Currency = "BGN",
                                Note     = $"База за данъка: {gainBGN:F2} BGN (продажна цена − придобивна стойност)."
                            });
                    }
                    break;
                case "EMPLOYMENT":
                case "PENSION":
                    // already in employmentIncomeBGN
                    break;
                default:
                    // FREELANCE, ROYALTY, OTHER → self-insured bucket
                    selfInsuredIncomeBGN += grossBGN;
                    break;
            }
        }

        // Regular taxable base: employment + self-insured.
        // Rent, interest, property sale, dividends are taxed separately below.
        var regularIncomeBGN = employmentIncomeBGN + selfInsuredIncomeBGN;

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "income",
            Label    = "Загальний брутто-дохід / Total gross income",
            Amount   = totalIncomeBGN,
            Currency = "BGN",
            Note     = "Конвертовано з усіх введених валют / Converted from all declared currencies."
        });

        taxPaidBGN += employerPaidTaxBGN;
        if (employerPaidTaxBGN > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "payment",
                Label    = "Утриманий роботодавцем ПДФО / Employer-withheld PIT",
                Amount   = employerPaidTaxBGN,
                Rate     = TaxRate,
                Currency = "BGN",
                Note     = "Нараховано з нетто-доходу та зараховано як вже сплачений."
            });

        // ── Bank-deposit interest: 8% final tax (informational only) ──────────
        if (bankInterestBGN > 0)
        {
            var bankTax = bankInterestBGN * BankInterestFinalRate;
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = "Відсотки за банківськими депозитами — фінальний податок 8%",
                Base     = bankInterestBGN,
                Rate     = BankInterestFinalRate,
                Amount   = bankTax,
                Currency = "BGN",
                Note     = "Art. 38а ЗДДФЛ: утримується банком при нарахуванні; у річну декларацію не включається. " +
                           "Якщо банк вже утримав податок — поставте суму в поле «Утриманий податок»."
            });
            // These taxes are expected to be already withheld; credit them
            taxPaidBGN += bankTax;
        }

        // ── Social security (self-insured only) ───────────────────────────────
        var hasSelfInsured = profile.IsSelfInsured == "YES" ||
            profile.Incomes.Any(i => SelfInsuredCategories.Contains(i.Category));

        decimal pensionContribBGN  = 0m;
        decimal healthContribBGN   = 0m;

        if (hasSelfInsured)
        {
            // Insurable base: monthly average of self-insured income, clamped to [min, max]
            var monthlyAvg      = selfInsuredIncomeBGN / 12m;
            var insurableMonthly= Math.Max(minMonthly, Math.Min(maxMonthly, monthlyAvg));
            var annualInsurable = insurableMonthly * 12m;

            var calcPension  = annualInsurable * PensionRate;
            var calcHealth   = annualInsurable * HealthInsuranceRate;

            // Subtract already-paid contributions (split 71/29 matching pension/health weight)
            var paid    = profile.SocialInsurance?.ContributionsPaidInBG ?? 0m;
            var paidPension = paid * 0.71m;
            var paidHealth  = paid * 0.29m;

            pensionContribBGN = Math.Max(0m, calcPension - paidPension);
            healthContribBGN  = Math.Max(0m, calcHealth  - paidHealth);

            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "social",
                Label    = "ДОО + ДЗПО (пенсійне страхування самоосигуряваща се особа)",
                Base     = annualInsurable,
                Rate     = PensionRate,
                Amount   = pensionContribBGN,
                Currency = "BGN",
                Note     = $"19.8% від осигурителния доход ({minMonthly}–{maxMonthly} BGN/мес). " +
                           "Самоосигуряващите се платят и работодателска, и работническа частина."
            });
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "social",
                Label    = "НЗОК (здравно осигуряване самоосигуряваща се особа)",
                Base     = annualInsurable,
                Rate     = HealthInsuranceRate,
                Amount   = healthContribBGN,
                Currency = "BGN",
                Note     = "8% от осигурителния доход (Art. 40 ЗЗО)."
            });
        }

        // ── Special income taxes ───────────────────────────────────────────────
        var dividendRate = GetDividendRate(profile.TaxYear);
        var dividendTax  = dividendIncomeBGN * dividendRate;

        // Rent: 10% normative expense deduction (Art. 31 §1 ЗДДФЛ), then 10% PIT
        var rentAfterDeduction = rentIncomeBGN * 0.90m;
        var rentTax            = rentAfterDeduction * TaxRate;

        // Other interest (non-bank): 10% PIT
        var otherInterestTax = otherInterestBGN * TaxRate;

        // Property sale: 10% on taxable amount
        var propertySaleTax = propertySaleIncomeBGN * TaxRate;

        if (dividendTax > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = "Данък върху дивидентите (Art. 38 §1 ЗДДФЛ)",
                Base     = dividendIncomeBGN,
                Rate     = dividendRate,
                Amount   = dividendTax,
                Currency = "BGN",
                Note     = $"Ставка за {profile.TaxYear} рік: {dividendRate * 100:F0}%."
            });

        if (rentTax > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = "Данък наем (Art. 31 + Art. 48 ЗДДФЛ)",
                Base     = rentAfterDeduction,
                Rate     = TaxRate,
                Amount   = rentTax,
                Currency = "BGN",
                Note     = "Нормативен разход 10% → облагаема основа 90% от брутен наем."
            });

        if (otherInterestTax > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = "Данък лихви (небанкови) / Non-bank interest tax",
                Base     = otherInterestBGN,
                Rate     = TaxRate,
                Amount   = otherInterestTax,
                Currency = "BGN",
                Note     = "Лихви по небанкови инструменти (P2P, облигації до 2014 р. тощо) — 10%."
            });

        if (propertySaleTax > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = "Данък продажба имот / Property sale tax",
                Base     = propertySaleIncomeBGN,
                Rate     = TaxRate,
                Amount   = propertySaleTax,
                Currency = "BGN",
                Note     = "Оподатковуваний продаж після застосування правил звільнення (Art. 13 ЗДДФЛ)."
            });

        // ── Regular income: deductions ────────────────────────────────────────
        var regularTaxable = Math.Max(0m, regularIncomeBGN - pensionContribBGN - healthContribBGN);
        var deductions     = CalculateDeductions(profile, regularTaxable);

        // Art. 22 ЗДДФЛ: combined deductions cannot exceed 50% of taxable income
        var maxDeduction     = regularTaxable * 0.50m;
        var appliedDeduction = Math.Min(deductions.Total, maxDeduction);
        var totalTaxable     = Math.Max(0m, regularTaxable - appliedDeduction);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "deduction",
            Label    = "Данъчни облекчения (деца, инвалидност, ипотека, образование, дарения, ремонт)",
            Base     = regularTaxable,
            Amount   = appliedDeduction,
            Currency = "BGN",
            Note     = $"Ліміт: 50% від оподатковуваного доходу = {maxDeduction:F2} BGN (Art. 22 ЗДДФЛ)."
        });

        // ── PIT on regular income ─────────────────────────────────────────────
        var regularTax = totalTaxable * TaxRate;

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "tax",
            Label    = "ПДФО (Art. 48 ЗДДФЛ) — 10%",
            Base     = totalTaxable,
            Rate     = TaxRate,
            Amount   = regularTax,
            Currency = "BGN"
        });

        // ── Total tax ─────────────────────────────────────────────────────────
        var estimatedTax = regularTax + dividendTax + rentTax + otherInterestTax + propertySaleTax;
        var remaining    = estimatedTax - taxPaidBGN;
        var overpayment  = remaining < 0m ? Math.Abs(remaining) : 0m;
        var remainingTax = Math.Max(0m, remaining);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "payment",
            Label    = "Вже сплачено / утримано / Tax already paid or withheld",
            Amount   = taxPaidBGN,
            Currency = "BGN"
        });
        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "summary",
            Label    = "Залишок до сплати / Final tax due",
            Amount   = remainingTax,
            Currency = "BGN",
            Note     = overpayment > 0m ? $"Преплата: {overpayment:F2} BGN" : null
        });

        return new TaxCalculationResult
        {
            CountryCode            = "BG",
            Currency               = "BGN",
            TotalIncomeBGN         = totalIncomeBGN,
            SocialSecurityBGN      = pensionContribBGN,
            HealthInsuranceBGN     = healthContribBGN,
            TotalTaxableIncomeBGN  = totalTaxable + dividendIncomeBGN + rentAfterDeduction
                                     + otherInterestBGN + propertySaleIncomeBGN,
            EstimatedTaxBGN        = estimatedTax,
            TaxPaidBGN             = taxPaidBGN,
            RemainingTaxBGN        = remainingTax,
            Overpayment            = overpayment,
            CurrencyBreakdown      = currencyBreakdown,
            Deductions             = new DeductionsBreakdown
            {
                Children   = deductions.Children,
                Disability = deductions.Disability,
                Mortgage   = deductions.Mortgage,
                Education  = deductions.Education,
                Voluntary  = deductions.Voluntary,
                Donations  = deductions.Donations,
                Renovation = deductions.Renovation,
                Total      = appliedDeduction
            },
            DividendTax        = dividendTax,
            RentTax            = rentTax,
            InterestTax        = otherInterestTax,
            PropertySaleTax    = propertySaleTax,
            EarlyFilingDiscount = 0m,
            FinalTaxDue        = remainingTax,
            CalculationConfidence = new CalculationConfidenceResult { Level = "HIGH" },
            Breakdown          = breakdown
        };
    }

    // ── Self-employed path (Свободна практика / ET_BG) ───────────────────────
    /// <summary>
    /// Separate calculation path for self-insured persons who declare income via
    /// SelfEmployedRevenue (wizard step selfemployed_financials).
    /// <para>
    /// Свободна практика (Art. 29 ал. 1 т. 3 ЗДДФЛ): 25% normative expense deduction, 10% PIT.
    /// ET (Art. 48 ал. 2 ЗДДФЛ): 25% normative expense deduction (or actual), 15% PIT.
    /// Social contributions (ДОО+ДЗПО+НЗОК) on declared monthly base clamped to legal thresholds.
    /// </para>
    /// </summary>
    private TaxCalculationResult CalculateSelfEmployed(
        TaxProfile profile, Dictionary<string, decimal> exchangeRates)
    {
        var breakdown      = new List<CalculationBreakdownItem>();
        var (minMonthly, maxMonthly) = GetInsurableThresholds(profile.TaxYear);
        var isET           = profile.SelfEmployedStatus == "ET_BG";
        var pitRate        = isET ? EtTaxRate : TaxRate;
        var statusLabel    = isET ? "ЕТ (Едноличен търговец)" : "Свободна практика";

        // Revenue → BGN
        var seRate         = GetRate(profile.SelfEmployedCurrency, exchangeRates);
        var grossRevenueBGN= (profile.SelfEmployedRevenue ?? 0m) * seRate;

        // Expense deduction: standard 25% (Art. 29) or actual documented expenses, whichever is lower
        decimal expensesBGN;
        if (profile.SelfEmployedUseStandardExpenses)
            expensesBGN = grossRevenueBGN * SvobodnaNormativeExpensePct;
        else
            expensesBGN = Math.Min(
                (profile.SelfEmployedExpenses ?? 0m) * seRate,
                grossRevenueBGN);

        var taxBaseBGN = Math.Max(0m, grossRevenueBGN - expensesBGN);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "income",
            Label    = $"{statusLabel}: валовий дохід",
            Amount   = grossRevenueBGN,
            Currency = "BGN",
            Note     = profile.SelfEmployedCurrency is not null and not "BGN"
                ? $"Перераховано з {profile.SelfEmployedCurrency} за курсом {seRate:F5}"
                : null
        });
        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "deduction",
            Label    = $"Нормативен разход ({(profile.SelfEmployedUseStandardExpenses ? "25% стандарт Art. 29 ЗДДФЛ" : "фактичні витрати")})",
            Base     = grossRevenueBGN,
            Rate     = profile.SelfEmployedUseStandardExpenses ? SvobodnaNormativeExpensePct : null,
            Amount   = expensesBGN,
            Currency = "BGN"
        });

        // Social contributions — on declared monthly insurable income clamped to legal thresholds.
        // Self-insured persons may choose any monthly base between min and max.
        // We approximate it as taxBaseBGN / 12 (full-year assumption).
        var monthlyAvg       = taxBaseBGN / 12m;
        var insurableMonthly = Math.Max(minMonthly, Math.Min(maxMonthly, monthlyAvg));
        var annualInsurable  = insurableMonthly * 12m;

        var pensionContrib   = annualInsurable * PensionRate;
        var healthContrib    = annualInsurable * HealthInsuranceRate;
        var accidentContrib  = annualInsurable * AccidentInsuranceRate;

        // Credit already-paid advance social contributions (split by weight: 71% pension / 26% health / 3% accident)
        var paid        = profile.SocialInsurance?.ContributionsPaidInBG ?? 0m;
        pensionContrib  = Math.Max(0m, pensionContrib  - paid * 0.71m);
        healthContrib   = Math.Max(0m, healthContrib   - paid * 0.26m);
        accidentContrib = Math.Max(0m, accidentContrib - paid * 0.03m);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "social",
            Label    = "ДОО + ДЗПО (пенсійне страхування) — 19.8%",
            Base     = annualInsurable,
            Rate     = PensionRate,
            Amount   = pensionContrib,
            Currency = "BGN",
            Note     = $"19.8% від осигурителния доход ({minMonthly}–{maxMonthly} BGN/мес)."
        });
        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "social",
            Label    = "НЗОК (здравно осигуряване) — 8%",
            Base     = annualInsurable,
            Rate     = HealthInsuranceRate,
            Amount   = healthContrib,
            Currency = "BGN",
            Note     = "8% (Art. 40 ЗЗО)."
        });
        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "social",
            Label    = "ТЗПБ (злополука и болест) — ~0.7%",
            Base     = annualInsurable,
            Rate     = AccidentInsuranceRate,
            Amount   = accidentContrib,
            Currency = "BGN",
            Note     = "КСО чл. 12 — задължителна застраховка за самоосигуряващи се лица."
        });

        // Personal deductions (Art. 18, 22б, 22в, 22г, 19 ЗДДФЛ) are available to self-employed
        // persons on the taxable base AFTER the normative expense deduction.
        // The 50% combined deduction cap applies here too (Art. 22 ЗДДФЛ).
        var deductions       = CalculateDeductions(profile, taxBaseBGN);
        var maxDeduction     = taxBaseBGN * 0.50m;
        var appliedDeduction = Math.Min(deductions.Total, maxDeduction);
        var taxableAfterDeductions = Math.Max(0m, taxBaseBGN - appliedDeduction);

        if (appliedDeduction > 0m)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "deduction",
                Label    = "Особисті данъчни облекчения (деца, інвалідність, ипотека та ін.)",
                Base     = taxBaseBGN,
                Amount   = appliedDeduction,
                Currency = "BGN",
                Note     = $"Ліміт 50% від бази = {maxDeduction:F2} BGN (Art. 22 ЗДДФЛ)."
            });

        // PIT is calculated on (taxBase after normative expenses) minus (personal deductions).
        // Social contributions are NOT deducted from the PIT base for Свободна практика / ET.
        var regularTax = taxableAfterDeductions * pitRate;

        // Credit advance PIT payments (авансов данък, чл. 67а ЗДДФЛ)
        var advanceTaxPaid = profile.SocialInsurance?.AdvanceTaxPaidBG ?? 0m;

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "tax",
            Label    = $"ПДФО {statusLabel} (Art. 48 ЗДДФЛ) — {pitRate * 100:F0}%",
            Base     = taxableAfterDeductions,
            Rate     = pitRate,
            Amount   = regularTax,
            Currency = "BGN"
        });

        if (advanceTaxPaid > 0m)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "payment",
                Label    = "Авансов данък (чл. 67а ЗДДФЛ) — вже сплачено",
                Amount   = advanceTaxPaid,
                Currency = "BGN"
            });

        var estimatedTax  = regularTax;
        var remaining     = estimatedTax - advanceTaxPaid;
        var overpayment   = remaining < 0m ? Math.Abs(remaining) : 0m;
        var remainingTax  = Math.Max(0m, remaining);
        var finalTaxDue   = remainingTax + pensionContrib + healthContrib + accidentContrib;

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "summary",
            Label    = "Залишок до сплати (ПДФО + соціальні)",
            Amount   = finalTaxDue,
            Currency = "BGN",
            Note     = overpayment > 0m ? $"Преплата ПДФО: {overpayment:F2} BGN" : null
        });

        return new TaxCalculationResult
        {
            CountryCode            = "BG",
            Currency               = "BGN",
            TotalIncomeBGN         = grossRevenueBGN,
            SocialSecurityBGN      = pensionContrib + accidentContrib,
            HealthInsuranceBGN     = healthContrib,
            TotalTaxableIncomeBGN  = taxableAfterDeductions,
            EstimatedTaxBGN        = estimatedTax,
            TaxPaidBGN             = advanceTaxPaid,
            RemainingTaxBGN        = remainingTax,
            Overpayment            = overpayment,
            CurrencyBreakdown      = new Dictionary<string, decimal>
            {
                [profile.SelfEmployedCurrency ?? "BGN"] = profile.SelfEmployedRevenue ?? 0m
            },
            Deductions             = new DeductionsBreakdown
            {
                Children   = deductions.Children,
                Disability = deductions.Disability,
                Mortgage   = deductions.Mortgage,
                Education  = deductions.Education,
                Voluntary  = deductions.Voluntary,
                Donations  = deductions.Donations,
                Renovation = deductions.Renovation,
                Total      = appliedDeduction + expensesBGN  // normative expense + personal deductions
            },
            FinalTaxDue            = finalTaxDue,
            CalculationConfidence  = new CalculationConfidenceResult { Level = "HIGH" },
            Breakdown              = breakdown
        };
    }

    // ── Property sale exemption (Art. 13 para 1 pts 1–2 ЗДДФЛ) ───────────────
    /// <summary>
    /// Returns true if the property sale is exempt from BG income tax.
    /// Art. 13 §1 т.1 ЗДДФЛ: ОСНОВНО жилище — звільнено при притежаване > 3 г.
    /// Art. 13 §1 т.2 ЗДДФЛ: до ДВА жилищни имота — звільнено при притежаване > 5 г.
    /// Всі інші (commercial, land) — НЕ звільнені.
    /// </summary>
    // Tracks RESIDENTIAL_OTHER exemptions granted within a single calculation pass.
    // Art. 13 §1 т.2 allows up to 2 other residential properties (beyond primary) to be exempt.
    private static bool IsPropertySaleExempt(
        IncomeItem income, List<CalculationBreakdownItem> breakdown,
        ref int residentialOtherExemptCount)
    {
        var years    = income.PropertyHoldingYears ?? 0;
        var saleType = income.PropertySaleType ?? "";

        // Art. 13 §1 т.1: ОСНОВНЕ житло (RESIDENTIAL_PRIMARY), власність > 3 роки → звільнено
        if (saleType == "RESIDENTIAL_PRIMARY" && years > 3)
        {
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "deduction",
                Label    = "Звільнення від ПДФО — продаж основного житла (Art. 13 §1 т.1 ЗДДФЛ)",
                Amount   = income.GrossAmount,
                Currency = income.Currency ?? "BGN",
                Note     = $"Основне житло у власності {years} р. (>3 р.) → звільнено від оподаткування."
            });
            return true;
        }

        // Art. 13 §1 т.2: ІНШЕ житло (RESIDENTIAL_OTHER), до 2 обʼєктів, власність > 5 років → звільнено
        if (saleType == "RESIDENTIAL_OTHER" && years > 5 && residentialOtherExemptCount < 2)
        {
            residentialOtherExemptCount++;
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "deduction",
                Label    = $"Звільнення від ПДФО — продаж іншого житла №{residentialOtherExemptCount} (Art. 13 §1 т.2 ЗДДФЛ)",
                Amount   = income.GrossAmount,
                Currency = income.Currency ?? "BGN",
                Note     = $"Жилищен имот у власності {years} р. (>5 р.) → звільнено (об'єкт {residentialOtherExemptCount}/2)."
            });
            return true;
        }

        // COMMERCIAL, LAND, OTHER — не звільнені
        return false;
    }

    // ── Deduction calculation ─────────────────────────────────────────────────
    private static (decimal Children, decimal Disability, decimal Mortgage, decimal Education,
                    decimal Voluntary, decimal Donations, decimal Renovation, decimal Total)
        CalculateDeductions(TaxProfile profile, decimal taxableIncome)
    {
        // Art. 22в ЗДДФЛ — children (tax credit; amounts are year-dependent)
        var (childOne, childTwo, childThreePlus, childDisabledBonus) =
            GetChildDeductionAmounts(profile.TaxYear);

        // Art. 22в ЗДДФЛ: deduction covers children under 18 at the START of the tax year.
        // The year a child turns 18 is the last eligible year (НАП practice).
        // We check age on Jan 1 of the tax year = age on Dec 31 of the previous year.
        // Adult disabled children qualify under Art. 18 (disability deduction) separately.
        var eligible = profile.Deductions.Children.Where(c =>
        {
            var ageAtYearStart = GetChildAge(c.BirthDate, profile.TaxYear - 1); // age on Dec 31 of prev year = age on Jan 1 of tax year
            if (ageAtYearStart == null) return false;
            return ageAtYearStart < 18; // was a minor at the start of the tax year → eligible for full year
        }).ToList();

        var count = eligible.Count;
        decimal childrenDeduction = count switch
        {
            1    => childOne,
            2    => childTwo,
            >= 3 => childThreePlus,
            _    => 0m
        };
        childrenDeduction += eligible.Count(c => c.IsDisabled == true) * childDisabledBonus;

        // Art. 18 ЗДДФЛ — disability (≥ 50%); amount is year-dependent
        decimal disabilityDeduction = 0m;
        if (profile.Deductions.HasDisability && (profile.Deductions.DisabilityPercentage ?? 0) >= 50)
            disabilityDeduction = GetDisabilityDeduction(profile.TaxYear);

        // Art. 22б ЗДДФЛ — mortgage interest for primary residence (young family)
        decimal mortgageDeduction = 0m;
        if (profile.Deductions.MortgageInterest.HasMortgage &&
            profile.Deductions.MortgageInterest.IsYoungFamily &&
            profile.Deductions.MortgageInterest.PropertyType == "PRIMARY")
            mortgageDeduction = Math.Min(profile.Deductions.MortgageInterest.InterestPaid, 10_000m);

        // Art. 22в ЗДДФЛ — education expenses; limit is year-dependent
        var educationDeduction = Math.Min(
            profile.Deductions.Education.Expenses.Sum(e => e.Amount),
            GetEducationDeductionMax(profile.TaxYear));

        // Art. 19 ЗДДФЛ — voluntary pension + health insurance.
        // Each type is capped INDIVIDUALLY at 10% of taxable income (чл. 19, ал. 2 ЗЗДО/КСО).
        // Combined maximum = 20% of taxable income (10% pension + 10% health separately).
        var voluntaryPension = taxableIncome > 0
            ? Math.Min(profile.Deductions.VoluntaryContributions.Pension, taxableIncome * 0.10m)
            : profile.Deductions.VoluntaryContributions.Pension;
        var voluntaryHealth  = taxableIncome > 0
            ? Math.Min(profile.Deductions.VoluntaryContributions.Health,  taxableIncome * 0.10m)
            : profile.Deductions.VoluntaryContributions.Health;
        var voluntaryDeduction = voluntaryPension + voluntaryHealth;

        // Art. 22 §1 ЗДДФЛ — charitable donations
        // Deductible amount = full donation sum, capped at % of taxable income per recipient type:
        //   • Public-benefit organizations (ЗЮЛНЦ Art. 38): up to 15% of taxable income
        //   • Other eligible charities (hospitals, schools, etc.): up to 5% of taxable income
        // Combined cap across all donation types: 65% of annual taxable income (Art. 25 §3 ЗДДФЛ)
        var publicBenefitDonations = profile.Deductions.Donations
            .Where(d => d.IsPublicBenefit == true)
            .Sum(d => Math.Max(0m, d.Amount));
        var standardDonations = profile.Deductions.Donations
            .Where(d => d.IsPublicBenefit != true)
            .Sum(d => Math.Max(0m, d.Amount));
        var taxBase = Math.Max(0m, taxableIncome);
        var donationsDeduction = Math.Min(
            Math.Min(publicBenefitDonations, taxBase * 0.15m) + Math.Min(standardDonations, taxBase * 0.05m),
            taxBase * 0.65m);

        // Art. 22г ЗДДФЛ — home renovation (max 2 000 BGN, in force since 2019)
        var renovationDeduction = profile.Deductions.HomeRenovation.HasRenovation && profile.TaxYear >= 2019
            ? Math.Min(profile.Deductions.HomeRenovation.Amount, RenovationDeductionLimit)
            : 0m;

        var total = childrenDeduction + disabilityDeduction + mortgageDeduction
                  + educationDeduction + voluntaryDeduction + donationsDeduction + renovationDeduction;

        return (childrenDeduction, disabilityDeduction, mortgageDeduction,
                educationDeduction, voluntaryDeduction, donationsDeduction, renovationDeduction, total);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Monthly insurable income thresholds (BGN) for the given tax year.
    /// Updated from April 2025 when minimum wage rose to 1,077 BGN.
    /// </summary>
    private static (decimal Min, decimal Max) GetInsurableThresholds(int taxYear) => taxYear switch
    {
        >= 2026 => (1_213m, 4_130m), // After EUR adoption (1 EUR = 1.95583 BGN)
        2025    => (1_041m, 4_035m), // Weighted average of Q1 (933/3750) and Q2-Q4 (1077/4130)
        _       => (DefaultMinMonthlyIncome, DefaultMaxMonthlyIncome) // 933 / 3750 for ≤ 2024
    };

    private static int? GetChildAge(string birthDate, int taxYear)
    {
        if (string.IsNullOrEmpty(birthDate)) return null;
        if (!DateOnly.TryParse(birthDate, out var birth)) return null;
        if (birth > DateOnly.FromDateTime(DateTime.Today)) return null;
        var end = new DateOnly(taxYear, 12, 31);
        var age = end.Year - birth.Year;
        if (birth.AddYears(age) > end) age--;
        return age;
    }

    private static decimal GetRate(string? currency, Dictionary<string, decimal> rates)
    {
        var cur = currency ?? "BGN";
        if (rates.TryGetValue(cur, out var r)) return r;
        return FallbackRates.TryGetValue(cur, out var f) ? f : 1m;
    }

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
