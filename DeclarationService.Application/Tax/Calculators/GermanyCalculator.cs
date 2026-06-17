using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax.Calculators;

/// <summary>
/// German personal income tax calculator.
/// Legal basis: EStG (Einkommensteuergesetz), 2024/2025 edition.
/// Sources: JStG 2022/2023, Inflationsausgleichsgesetz 2024, Steuerfortentwicklungsgesetz 2025.
/// </summary>
public class GermanyCalculator : ICountryTaxCalculator
{
    // ── EStG §32a bracket parameters (year-specific) ──────────────────────────
    private record DeBrackets(decimal B1, decimal B2, decimal B3, decimal CoefA, decimal CoefB);

    private static DeBrackets GetBrackets(int taxYear) => taxYear switch
    {
        >= 2025 => new(12_096m, 17_443m, 68_480m, 979.18m, 192.59m),
        2024    => new(11_784m, 17_005m, 66_760m, 941.74m, 191.73m),
        _       => new(10_908m, 15_999m, 62_809m, 979.18m, 192.59m)  // 2023 and earlier
    };

    // ── Zone 4 (45% Reichensteuer) — §32a Abs. 1 Nr. 5 EStG ──────────────────
    // Threshold raised in 2023 (Steuerentlastungsgesetz 2022); now adjusted annually.
    private static decimal GetZone4Start(int taxYear) => taxYear switch
    {
        >= 2025 => 277_826m,  // Steuerfortentwicklungsgesetz 2025 (уточнити після набрання чинності)
        2024    => 277_826m,
        2023    => 277_826m,
        _       => 270_501m   // до 2022
    };

    // ── Solidarity surcharge (Solidaritätszuschlag) ───────────────────────────
    // Abolished for most taxpayers from 2021; still applies to high earners (§3 SolzG 1995).
    // Freigrenze (single): if ESt ≤ threshold → SolZ = 0; above → 5.5% Milderungszone, then flat.
    private const decimal SoliRate = 0.055m;
    private static decimal GetSoliThreshold(int taxYear) => taxYear switch
    {
        >= 2025 => 19_950m,   // Steuerfortentwicklungsgesetz 2025 (очікуване підвищення)
        2024    => 18_130m,
        2023    => 17_543m,
        2022    => 16_956m,
        _       => 16_956m    // 2021: перший рік часткового скасування
    };

    // ── Abgeltungssteuer — investment income final tax ─────────────────────────
    // 25% KapESt + 5.5% Soli = 26.375% (§20 i.V.m. §32d EStG). Stable.
    private const decimal InvestmentTaxRate = 0.26375m;

    // ── Sparer-Pauschbetrag (savings/investment tax-free allowance) ───────────
    // §20 Abs. 9 EStG: 1,000 EUR (single) / 2,000 EUR (joint) from 2023.
    // Previously: 801 EUR (single) / 1,602 EUR (joint) through 2022.
    private static decimal GetSparerPauschbetrag(int taxYear, bool jointFiling) =>
        taxYear >= 2023
            ? (jointFiling ? 2_000m : 1_000m)
            : (jointFiling ? 1_602m : 801m);

    // ── Arbeitnehmer-Pauschbetrag (employment expense lump sum) ───────────────
    // §9a Satz 1 Nr. 1a EStG.
    private static decimal GetEmploymentAllowance(int taxYear) => taxYear switch
    {
        >= 2022 => 1_230m,
        _       => 1_000m   // до 2022: 1 000 EUR
    };

    // ── Vorsorgeaufwendungen cap (§10 Abs. 3 EStG) ────────────────────────────
    // Максимальна сума відрахування базових пенсійних внесків (DRV / Rürup).
    private static decimal GetVoluntaryCap(int taxYear) => taxYear switch
    {
        >= 2025 => 28_750m,   // очікуване підвищення
        2024    => 27_566m,
        2023    => 26_528m,
        _       => 25_787m    // 2022
    };

    // ── Kinderfreibetrag ───────────────────────────────────────────────────────
    // §32 Abs. 6 EStG: Freibetrag für das sächliche Existenzminimum des Kindes
    //   + Freibetrag für Betreuung, Erziehung oder Ausbildung (BEA-Freibetrag).
    // Values are total for BOTH parents; for single/split filing: halved.
    // The Finanzamt compares tax saving from Freibetrag vs. Kindergeld received
    // and applies whichever is more favourable for the taxpayer.
    // Kindergeld 2024: 250 EUR/month per child = 3,000 EUR/year.
    private static decimal GetKinderfreibetragTotal(int taxYear) => taxYear switch
    {
        >= 2025 => 9_600m,   // Steuerfortentwicklungsgesetz 2025 (§32 Abs. 6 EStG)
        2024    => 9_312m,   // Existenzminimum 6,384 + BEA 2,928 EUR (both parents)
        2023    => 8_952m,
        _       => 8_388m
    };

    private static decimal GetKindergeld(int taxYear) => taxYear >= 2023 ? 3_000m : 2_652m; // EUR/year per child

    // ── Donation cap ──────────────────────────────────────────────────────────
    // §10b EStG: up to 20% of total income (Gesamtbetrag der Einkünfte).
    private const decimal DonationCapRatio = 0.20m;

