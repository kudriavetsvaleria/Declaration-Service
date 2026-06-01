using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax.Calculators;

/// <summary>
/// Spanish IRPF (Impuesto sobre la Renta de las Personas Físicas) calculator.
/// Legal basis: Ley 35/2006, RIRPF (RD 439/2007), updated through 2024.
/// </summary>
public class SpainCalculator : ICountryTaxCalculator
{
    // ── State brackets (tramo estatal) — Art. 63 LIRPF ───────────────────────
    // 2015–2022: ставки не змінювались. 2023+: Ley de PGE 2023 — додано нові верхні трамо.
    private static (decimal From, decimal To, decimal Rate)[] GetStateBrackets(int taxYear) =>
        taxYear >= 2023
            ? new (decimal, decimal, decimal)[]
            {
                (0m,       12_450m, 0.19m),
                (12_450m,  20_200m, 0.24m),
                (20_200m,  35_200m, 0.30m),
                (35_200m,  60_000m, 0.37m),
                (60_000m, 300_000m, 0.45m),
                (300_000m, decimal.MaxValue, 0.47m)  // новий трамо з Ley 31/2022
            }
            : new (decimal, decimal, decimal)[]
            {
                (0m,      12_450m, 0.19m),
                (12_450m, 20_200m, 0.24m),
                (20_200m, 35_200m, 0.30m),
                (35_200m, 60_000m, 0.37m),
                (60_000m, decimal.MaxValue, 0.45m)
            };

    // ── Savings income brackets (rentas del ahorro) — Art. 66 LIRPF ──────────
    // 2023+ added 27%/28% for amounts above 200k/300k EUR (Ley de PGE 2023).
    private static (decimal From, decimal To, decimal Rate)[] GetSavingsBrackets(int taxYear) =>
        taxYear >= 2023
            ? new (decimal, decimal, decimal)[]
            {
                (0m,       6_000m,  0.19m),
                (6_000m,  50_000m,  0.21m),
                (50_000m, 200_000m, 0.23m),
                (200_000m,300_000m, 0.27m),
                (300_000m, decimal.MaxValue, 0.28m)
            }
            : new (decimal, decimal, decimal)[]
            {
                (0m,       6_000m,  0.19m),
                (6_000m,  50_000m,  0.21m),
                (50_000m, 200_000m, 0.23m),
                (200_000m, decimal.MaxValue, 0.26m)
            };