    // ── §33 EStG — Außergewöhnliche Belastungen (extraordinary expenses) ──────
    // Medical expenses are deductible only above the zumutbare Belastung threshold.
    // Threshold is progressive across three income segments (§33 Abs. 3 EStG).
    private static decimal ZumutbareLastung(decimal income, int childCount)
    {
        // Rates per segment: [0–15 340 EUR] [15 340–51 130 EUR] [above 51 130 EUR]
        var rates = childCount switch
        {
            0     => (0.05m, 0.06m, 0.07m),
            1 or 2 => (0.04m, 0.05m, 0.06m),
            _     => (0.02m, 0.03m, 0.04m)
        };
        const decimal B1 = 15_340m, B2 = 51_130m;
        var t1 = Math.Min(income, B1) * rates.Item1;
        var t2 = Math.Max(0m, Math.Min(income, B2) - B1) * rates.Item2;
        var t3 = Math.Max(0m, income - B2) * rates.Item3;
        return t1 + t2 + t3;
    }

    // ── Voluntary contribution cap ────────────────────────────────────────────
    // §10 Abs. 3 EStG: Basisversorgung (basic pension provision) cap 2024: 27,566 EUR
    // VoluntaryCapEUR is now year-dependent — use GetVoluntaryCap(taxYear)

    // ── Behinderten-Pauschbetrag (disability lump-sum allowance) ─────────────
    // §33b Abs. 3 EStG, amounts doubled from 2021.
    // Applied per GdB (Grad der Behinderung) bracket.
    // Amounts doubled by Behinderten-Pauschbetragsgesetz 2021. Entry uses the LOWER bound
    // of each official GdB bracket (20, 30, …, 100). The descending order guarantees that
    // the first matching `gdb >= MinGdB` returns the correct band.
    private static readonly (int MinGdB, decimal Amount)[] DisabilityScale =
    {
        (100, 2_840m),
        ( 90, 2_460m),
        ( 80, 2_120m),
        ( 70, 1_740m),
        ( 60, 1_440m),
        ( 50, 1_140m),
        ( 40,   860m),
        ( 30,   620m),
        ( 20,   384m),
    };
    // Special: blind / permanently helpless / wheelchair-bound → 7,400 EUR
    private const decimal DisabilityBlindAmount = 7_400m;

    private static readonly HashSet<string> SelfInsuredCategories =
        new() { "FREELANCE", "BUSINESS", "RENT", "OTHER" };
    // Abgeltungssteuer (§32d EStG) covers capital income only. PROPERTY_SALE goes through
    // §23 EStG (Spekulationsgeschäft): progressive within 10 years, otherwise tax-free.
    private static readonly HashSet<string> InvestmentCategories =
        new() { "DIVIDEND", "INTEREST" };

    // ── Beitragsbemessungsgrenzen for Vorsorgepauschale estimate ──────────────
    private static decimal GetRvCeiling(int taxYear) => taxYear >= 2025 ? 96_600m
        : taxYear == 2024 ? 90_600m : 87_600m;
    private static decimal GetKvCeiling(int taxYear) => taxYear >= 2025 ? 66_150m
        : taxYear == 2024 ? 62_100m : 59_850m;

    // Vorsorgepauschale (§10 EStG) — employee share of statutory social contributions.
    // Critical deduction for employed users that was previously missing.
    private static decimal CalculateEmployeeVorsorge(decimal employmentEUR, int taxYear)
    {
        if (employmentEUR <= 0m) return 0m;
        // Realistic split (employee share):
        //   RV 9.3% (fully deductible since 2023, §10 Abs. 1 Nr. 2 EStG),
        //   KV Basis ~7.3% (§10 Abs. 1 Nr. 3a EStG — Basisversorgung only),
        //   PV ~1.7% (§10 Abs. 1 Nr. 3 EStG).
        var rv = Math.Min(employmentEUR, GetRvCeiling(taxYear)) * 0.093m;
        var kv = Math.Min(employmentEUR, GetKvCeiling(taxYear)) * 0.073m;
        var pv = Math.Min(employmentEUR, GetKvCeiling(taxYear)) * 0.017m;
        return rv + kv + pv;
    }

    // Ehegattensplitting (§32a Abs. 5 EStG): tax = 2 · T(base / 2).
    private static decimal IncomeTaxDE(decimal baseAmount, int taxYear, bool isJoint)
        => isJoint
            ? 2m * ProgressiveTax(Math.Max(0m, baseAmount) / 2m, taxYear)
            : ProgressiveTax(baseAmount, taxYear);

    public string CountryCode  => "DE";
    public string BaseCurrency => "EUR";

    public TaxCalculationResult Calculate(TaxProfile profile, Dictionary<string, decimal> exchangeRates)
    {
        var breakdown      = new List<CalculationBreakdownItem>();
        var currencyBreakdown = new Dictionary<string, decimal>();
        var yearFraction   = GetResidenceFraction(profile, profile.ResidencePeriods.FirstOrDefault()?.Country ?? "DE");
        var isJoint        = profile.FilingMode == "JOINT_SPOUSE";

        decimal totalIncomeEUR     = 0m;
        decimal taxPaidEUR         = 0m;
        decimal investmentBaseEUR  = 0m;
        decimal regularIncomeEUR   = 0m;
        decimal employmentIncomeEUR = 0m;
        decimal propertyGainEUR    = 0m;
        decimal propertyExemptEUR  = 0m;

        // ── Aggregate incomes ─────────────────────────────────────────────────
        foreach (var income in profile.Incomes)
        {
            var pm           = GetPeriodMultiplier(income.Period, income.MonthsActive, yearFraction);
            var annualAmount = income.GrossAmount * pm;
            var grossEUR     = annualAmount * GetRate(income.Currency, exchangeRates);

            totalIncomeEUR += grossEUR;
            taxPaidEUR     += income.TaxWithheld * pm * GetRate(income.Currency, exchangeRates);

            var curr = income.Currency ?? "EUR";
            currencyBreakdown[curr] = currencyBreakdown.GetValueOrDefault(curr) + annualAmount;

            if (InvestmentCategories.Contains(income.Category))
            {
                investmentBaseEUR += grossEUR;
            }
            else if (income.Category == "PROPERTY_SALE")
            {
                // §23 EStG — private Veräußerungsgeschäft.
                // Exemption requires either (a) holding period ≥ 10 years, or
                // (b) own use in the year of sale + the two preceding years
                // (DePropertyOwnUseFullPeriod must be confirmed by the user).
                var heldOver10y = (income.PropertyHoldingYears ?? 0) >= 10;
                var ownUseExempt = income.PropertySaleType == "RESIDENTIAL_PRIMARY"
                                   && profile.DePropertyOwnUseFullPeriod == true;
                if (heldOver10y || ownUseExempt)
                {
                    propertyExemptEUR += grossEUR;
                }
                else
                {
                    // Basis = purchase price + Anschaffungsnebenkosten (notary, Grunderwerb-
                    // steuer, broker). Simplified: doesn't subtract AfA claimed on prior rental.
                    var purchaseEUR = (income.PropertyPurchasePrice ?? 0m)
                                      * GetRate(income.Currency, exchangeRates);
                    var acquisitionCostsEUR = Math.Max(0m, profile.DePropertyAcquisitionCosts ?? 0m);
                    var gainEUR = Math.Max(0m, grossEUR - purchaseEUR - acquisitionCostsEUR);
                    propertyGainEUR += gainEUR;
                    regularIncomeEUR += gainEUR;
                }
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
            Label    = "Gesamteinkünfte / Total gross income",
            Amount   = totalIncomeEUR,
            Currency = "EUR",
            Note     = "Конвертовано з усіх валют / Converted from all declared currencies."
        });

        // ── Social insurance contributions ────────────────────────────────────
        // Self-insured contributions cover only non-employment activities (Freiberufler /
        // Gewerbe / Rent). They do NOT replace the employee Vorsorgepauschale on wages —
        // both are applied independently when both income sources exist.
        var hasSelfInsured = profile.IsSelfInsured == "YES" ||
            profile.Incomes.Any(i => SelfInsuredCategories.Contains(i.Category)) ||
            (profile.SocialInsurance?.ContributionsPaidInDE ?? 0m) > 0m;

        decimal socialSecurityEUR  = 0m;
        decimal healthInsuranceEUR = 0m;

        if (hasSelfInsured)
        {
            var paid = Math.Max(0m, profile.SocialInsurance?.ContributionsPaidInDE ?? 0m);
            socialSecurityEUR  = paid * 0.55m;
            healthInsuranceEUR = paid * 0.45m;
            if (paid > 0)
            {
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section  = "social",
                    Label    = "Sozialversicherungsbeiträge (Rentenversicherung etc.)",
                    Amount   = socialSecurityEUR,
                    Base     = paid,
                    Rate     = 0.55m,
                    Currency = "EUR",
                    Note     = "Approx. 55% of total contributions — deductible per §10 Abs. 1 Nr. 2 EStG."
                });
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section  = "social",
                    Label    = "Krankenversicherung / Health insurance",
                    Amount   = healthInsuranceEUR,
                    Base     = paid,
                    Rate     = 0.45m,
                    Currency = "EUR",
                    Note     = "Approx. 45% of total contributions — deductible per §10 Abs. 1 Nr. 3 EStG."
                });
            }
        }

        // ── Sparer-Pauschbetrag (§20 Abs. 9 EStG) ────────────────────────────
        var sparerPauschbetrag = GetSparerPauschbetrag(profile.TaxYear, isJoint);
        var taxableInvestment  = Math.Max(0m, investmentBaseEUR - sparerPauschbetrag);

        if (investmentBaseEUR > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "deduction",
                Label    = $"Sparer-Pauschbetrag (§20 Abs. 9 EStG) — {(isJoint ? "gemeinsam" : "einzeln")}",
                Base     = investmentBaseEUR,
                Amount   = Math.Min(investmentBaseEUR, sparerPauschbetrag),
                Currency = "EUR",
                Note     = $"Freistellung {sparerPauschbetrag:F0} EUR/Jahr für Kapitalerträge."
            });

        // ── Kinderfreibetrag (§32 Abs. 6 EStG) ──────────────────────────────
        // Applied only if tax saving > Kindergeld already received.
        var childCount          = profile.Deductions.Children.Count(c => IsEligibleChild(c, profile.TaxYear));
        var kinderfreibetragTotal = GetKinderfreibetragTotal(profile.TaxYear);
        var kindergeldPerChild  = GetKindergeld(profile.TaxYear);

        // Per taxpayer (filing individually or joint)
        // Joint: full amount; Single: half (the other half goes to the other parent)
        var kinderfreibetragPerChild = isJoint ? kinderfreibetragTotal : kinderfreibetragTotal / 2m;
        var totalKinderfreibetrag    = childCount * kinderfreibetragPerChild;

        decimal kinderfreibetragApplied = 0m;
        if (childCount > 0 && totalKinderfreibetrag > 0)
        {
            // Estimate tax saving from Kinderfreibetrag vs Kindergeld (Günstigerprüfung).
            var taxWithout    = IncomeTaxDE(regularIncomeEUR, profile.TaxYear, isJoint);
            var taxWith       = IncomeTaxDE(Math.Max(0m, regularIncomeEUR - totalKinderfreibetrag), profile.TaxYear, isJoint);
            var taxSaving     = taxWithout - taxWith;
            var kindergeldReceived = childCount * kindergeldPerChild * (isJoint ? 1m : 0.5m);

            if (taxSaving > kindergeldReceived)
            {
                // Freibetrag is more favourable; apply to taxable income
                kinderfreibetragApplied = totalKinderfreibetrag;
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section  = "deduction",
                    Label    = $"Kinderfreibetrag (§32 Abs. 6 EStG) — {childCount} Kind(er)",
                    Base     = regularIncomeEUR,
                    Amount   = kinderfreibetragApplied,
                    Currency = "EUR",
                    Note     = $"Steuerersparnis {taxSaving:F2} EUR > Kindergeld {kindergeldReceived:F2} EUR → " +
                               $"Freibetrag günstiger. Kindergeld wird im Steuerbescheid angerechnet (hinzugerechnet)."
                });
            }
            else
            {
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section  = "deduction",
                    Label    = $"Kinderfreibetrag — Kindergeld günstiger ({childCount} Kind(er))",
                    Base     = totalKinderfreibetrag,
                    Amount   = 0m,
                    Currency = "EUR",
                    Note     = $"Kindergeld {kindergeldReceived:F2} EUR ≥ Steuerersparnis {taxSaving:F2} EUR → " +
                               "Kindergeld wird beibehalten; kein Freibetrag."
                });
            }
        }

        // ── Vorsorgepauschale (§10 EStG) — employee social-contribution deduction ─
        // Always applies to EMPLOYMENT income; co-exists with self-insured contributions
        // on Freiberufler/Gewerbe/Rent income (each covers a different source).
        var employeeVorsorgeEUR = CalculateEmployeeVorsorge(employmentIncomeEUR, profile.TaxYear);
        if (employeeVorsorgeEUR > 0m)
        {
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "social",
                Label    = "Vorsorgepauschale (§10 EStG) — Arbeitnehmer-Anteil",
                Amount   = employeeVorsorgeEUR,
                Base     = employmentIncomeEUR,
                Currency = "EUR",
                Note     = "Оцінка внеску працівника: ~9,3% пенсія + ~9,0% медицина/догляд у межах внескових стель."
            });
        }

        // ── Werbungskosten — Pendlerpauschale + Home-Office vs Pauschbetrag ──
        var days = Math.Max(0, profile.DeCommuteWorkingDays ?? 0);
        var distance = Math.Max(0m, profile.DeCommuteDistanceKm ?? 0m);
        var pendlerRaw = days > 0 && distance > 0m
            ? days * (Math.Min(distance, 20m) * 0.30m + Math.Max(0m, distance - 20m) * 0.38m)
            : 0m;
        // §9 Abs. 1 Nr. 4 Satz 2 EStG — Entfernungspauschale capped at 4 500 EUR
        // unless the taxpayer commuted with their own / company car.
        var pendlerEUR = profile.DeCommuteOwnCar == true ? pendlerRaw : Math.Min(pendlerRaw, 4_500m);
        var homeOfficeEUR = Math.Min(Math.Max(0, profile.DeHomeOfficeDays ?? 0), 210) * 6m;
        var werbungskostenActual = pendlerEUR + homeOfficeEUR;
        var pauschbetrag = GetEmploymentAllowance(profile.TaxYear);
        var empAllowance = employmentIncomeEUR > 0m
            ? Math.Max(pauschbetrag, werbungskostenActual)
            : 0m;
        if (employmentIncomeEUR > 0m && werbungskostenActual > pauschbetrag)
        {
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "deduction",
                Label    = "Werbungskosten — Pendlerpauschale + Home-Office",
                Amount   = werbungskostenActual,
                Base     = employmentIncomeEUR,
                Currency = "EUR",
                Note     = $"Pendler {pendlerEUR:F0} EUR + Home-Office {homeOfficeEUR:F0} EUR > Pauschbetrag {pauschbetrag:F0} EUR."
            });
        }

        // ── §24a EStG — Altersentlastungsbetrag for taxpayers ≥ 64 ────────────
        var altersentlastungEUR = 0m;
        if (DateOnly.TryParse(profile.TaxpayerBirthDate, out var birth))
        {
            var ageAtYearStart = profile.TaxYear - birth.Year - 1;
            if (ageAtYearStart >= 64)
            {
                var cohortYear = birth.Year + 64;
                var stepsFrom2005 = Math.Max(0, cohortYear - 2005);
                var pct = Math.Max(0.136m, 0.40m - stepsFrom2005 * 0.0136m);
                var cap = Math.Max(646m, 1900m - stepsFrom2005 * 64m);
                var pensionEUR = profile.Incomes.Where(i => i.Category == "PENSION")
                    .Sum(i => i.GrossAmount * GetPeriodMultiplier(i.Period, i.MonthsActive, yearFraction)
                              * GetRate(i.Currency, exchangeRates));
                var altersBase = Math.Max(0m, regularIncomeEUR - pensionEUR);
                altersentlastungEUR = Math.Min(cap, altersBase * pct);
                if (altersentlastungEUR > 0m)
                    breakdown.Add(new CalculationBreakdownItem
                    {
                        Section = "deduction",
                        Label   = $"Altersentlastungsbetrag (§24a EStG, {pct * 100m:F1}%)",
                        Amount  = altersentlastungEUR,
                        Base    = altersBase,
                        Currency = "EUR",
                        Note    = "Додаткова знижка для платників ≥64 років (когорта фіксується)."
                    });
            }
        }

        // ── §24b EStG — Entlastungsbetrag für Alleinerziehende ──────────────
        var alleinerziehendeEUR = 0m;
        if (profile.DeIsSingleParentWithChildInHousehold == true && !isJoint)
        {
            var extra = Math.Max(0, profile.DeAdditionalChildrenInHousehold ?? 0);
            alleinerziehendeEUR = 4_260m + extra * 240m;
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "deduction",
                Label   = "Entlastungsbetrag für Alleinerziehende (§24b EStG)",
                Amount  = alleinerziehendeEUR,
                Currency = "EUR",
                Note    = $"4 260 EUR + 240 EUR × {extra} додаткових дітей у домогосподарстві."
            });
        }

        // ── §10 Abs. 1 Nr. 4 — Kirchensteuer of prior year as Sonderausgabe ─
        var churchTaxSonderausgabeEUR = Math.Max(0m, profile.DeChurchTaxPaidPriorYear ?? 0m);
        if (churchTaxSonderausgabeEUR > 0m)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "deduction",
                Label   = "Kirchensteuer попереднього року (§10 Abs. 1 Nr. 4 EStG)",
                Amount  = churchTaxSonderausgabeEUR,
                Currency = "EUR",
                Note    = "Сплачена у попередньому році церковна податок вираховується у поточному."
            });

        var preDeductionTaxable = Math.Max(0m, regularIncomeEUR - socialSecurityEUR - healthInsuranceEUR
                                               - employeeVorsorgeEUR - empAllowance
                                               - altersentlastungEUR - alleinerziehendeEUR
                                               - churchTaxSonderausgabeEUR - kinderfreibetragApplied);
        var deductions          = CalculateDeductions(profile, preDeductionTaxable);
        var appliedDeduction    = Math.Min(preDeductionTaxable, deductions.Total);
        var taxableRegularEUR   = Math.Max(0m, preDeductionTaxable - appliedDeduction);

        if (deductions.Medical > 0m)
        {
            var threshold = ZumutbareLastung(Math.Max(0m, preDeductionTaxable), profile.Deductions.Children.Count);
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "deduction",
                Label    = "Außergewöhnliche Belastungen — medizinische Kosten (§33 EStG)",
                Amount   = deductions.Medical,
                Currency = "EUR",
                Note     = $"Nur der Betrag über der zumutbaren Belastung ({threshold:F0} EUR) ist abzugsfähig. " +
                           "Schwelle hängt von Einkommen und Kinderzahl ab (§33 Abs. 3 EStG)."
            });
        }
        if (deductions.Childcare > 0m)
        {
            var perChildCap = profile.TaxYear >= 2025 ? 4_800m : 4_000m;
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "deduction",
                Label    = "Kinderbetreuungskosten (§10 Abs. 1 Nr. 5 EStG)",
                Amount   = deductions.Childcare,
                Currency = "EUR",
                Note     = $"2/3 фактичних витрат, ліміт {perChildCap:F0} EUR/дитину до 14 років."
            });
        }

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "deduction",
            Label    = "Arbeitnehmer-Pauschbetrag / Werbungskosten / Sonderausgaben",
            Amount   = appliedDeduction,
            Base     = preDeductionTaxable,
            Currency = "EUR",
            Note     = $"Arbeitnehmer-Pauschbetrag {empAllowance:F0} EUR + Sonderausgaben."
        });

        // ── Income tax (EStG §32a) ────────────────────────────────────────────
        // For jointly assessed spouses: Splittingtarif (§32a Abs. 5 EStG).
        // The taxpayer's prorated share is reported when a spouse income is provided.
        decimal regularTaxEUR;
        if (isJoint)
        {
            var spouseEUR = Math.Max(0m,
                (profile.SpouseAnnualIncome ?? 0m)
                * GetRate(profile.SpouseAnnualIncomeCurrency, exchangeRates));
            var combinedBase = taxableRegularEUR + spouseEUR;
            var combinedTax  = IncomeTaxDE(combinedBase, profile.TaxYear, true);
            regularTaxEUR = combinedBase > 0m
                ? Math.Max(0m, combinedTax * (taxableRegularEUR / combinedBase))
                : 0m;
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = "Einkommensteuer — Ehegattensplitting (§32a Abs. 5 EStG)",
                Amount   = regularTaxEUR,
                Base     = taxableRegularEUR,
                Currency = "EUR",
                Note     = $"Дохід дружини/чоловіка: {spouseEUR:F0} EUR. Показано частку платника від спільного податку."
            });
        }
        else
        {
            regularTaxEUR = ProgressiveTax(taxableRegularEUR, profile.TaxYear);
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = "Einkommensteuer (EStG §32a)",
                Amount   = regularTaxEUR,
                Base     = taxableRegularEUR,
                Currency = "EUR"
            });
        }

        // ── Solidarity surcharge ──────────────────────────────────────────────
        // Freigrenze is doubled for jointly assessed spouses.
        var soliThreshold = GetSoliThreshold(profile.TaxYear) * (isJoint ? 2m : 1m);
        var soliEUR = regularTaxEUR > soliThreshold
            ? (regularTaxEUR - soliThreshold) * SoliRate
            : 0m;

        if (soliEUR > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = $"Solidaritätszuschlag (5,5% ab {soliThreshold:F0} EUR ESt)",
                Amount   = soliEUR,
                Base     = regularTaxEUR,
                Rate     = SoliRate,
                Currency = "EUR"
            });

        // ── Abgeltungssteuer on investment income ─────────────────────────────
        var investmentTaxEUR = taxableInvestment * InvestmentTaxRate;

        if (investmentTaxEUR > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = "Abgeltungssteuer (§32d EStG — 25% + Soli 5.5%)",
                Amount   = investmentTaxEUR,
                Base     = taxableInvestment,
                Rate     = InvestmentTaxRate,
                Currency = "EUR",
                Note     = "Капітальний дохід після Sparer-Pauschbetrag. Зазвичай утримується брокером/банком."
            });

        // ── Progressionsvorbehalt (§32b EStG) — Lohnersatzleistungen ──────────
        var lohnersatzTotalEUR =
            Math.Max(0m, profile.DeKrankengeld ?? 0m) +
            Math.Max(0m, profile.DeElterngeld ?? 0m) +
            Math.Max(0m, profile.DeKurzarbeitergeld ?? 0m) +
            Math.Max(0m, profile.DeMutterschaftsgeld ?? 0m);
        var progressionExtraEUR = 0m;
        if (lohnersatzTotalEUR > 0m)
        {
            var taxOwn = IncomeTaxDE(taxableRegularEUR, profile.TaxYear, isJoint);
            var taxWith = IncomeTaxDE(taxableRegularEUR + lohnersatzTotalEUR, profile.TaxYear, isJoint);
            progressionExtraEUR = Math.Max(0m, taxWith - taxOwn);
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "tax",
                Label   = "Progressionsvorbehalt — Lohnersatzleistungen (§32b EStG)",
                Amount  = progressionExtraEUR,
                Base    = lohnersatzTotalEUR,
                Currency = "EUR",
                Note    = $"Сума {lohnersatzTotalEUR:F0} EUR (Krankengeld + Elterngeld + Kurzarbeit + Mutterschaft) не оподатковується, але підвищує ефективну ставку."
            });
        }

        // ── Kirchensteuer (church tax) — 8% (BY/BW) or 9% on income tax ───────
        var churchRate = profile.DeChurchTaxRate ?? 0m;
        var kirchensteuerEUR = churchRate > 0m
            ? (regularTaxEUR + progressionExtraEUR + investmentTaxEUR) * churchRate
            : 0m;
        if (kirchensteuerEUR > 0m)
        {
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = $"Kirchensteuer ({churchRate * 100m:F0}%)",
                Amount   = kirchensteuerEUR,
                Base     = regularTaxEUR + investmentTaxEUR,
                Rate     = churchRate,
                Currency = "EUR",
                Note     = "8% — Bayern/Baden-Württemberg, 9% — інші землі. Лише для членів зареєстрованих релігійних громад."
            });
        }

        // ── Property sale §23 EStG — informational breakdown ──────────────────
        if (propertyGainEUR > 0m)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "income",
                Label   = "Прибуток від продажу нерухомості (§23 EStG)",
                Amount  = propertyGainEUR,
                Currency = "EUR",
                Note    = "Оподатковується за прогресивною ставкою (продаж у межах 10 років, не власне житло)."
            });
        if (propertyExemptEUR > 0m)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "income",
                Label   = "Продаж нерухомості — звільнено (§23 EStG)",
                Amount  = 0m,
                Base    = propertyExemptEUR,
                Currency = "EUR",
                Note    = "Понад 10 років володіння або власне житло — не оподатковується."
            });

        // ── §35a EStG — direct tax credits (Steuerermäßigung), reduce ESt, not the base ──
        //   Abs. 2: haushaltsnahe Dienstleistungen — 20%, cap 4 000 EUR
        //   Abs. 3: Handwerkerleistungen (labour only) — 20%, cap 1 200 EUR
        var householdEUR = Math.Max(0m, profile.DeHouseholdServiceCosts ?? 0m);
        var craftsmanEUR = Math.Max(0m, profile.DeCraftsmanLabourCosts ?? 0m);
        var householdCredit = Math.Min(householdEUR * 0.20m, 4_000m);
        var craftsmanCredit = Math.Min(craftsmanEUR * 0.20m, 1_200m);
        var para35aCredit = Math.Min(householdCredit + craftsmanCredit, regularTaxEUR + progressionExtraEUR);
        if (householdCredit > 0m)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "tax",
                Label   = "§35a Abs. 2 — Haushaltsnahe Dienstleistungen (кредит 20%)",
                Amount  = -householdCredit,
                Base    = householdEUR,
                Rate    = 0.20m,
                Currency = "EUR",
                Note    = "Прямий вирахунок з ESt, ліміт 4 000 EUR. Потрібна безготівкова оплата."
            });
        if (craftsmanCredit > 0m)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section = "tax",
                Label   = "§35a Abs. 3 — Handwerkerleistungen (кредит 20% на роботу)",
                Amount  = -craftsmanCredit,
                Base    = craftsmanEUR,
                Rate    = 0.20m,
                Currency = "EUR",
                Note    = "Лише вартість праці, ліміт 1 200 EUR."
            });

        // ── §34c EStG — foreign tax credit (Anrechnung) ──────────────────────
        var reliefMethod = profile.ForeignTaxRelief?.Method ?? "NONE";
        var foreignTaxPaidEUR = Math.Max(0m, (profile.ForeignTaxRelief?.ForeignTaxPaid ?? 0m)
                                * GetRate(profile.ForeignTaxRelief?.Currency, exchangeRates));
        var foreignTaxCreditEUR = 0m;
        if (reliefMethod == "CREDIT" && foreignTaxPaidEUR > 0m && taxableRegularEUR > 0m)
        {
            var foreignIncomeEUR = 0m;
            foreach (var i in profile.Incomes)
            {
                if (string.Equals(i.SourceCountry, "DE", StringComparison.OrdinalIgnoreCase)) continue;
                if (InvestmentCategories.Contains(i.Category)) continue;
                if (i.Category == "PROPERTY_SALE") continue;
                var pm = GetPeriodMultiplier(i.Period, i.MonthsActive, yearFraction);
                foreignIncomeEUR += i.GrossAmount * pm * GetRate(i.Currency, exchangeRates);
            }
            if (foreignIncomeEUR > 0m && regularIncomeEUR > 0m)
            {
                var limit = regularTaxEUR * (foreignIncomeEUR / regularIncomeEUR);
                foreignTaxCreditEUR = Math.Min(foreignTaxPaidEUR, limit);
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "tax",
                    Label   = "§34c EStG — зарахування іноземного податку (Anrechnung)",
                    Amount  = -foreignTaxCreditEUR,
                    Base    = foreignTaxPaidEUR,
                    Currency = "EUR",
                    Note    = $"Ліміт зарахування {limit:F2} EUR (частка DE-податку на іноземний дохід)."
                });
            }
        }

        // ── Final tax ─────────────────────────────────────────────────────────
        var estimatedTaxEUR = Math.Max(0m,
            regularTaxEUR + soliEUR + investmentTaxEUR + progressionExtraEUR + kirchensteuerEUR
            - para35aCredit - foreignTaxCreditEUR);
        var remaining       = estimatedTaxEUR - taxPaidEUR;
        var overpayment     = remaining < 0m ? Math.Abs(remaining) : 0m;
        var remainingTaxEUR = Math.Max(0m, remaining);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "payment",
            Label    = "Bereits gezahlte / einbehaltene Steuer / Tax already paid",
            Amount   = taxPaidEUR,
            Currency = "EUR"
        });
        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "summary",
            Label    = "Verbleibende Steuerzahlung / Final tax due",
            Amount   = remainingTaxEUR,
            Currency = "EUR",
            Note     = overpayment > 0m ? $"Erstattung: {overpayment:F2} EUR" : null
        });

        return new TaxCalculationResult
        {
            CountryCode           = "DE",
            Currency              = "EUR",
            TotalIncomeBGN        = totalIncomeEUR,
            SocialSecurityBGN     = socialSecurityEUR,
            HealthInsuranceBGN    = healthInsuranceEUR,
            TotalTaxableIncomeBGN = taxableRegularEUR + taxableInvestment,
            EstimatedTaxBGN       = estimatedTaxEUR,
            TaxPaidBGN            = taxPaidEUR,
            RemainingTaxBGN       = remainingTaxEUR,
            Overpayment           = overpayment,
            CurrencyBreakdown     = currencyBreakdown,
            Deductions            = new DeductionsBreakdown
            {
                Children   = kinderfreibetragApplied,
                Disability = deductions.Disability,
                Mortgage   = 0m,
                Education  = 0m,
                Voluntary  = deductions.Voluntary,
                Donations  = deductions.Donations,
                Renovation = deductions.Medical,
                Total      = appliedDeduction + kinderfreibetragApplied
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

    // ── EStG §32a polynomial formula ─────────────────────────────────────────
    private static decimal ProgressiveTax(decimal baseAmount, int taxYear)
    {
        var b = Math.Max(0m, baseAmount);
        var (b1, b2, b3, coefA, coefB) = GetBrackets(taxYear);

        if (b <= b1) return 0m;

        if (b <= b2)
        {
            var y = (b - b1) / 10_000m;
            return (coefA * y + 1_400m) * y;
        }

        var yB2    = (b2 - b1) / 10_000m;
        var taxB2  = (coefA * yB2 + 1_400m) * yB2;

        if (b <= b3)
        {
            var z = (b - b2) / 10_000m;
            return (coefB * z + 2_397m) * z + taxB2;
        }

        var zB3   = (b3 - b2) / 10_000m;
        var taxB3 = (coefB * zB3 + 2_397m) * zB3 + taxB2;
        var c3    = 0.42m * b3 - taxB3;

        var zone4 = GetZone4Start(taxYear);  // year-dependent (§32a Abs. 1 Nr. 5 EStG)
        if (b <= zone4)
            return 0.42m * b - c3;

        var taxZone4Start = 0.42m * zone4 - c3;
        var c4 = 0.45m * zone4 - taxZone4Start;
        return 0.45m * b - c4;
    }

    // ── Deduction calculation ─────────────────────────────────────────────────
    private static (decimal Disability, decimal Voluntary, decimal Donations, decimal Medical, decimal Childcare, decimal Total)
        CalculateDeductions(TaxProfile profile, decimal taxableIncome)
    {
        // §33b Abs. 3 EStG — Behinderten-Pauschbetrag.
        // Special flat 7 400 EUR for blind / Hilflos (Merkzeichen H/Bl) per Satz 3.
        var disability = 0m;
        if (profile.Deductions.HasDisability)
        {
            if (profile.DeDisabilityIsBlindOrHelpless == true)
            {
                disability = DisabilityBlindAmount;
            }
            else
            {
                var gdb = profile.Deductions.DisabilityPercentage ?? 0;
                foreach (var (minGdB, amount) in DisabilityScale)
                {
                    if (gdb >= minGdB) { disability = amount; break; }
                }
            }
        }

        // §10 Abs. 3 EStG — Basisversorgung / Vorsorgeaufwendungen (year-dependent cap)
        var voluntary = Math.Min(
            Math.Max(0m, profile.Deductions.VoluntaryContributions.Pension) +
            Math.Max(0m, profile.Deductions.VoluntaryContributions.Health),
            GetVoluntaryCap(profile.TaxYear));

        // §10b EStG — Spenden (capped at 20% of income)
        var donations = Math.Min(
            profile.Deductions.Donations.Sum(d => Math.Max(0m, d.Amount)),
            Math.Max(0m, taxableIncome) * DonationCapRatio);

        // §33 EStG — Außergewöhnliche Belastungen (medical / extraordinary expenses).
        // Only the amount exceeding the zumutbare Belastung is deductible.
        var medical = 0m;
        if (profile.Deductions.Medical.HasMedicalExpenses)
        {
            var amount    = Math.Max(0m, profile.Deductions.Medical.Amount);
            var childCount = profile.Deductions.Children.Count;
            var threshold = ZumutbareLastung(Math.Max(0m, taxableIncome), childCount);
            medical = Math.Max(0m, amount - threshold);
        }

        // §10 Abs. 1 Nr. 5 EStG — Kinderbetreuungskosten.
        // 2/3 of qualified childcare costs; cap raised from 4 000 to 4 800 EUR/child from 2025.
        // Child must be under 14 (or disabled, any age).
        var childcare = 0m;
        var childcareTotal = Math.Max(0m, profile.DeChildcareCostsTotal ?? 0m);
        if (childcareTotal > 0m)
        {
            var eligibleForCare = profile.Deductions.Children.Count(c =>
            {
                if (string.IsNullOrEmpty(c.BirthDate)) return false;
                if (c.IsDisabled == true) return true;
                if (!DateOnly.TryParse(c.BirthDate, out var birth)) return false;
                var end = new DateOnly(profile.TaxYear, 12, 31);
                var age = end.Year - birth.Year;
                if (birth.AddYears(age) > end) age--;
                return age < 14;
            });
            if (eligibleForCare > 0)
            {
                var perChildCap = profile.TaxYear >= 2025 ? 4_800m : 4_000m;
                var twoThirds = childcareTotal * (2m / 3m);
                childcare = Math.Min(twoThirds, perChildCap * eligibleForCare);
            }
        }

        var total = disability + voluntary + donations + medical + childcare;
        return (disability, voluntary, donations, medical, childcare, total);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static bool IsEligibleChild(ChildInfo child, int taxYear)
    {
        if (string.IsNullOrEmpty(child.BirthDate)) return false;
        if (!DateOnly.TryParse(child.BirthDate, out var birth)) return false;
        var end = new DateOnly(taxYear, 12, 31);
        var age = end.Year - birth.Year;
        if (birth.AddYears(age) > end) age--;
        // §32 EStG: child qualifies up to age 18 unconditionally;
        // up to 25 if in education/training (§32 Abs. 4 Nr. 2 EStG)
        if (age < 18) return true;
        if (age <= 25 && child.IsStudying == true) return true;
        if (child.IsDisabled == true) return true;
        return false;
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