    // ── Regional brackets (tramo autonómico) — 2024 ───────────────────────────
    private static readonly Dictionary<string, (decimal From, decimal To, decimal Rate)[]> RegionalBrackets = new()
    {
        ["MAD"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12_450m, 0.090m), (12_450m, 17_707m, 0.095m), (17_707m, 33_007m, 0.100m),
            (33_007m, 53_407m, 0.110m), (53_407m, decimal.MaxValue, 0.125m)
        },
        ["CAT"] = new (decimal, decimal, decimal)[]
        {
            (0m, 17_707m, 0.105m), (17_707m, 33_007m, 0.120m), (33_007m, 53_407m, 0.140m),
            (53_407m, 90_000m, 0.155m), (90_000m, 120_000m, 0.185m),
            (120_000m, 175_000m, 0.215m), (175_000m, decimal.MaxValue, 0.255m)
        },
        ["AND"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12_450m, 0.095m), (12_450m, 20_200m, 0.120m), (20_200m, 35_200m, 0.140m),
            (35_200m, 60_000m, 0.185m), (60_000m, decimal.MaxValue, 0.225m)
        },
        ["VAL"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12_450m, 0.100m), (12_450m, 20_200m, 0.125m), (20_200m, 35_200m, 0.155m),
            (35_200m, 60_000m, 0.195m), (60_000m, 120_000m, 0.235m),
            (120_000m, decimal.MaxValue, 0.250m)
        },
        ["GAL"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12_450m, 0.095m), (12_450m, 20_200m, 0.120m), (20_200m, 35_200m, 0.140m),
            (35_200m, 60_000m, 0.185m), (60_000m, decimal.MaxValue, 0.225m)
        },
        ["ARA"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12_450m, 0.100m), (12_450m, 15_320m, 0.120m), (15_320m, 19_291m, 0.140m),
            (19_291m, 34_360m, 0.165m), (34_360m, 57_614m, 0.200m),
            (57_614m, decimal.MaxValue, 0.250m)
        },
        ["AST"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12_450m, 0.100m), (12_450m, 17_707m, 0.120m), (17_707m, 33_007m, 0.140m),
            (33_007m, 53_407m, 0.185m), (53_407m, 70_000m, 0.215m),
            (70_000m, 90_000m, 0.225m), (90_000m, decimal.MaxValue, 0.250m)
        },
        ["CAN"] = new (decimal, decimal, decimal)[]
        {
            (0m, 13_050m, 0.090m), (13_050m, 17_707m, 0.115m), (17_707m, 33_007m, 0.140m),
            (33_007m, 53_407m, 0.185m), (53_407m, decimal.MaxValue, 0.235m)
        },
        ["BAL"] = new (decimal, decimal, decimal)[]
        {
            (0m, 10_000m, 0.095m), (10_000m, 18_000m, 0.115m), (18_000m, 30_000m, 0.145m),
            (30_000m, 48_000m, 0.195m), (48_000m, 70_000m, 0.225m),
            (70_000m, 100_000m, 0.235m), (100_000m, decimal.MaxValue, 0.245m)
        },
        ["MUR"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12_450m, 0.095m), (12_450m, 20_200m, 0.115m), (20_200m, 35_200m, 0.140m),
            (35_200m, 60_000m, 0.190m), (60_000m, decimal.MaxValue, 0.235m)
        },
        ["RIO"] = new (decimal, decimal, decimal)[]
        {
            (0m, 12_450m, 0.090m), (12_450m, 20_200m, 0.115m), (20_200m, 35_200m, 0.130m),
            (35_200m, 60_000m, 0.175m), (60_000m, decimal.MaxValue, 0.200m)
        },
        ["CLM"] = new (decimal, decimal, decimal)[]  // Castilla-La Mancha
        {
            (0m, 12_450m, 0.095m), (12_450m, 20_200m, 0.120m), (20_200m, 35_200m, 0.140m),
            (35_200m, 60_000m, 0.185m), (60_000m, decimal.MaxValue, 0.225m)
        },
        ["EXT"] = new (decimal, decimal, decimal)[]  // Extremadura
        {
            (0m, 12_450m, 0.100m), (12_450m, 20_200m, 0.120m), (20_200m, 35_200m, 0.150m),
            (35_200m, 60_000m, 0.195m), (60_000m, decimal.MaxValue, 0.250m)
        },
        ["CNT"] = new (decimal, decimal, decimal)[]  // Cantabria
        {
            (0m, 12_450m, 0.095m), (12_450m, 20_200m, 0.120m), (20_200m, 35_200m, 0.140m),
            (35_200m, 60_000m, 0.185m), (60_000m, decimal.MaxValue, 0.225m)
        }
    };

    private static readonly Dictionary<string, string> CommunityNames = new()
    {
        ["MAD"] = "Comunidad de Madrid",     ["CAT"] = "Cataluña",
        ["AND"] = "Andalucía",               ["VAL"] = "Comunitat Valenciana",
        ["GAL"] = "Galicia",                 ["ARA"] = "Aragón",
        ["AST"] = "Asturias",                ["CAN"] = "Canarias",
        ["BAL"] = "Illes Balears",           ["MUR"] = "Región de Murcia",
        ["RIO"] = "La Rioja",                ["CLM"] = "Castilla-La Mancha",
        ["EXT"] = "Extremadura",             ["CNT"] = "Cantabria"
    };

    // ── Personal minimum (mínimo personal y familiar) — Art. 56-61 LIRPF ─────
    // Base personal allowance
    private const decimal PersonalMinimum = 5_550m;  // < 65 years (Art. 57 §1)

    // Mínimo por descendientes (Art. 58 LIRPF) — reduces the tax base
    private static readonly decimal[] ChildMinimos = { 2_400m, 2_700m, 4_000m, 4_500m };
    private const decimal ChildUnder3Bonus = 2_800m;  // Additional for each child under 3

    // ── Employment reduction (reducción por rendimientos del trabajo) ──────────
    // Art. 20 LIRPF. Scales based on net work income.
    // Net work income thresholds for 2024:
    private const decimal EmpReductionFull    = 5_565m;   // If net ≤ 15,105 EUR
    private const decimal EmpReductionPartial = 2_000m;   // If net > 16,825 EUR (minimum)
    private const decimal EmpThresholdLow     = 15_105m;
    private const decimal EmpThresholdHigh    = 16_825m;

    // ── Pension plan deduction ────────────────────────────────────────────────
    // Art. 51 LIRPF: min(1,500 EUR, 30% of net income) from 2022
    private const decimal PensionVoluntaryCap = 1_500m;

    // ── Autónomos social contributions (RETA) — новая система з 2023 (RDL 13/2022) ──
    // Траншева система на основі чистого річного доходу; ставка × 12 місяців.
    // Source: TGSS — Orden ISM/835/2023 (2023), Orden ISM/2/2024 (2024).
    private static (decimal NetFrom, decimal NetTo, decimal MonthlyContrib)[] GetAutonomosTranches(int taxYear)
    {
        if (taxYear < 2023)
        {
            // До 2023: фіксована cuota mínima (не залежить від доходу)
            return new[] { (decimal.MinValue, decimal.MaxValue, 294.00m) };
        }
        if (taxYear == 2023)
        {
            // 2023: перший рік нової системи (Orden ISM/835/2023)
            return new (decimal, decimal, decimal)[]
            {
                (decimal.MinValue, 8_040m,  230.15m),
                (8_040m,  10_800m,  260.50m),
                (10_800m, 12_600m,  275.83m),
                (12_600m, 17_000m,  294.00m),
                (17_000m, 18_000m,  294.00m),
                (18_000m, 23_100m,  294.00m),
                (23_100m, 33_000m,  370.60m),
                (33_000m, 48_841m,  501.49m),
                (48_841m, 60_000m,  501.49m),
                (60_000m, 75_000m,  501.49m),
                (75_000m, 85_000m,  501.49m),
                (85_000m, 90_000m,  501.49m),
                (90_000m, 99_000m,  501.49m),
                (99_000m, 130_000m, 501.49m),
                (130_000m, decimal.MaxValue, 1_267.00m)
            };
        }
        // 2024+ (Orden ISM/2/2024; 2025 — аналогічна таблиця)
        return new (decimal, decimal, decimal)[]
        {
            (decimal.MinValue, 8_040m,  225.00m),
            (8_040m,  10_800m,  249.00m),
            (10_800m, 12_600m,  266.00m),
            (12_600m, 17_000m,  291.00m),
            (17_000m, 18_000m,  294.00m),
            (18_000m, 23_100m,  294.00m),
            (23_100m, 33_000m,  350.00m),
            (33_000m, 48_841m,  530.00m),
            (48_841m, 60_000m,  530.00m),
            (60_000m, 75_000m,  530.00m),
            (75_000m, 85_000m,  530.00m),
            (85_000m, 90_000m,  530.00m),
            (90_000m,  99_000m, 530.00m),
            (99_000m, 130_000m, 530.00m),
            (130_000m, decimal.MaxValue, 1_267.00m)
        };
    }

    private static readonly HashSet<string> SpecialCategories =
        new() { "DIVIDEND", "INTEREST", "PROPERTY_SALE" };

    public string CountryCode  => "ES";
    public string BaseCurrency => "EUR";

    public TaxCalculationResult Calculate(TaxProfile profile, Dictionary<string, decimal> exchangeRates)
    {
        var breakdown         = new List<CalculationBreakdownItem>();
        var currencyBreakdown = new Dictionary<string, decimal>();
        var yearFraction      = GetResidenceFraction(profile, profile.ResidencePeriods.FirstOrDefault()?.Country ?? "ES");

        decimal totalIncomeEUR      = 0m;
        decimal taxPaidEUR          = 0m;
        decimal specialBaseEUR      = 0m;
        decimal regularIncomeEUR    = 0m;
        decimal employmentIncomeEUR = 0m;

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
                specialBaseEUR += grossEUR;
            else
            {
                regularIncomeEUR += grossEUR;
                if (income.Category == "EMPLOYMENT") employmentIncomeEUR += grossEUR;
            }
        }

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "income",
            Label    = "Rendimientos brutos totales / Total gross income",
            Amount   = totalIncomeEUR,
            Currency = "EUR",
            Note     = "Convertido de todas las divisas declaradas."
        });

        // ── Autónomos social contributions (RETA) ─────────────────────────────
        decimal autonomosContribEUR = 0m;
        var isAutonomo = string.Equals(profile.SelfEmployedStatus, "AUTONOMO",
                             StringComparison.OrdinalIgnoreCase);

        if (isAutonomo)
        {
            // Net income estimate: revenue - expenses (or use declared self-employed revenue)
            var revenue  = (profile.SelfEmployedRevenue ?? 0m)
                         * GetRate(profile.SelfEmployedCurrency, exchangeRates);
            var expenses = profile.SelfEmployedUseStandardExpenses
                ? revenue * 0.30m   // Standard 30% deduction for services
                : (profile.SelfEmployedExpenses ?? 0m) * GetRate(profile.SelfEmployedCurrency, exchangeRates);
            var netIncome = Math.Max(0m, revenue - expenses);

            autonomosContribEUR = GetAutononosContrib(netIncome, profile.TaxYear);
            regularIncomeEUR    = Math.Max(0m, regularIncomeEUR - autonomosContribEUR);

            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "social",
                Label    = "Cuota RETA (Autónomos — Seg. Social)",
                Base     = netIncome,
                Amount   = autonomosContribEUR,
                Currency = "EUR",
                Note     = $"Sistema de cotización por ingresos reales (RDL 13/2022). " +
                           $"Ingreso neto estimado: {netIncome:F2} EUR. " +
                           $"Cuota mensual × 12 según tramo 2024."
            });
        }
        else if ((profile.SocialInsurance?.ContributionsPaidInES ?? 0m) > 0m)
        {
            // Manually entered contributions
            autonomosContribEUR = profile.SocialInsurance!.ContributionsPaidInES!.Value;
            regularIncomeEUR    = Math.Max(0m, regularIncomeEUR - autonomosContribEUR);
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "social",
                Label    = "Cotizaciones a la Seguridad Social (introducidas manualmente)",
                Amount   = autonomosContribEUR,
                Currency = "EUR",
                Note     = "Deducibles del rendimiento neto."
            });
        }

        // ── Employment expense reduction (reducción por rendimientos del trabajo) ─
        var empReduction = CalculateEmploymentReduction(employmentIncomeEUR);

        // ── Personal minimum (mínimo personal) ───────────────────────────────
        // mínimo personal reduces the tax BASE (not the tax liability directly)
        // together with mínimo por descendientes.
        var minimoPersonal = PersonalMinimum; // Age-based additions not implemented (simplification)

        // ── Mínimo por descendientes (Art. 58 LIRPF) ─────────────────────────
        var minimoDescendientes = CalculateMinimoDescendientes(profile);

        var totalMinimos = minimoPersonal + minimoDescendientes;

        // Pre-deduction taxable base
        var preDeductionTaxable = Math.Max(0m, regularIncomeEUR - empReduction);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "deduction",
            Label    = "Reducción por rendimientos del trabajo (Art. 20 LIRPF)",
            Amount   = empReduction,
            Base     = employmentIncomeEUR,
            Currency = "EUR",
            Note     = $"Reducción escalonada según rendimientos netos del trabajo."
        });

        var deductions       = CalculateDeductions(profile, preDeductionTaxable);
        var appliedDeduction = Math.Min(preDeductionTaxable, deductions.Total);

        // Base liquidable general = base imponible - reducciones
        var baseLiquidable   = Math.Max(0m, preDeductionTaxable - appliedDeduction);

        if (appliedDeduction > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "deduction",
                Label    = "Reducciones en base imponible (aportaciones plan de pensiones, etc.)",
                Amount   = appliedDeduction,
                Base     = preDeductionTaxable,
                Currency = "EUR"
            });

        // Taxable base after applying mínimo personal y familiar
        var taxableAfterMinimos = Math.Max(0m, baseLiquidable - totalMinimos);

        if (totalMinimos > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "deduction",
                Label    = "Mínimo personal y familiar (Art. 56-58 LIRPF)",
                Amount   = Math.Min(baseLiquidable, totalMinimos),
                Base     = baseLiquidable,
                Currency = "EUR",
                Note     = $"Mínimo personal: {minimoPersonal:F0} EUR + " +
                           $"Mínimo descendientes: {minimoDescendientes:F0} EUR."
            });

        // ── State IRPF (tramo estatal) ────────────────────────────────────────
        var stateTaxEUR   = ApplyBrackets(taxableAfterMinimos, GetStateBrackets(profile.TaxYear));

        // ── Regional IRPF (tramo autonómico) ──────────────────────────────────
        var community     = profile.AutonomousCommunity ?? "";
        var communityName = CommunityNames.TryGetValue(community, out var cn) ? cn : community;
        var hasRegional   = RegionalBrackets.TryGetValue(community, out var regBrackets);
        var regionalTaxEUR= hasRegional ? ApplyBrackets(taxableAfterMinimos, regBrackets!) : 0m;

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "tax",
            Label    = "IRPF — tramo estatal (Art. 63 LIRPF)",
            Amount   = stateTaxEUR,
            Base     = taxableAfterMinimos,
            Currency = "EUR",
            Note     = hasRegional
                ? $"Tramo estatal para {communityName}."
                : "Solo tramo estatal. Seleccione comunidad autónoma para el cálculo completo."
        });

        if (hasRegional)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = $"IRPF — tramo autonómico ({communityName})",
                Amount   = regionalTaxEUR,
                Base     = taxableAfterMinimos,
                Currency = "EUR",
                Note     = $"Tarifas autonómicas 2024."
            });
        else
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = "IRPF — tramo autonómico (no seleccionado)",
                Amount   = 0m,
                Base     = taxableAfterMinimos,
                Currency = "EUR",
                Note     = "Seleccione su comunidad autónoma para calcular el tramo autonómico."
            });

        // ── Savings tax (rentas del ahorro) ───────────────────────────────────
        var savingsTaxEUR = ApplyBrackets(specialBaseEUR, GetSavingsBrackets(profile.TaxYear));

        if (savingsTaxEUR > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = "Impuesto rentas del ahorro (dividendos, intereses, plus-valías)",
                Amount   = savingsTaxEUR,
                Base     = specialBaseEUR,
                Currency = "EUR",
                Note     = "Tarifa del ahorro (Art. 66 LIRPF)."
            });

        // ── Donations tax credit (deducción por donativos) ────────────────────
        // Art. 68.3 LIRPF + Ley 49/2002: 80% of first €250 + 35%/40% of the rest.
        // Applied as a TAX CREDIT (deducción de la cuota), not income deduction.
        var donationsCredit = CalculateDonationsCredit(profile, taxableAfterMinimos);
        if (donationsCredit > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "credit",
                Label    = "Deducción por donativos (Art. 68.3 LIRPF / Ley 49/2002)",
                Amount   = donationsCredit,
                Currency = "EUR",
                Note     = "80% primeros 250 EUR + 35% resto (40% donantes habituales ≥3 años). Base máx.: 10% base liquidable."
            });

        var estimatedTaxEUR = stateTaxEUR + regionalTaxEUR + savingsTaxEUR - donationsCredit;
        estimatedTaxEUR     = Math.Max(0m, estimatedTaxEUR);

        var remaining       = estimatedTaxEUR - taxPaidEUR;
        var overpayment     = remaining < 0m ? Math.Abs(remaining) : 0m;
        var remainingTaxEUR = Math.Max(0m, remaining);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "payment",
            Label    = "Retenciones e ingresos a cuenta / Tax already withheld",
            Amount   = taxPaidEUR,
            Currency = "EUR"
        });
        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "summary",
            Label    = "Cuota diferencial / Final tax due",
            Amount   = remainingTaxEUR,
            Currency = "EUR",
            Note     = overpayment > 0m ? $"A devolver: {overpayment:F2} EUR" : null
        });

        return new TaxCalculationResult
        {
            CountryCode           = "ES",
            Currency              = "EUR",
            TotalIncomeBGN        = totalIncomeEUR,
            SocialSecurityBGN     = autonomosContribEUR,
            HealthInsuranceBGN    = 0m,
            TotalTaxableIncomeBGN = taxableAfterMinimos + specialBaseEUR,
            EstimatedTaxBGN       = estimatedTaxEUR,
            TaxPaidBGN            = taxPaidEUR,
            RemainingTaxBGN       = remainingTaxEUR,
            Overpayment           = overpayment,
            CurrencyBreakdown     = currencyBreakdown,
            Deductions            = new DeductionsBreakdown
            {
                Children   = minimoDescendientes,
                Disability = deductions.Disability,
                Mortgage   = 0m,
                Education  = 0m,
                Voluntary  = deductions.Voluntary,
                Donations  = donationsCredit,
                Renovation = 0m,
                Total      = appliedDeduction + totalMinimos
            },
            DividendTax         = savingsTaxEUR,
            RentTax             = 0m,
            InterestTax         = 0m,
            PropertySaleTax     = 0m,
            EarlyFilingDiscount = 0m,
            FinalTaxDue         = remainingTaxEUR,
            CalculationConfidence = new CalculationConfidenceResult { Level = "HIGH" },
            Breakdown           = breakdown
        };
    }

    // ── Employment reduction — Art. 20 LIRPF ─────────────────────────────────
    private static decimal CalculateEmploymentReduction(decimal empIncome)
    {
        if (empIncome <= 0m) return 0m;
        if (empIncome <= EmpThresholdLow)  return EmpReductionFull;
        if (empIncome >= EmpThresholdHigh) return EmpReductionPartial;
        // Linear interpolation between thresholds
        var ratio = (empIncome - EmpThresholdLow) / (EmpThresholdHigh - EmpThresholdLow);
        return EmpReductionFull - ratio * (EmpReductionFull - EmpReductionPartial);
    }

    // ── Mínimo por descendientes — Art. 58 LIRPF ─────────────────────────────
    private static decimal CalculateMinimoDescendientes(TaxProfile profile)
    {
        var children  = profile.Deductions.Children;
        var total     = 0m;

        for (var i = 0; i < children.Count; i++)
        {
            var c   = children[i];
            var idx = Math.Min(i, ChildMinimos.Length - 1);  // 4th child and beyond = 4,500 EUR each
            total  += ChildMinimos[idx];

            // Additional for children under 3
            if (!string.IsNullOrEmpty(c.BirthDate) && DateOnly.TryParse(c.BirthDate, out var bd))
            {
                // Age at year-end
                var age = profile.TaxYear - bd.Year;
                if (bd > new DateOnly(profile.TaxYear, bd.Month, bd.Day)) age--;
                if (age < 3) total += ChildUnder3Bonus;
            }

            // Disabled child: additional mínimo
            if (c.IsDisabled == true) total += 3_000m; // Discapacidad básica del descendiente
        }

        return total;
    }

    // ── Autónomos RETA contribution (annual, year-dependent) ─────────────────
    private static decimal GetAutononosContrib(decimal netAnnualIncome, int taxYear)
    {
        var tranches = GetAutonomosTranches(taxYear);
        foreach (var (from, to, monthly) in tranches)
        {
            if (netAnnualIncome <= to)
                return monthly * 12m;
        }
        return tranches[^1].MonthlyContrib * 12m;
    }

    // ── Donations tax credit — Art. 68.3 LIRPF / Ley 49/2002 ────────────────
    // Applied as a deducción de la cuota (credit against tax due, not income deduction).
    // Rates: 80% on first €250 (raised from €150 by Ley 13/2023, effective 2023 tax year),
    //        40% on rest for habitual donors (IsPublicBenefit flag as proxy),
    //        35% on rest for non-habitual donors.
    // Base cap: eligible donation amount ≤ 10% of base liquidable (Art. 69.1 LIRPF).
    private static decimal CalculateDonationsCredit(TaxProfile profile, decimal taxableIncome)
    {
        var total = profile.Deductions.Donations.Sum(d => Math.Max(0m, d.Amount));
        if (total <= 0m) return 0m;

        // Cap eligible donation amount at 10% of base liquidable
        var eligible      = Math.Min(total, Math.Max(0m, taxableIncome) * 0.10m);
        var isHabitual    = profile.Deductions.Donations.Any(d => d.IsPublicBenefit == true);
        var upperRate     = isHabitual ? 0.40m : 0.35m;
        var firstBracket  = Math.Min(eligible, 250m);
        var remainder     = Math.Max(0m, eligible - 250m);

        return firstBracket * 0.80m + remainder * upperRate;
    }

    // ── General deductions ────────────────────────────────────────────────────
    private static (decimal Disability, decimal Voluntary, decimal Total)
        CalculateDeductions(TaxProfile profile, decimal taxableIncome)
    {
        // Art. 51 LIRPF — aportaciones plan de pensiones individuales
        var voluntary = Math.Min(
            Math.Max(0m, profile.Deductions.VoluntaryContributions.Pension),
            PensionVoluntaryCap);

        // Art. 60 LIRPF — mínimo por discapacidad del contribuyente
        // Integrated into mínimo personal y familiar (not a separate deduction in base liquidable).
        // Here we compute it as the discapacidad adjustment to the base.
        var disability = 0m;
        if (profile.Deductions.HasDisability)
        {
            var pct = profile.Deductions.DisabilityPercentage ?? 0;
            // Art. 60 §1: ≥33%: 3,150 EUR; ≥65%: 9,360 EUR (2024 values)
            if (pct >= 65)       disability = 9_360m;
            else if (pct >= 33)  disability = 3_150m;
        }

        var total = voluntary + disability;
        return (disability, voluntary, total);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private static decimal ApplyBrackets(decimal amount, (decimal From, decimal To, decimal Rate)[] brackets)
    {
        var b   = Math.Max(0m, amount);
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
