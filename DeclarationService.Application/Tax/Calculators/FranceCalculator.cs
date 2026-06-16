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

    // ── PFU — Prélèvement Forfaitaire Unique ──────────────────────────────────
    // Applies to DIVIDEND and INTEREST only. PROPERTY_SALE uses Art. 150 U CGI (separate regime).
    // 12.8% IR + 17.2% prélèvements sociaux = 30% through 2024.
    private static decimal GetPfuRate(int taxYear) => 0.30m;

    // ── Salary expense abatement (Art. 83 CGI) ────────────────────────────────
    private const decimal SalaryAllowanceRate = 0.10m;
    private const decimal SalaryAllowanceMin  = 504m;    // 2024 (updated from 495 EUR)
    private const decimal SalaryAllowanceMax  = 14_171m; // 2024

    // ── Voluntary pension deduction PER/PERIN (Art. 163 quatervicies CGI) ─────
    private const decimal PerDeductionRate = 0.10m;
    private const decimal PerFloorEUR      = 4_637m;
    private const decimal PerCeilingEUR    = 37_094m;

    // ── Donation tax credit (Art. 200 CGI) ────────────────────────────────────
    private const decimal DonationCapRatio          = 0.20m;
    private const decimal DonationHardshipThreshold = 2_000m;
    private const decimal DonationHardshipRate      = 0.75m;
    private const decimal DonationStandardRate      = 0.66m;

    // ── Prélèvements sociaux rate (Art. 1600-0 C CGI) ─────────────────────────
    // Applied on: rental income, plus-values immobilières (separate from PFU which bundles IR+PS)
    private const decimal PrelevementsSociauxRate = 0.172m;

    // ── Micro-foncier regime (Art. 32 CGI) ────────────────────────────────────
    // 30% abatement on gross rent if total annual rent ≤ 15,000 EUR
    private const decimal MicroFoncierThreshold = 15_000m;
    private const decimal MicroFoncierAbatement = 0.30m;

    // ── Garde d'enfants crédit (Art. 200 quater B CGI) ────────────────────────
    // 50% of childcare expenses (crèche, assistante maternelle), cap 3,500 EUR per child under 6
    private const decimal GardeEnfantsRate        = 0.50m;
    private const decimal GardeEnfantsCapPerChild = 3_500m;

    // ── Emploi à domicile crédit (Art. 199 sexdecies CGI) ────────────────────
    // 50% of home-service expenses (cleaning, home help), expenses cap 12,000 EUR/year
    private const decimal EmploiDomicileRate       = 0.50m;
    private const decimal EmploiDomicileExpenseCap = 12_000m;

    // ── Quotient familial cap per extra half-part (Art. 197 CGI) ─────────────
    private static decimal GetQfCapPerHalfPart(int taxYear) => taxYear >= 2024 ? 1_759m : 1_678m;

    // ── Micro-entrepreneur social contribution rates (URSSAF, taux 2024) ──────
    private static decimal GetMicroContributionRate(string? activityType) => activityType switch
    {
        "COMMERCIAL" => 0.123m,  // Vente de marchandises (BIC)
        "LIBERAL"    => 0.211m,  // Professions libérales CIPAV
        _            => 0.212m   // Prestations de services BIC/BNC
    };

    // PFU covers financial instruments only; PROPERTY_SALE is excluded
    private static readonly HashSet<string> PfuCategories = new() { "DIVIDEND", "INTEREST" };

    public string CountryCode  => "FR";
    public string BaseCurrency => "EUR";

    public TaxCalculationResult Calculate(TaxProfile profile, Dictionary<string, decimal> exchangeRates)
    {
        var breakdown         = new List<CalculationBreakdownItem>();
        var currencyBreakdown = new Dictionary<string, decimal>();
        var warnings          = new List<string>();

        // Fix: use "FR" explicitly — not profile.ResidencePeriods.FirstOrDefault()
        var yearFraction = GetResidenceFraction(profile, "FR");

        decimal totalIncomeEUR      = 0m;
        decimal taxPaidEUR          = 0m;
        decimal pfuBaseEUR          = 0m;   // DIVIDEND + INTEREST → PFU
        decimal regularIncomeEUR    = 0m;   // progressive IR base
        decimal employmentIncomeEUR = 0m;
        decimal rentGrossEUR        = 0m;   // RENT tracked separately (micro-foncier + PS)
        decimal propertySaleTaxEUR  = 0m;   // plus-values immobilières (separate regime)

        var isMicro = string.Equals(profile.SelfEmployedStatus, "MICRO_ENTREPRENEUR",
                          StringComparison.OrdinalIgnoreCase)
                      && (profile.SelfEmployedRevenue ?? 0m) > 0;

        foreach (var income in profile.Incomes)
        {
            var pm           = GetPeriodMultiplier(income.Period, income.MonthsActive, yearFraction);
            var annualAmount = income.GrossAmount * pm;
            var grossEUR     = annualAmount * GetRate(income.Currency, exchangeRates);
            var curr         = income.Currency ?? "EUR";

            totalIncomeEUR += grossEUR;
            currencyBreakdown[curr] = currencyBreakdown.GetValueOrDefault(curr) + annualAmount;

            if (income.Category == "PROPERTY_SALE")
                continue; // processed in dedicated loop below with abatement

            if (income.Category == "RENT")
            {
                rentGrossEUR += grossEUR;
                taxPaidEUR   += income.TaxWithheld * pm * GetRate(income.Currency, exchangeRates);
                continue;
            }

            if (PfuCategories.Contains(income.Category))
            {
                pfuBaseEUR += grossEUR;
                taxPaidEUR += income.TaxWithheld * pm * GetRate(income.Currency, exchangeRates);
                continue;
            }

            if (isMicro && income.Category is "FREELANCE" or "BUSINESS")
                continue; // double-count guard: handled via SelfEmployedRevenue below

            regularIncomeEUR += grossEUR;
            if (income.Category == "EMPLOYMENT") employmentIncomeEUR += grossEUR;
            taxPaidEUR += income.TaxWithheld * pm * GetRate(income.Currency, exchangeRates);
        }

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "income",
            Label    = "Revenus bruts totaux / Total gross income",
            Amount   = totalIncomeEUR,
            Currency = "EUR",
            Note     = "Converti depuis toutes les devises déclarées."
        });

        // ── Plus-values immobilières (PROPERTY_SALE) ──────────────────────────
        // Art. 150 U CGI: gain = prix cession − prix acquisition.
        // Tax = 19% IR + 17.2% PS, each with distinct holding-period abatements (Art. 150 VC CGI).
        // Fully distinct from PFU which applies only to financial instruments.
        foreach (var income in profile.Incomes.Where(i => i.Category == "PROPERTY_SALE"))
        {
            var pm          = GetPeriodMultiplier(income.Period, income.MonthsActive, yearFraction);
            var saleEUR     = income.GrossAmount * pm * GetRate(income.Currency, exchangeRates);
            var purchaseEUR = (income.PropertyPurchasePrice ?? 0m) * GetRate(income.Currency, exchangeRates);
            var netGain     = Math.Max(0m, saleEUR - purchaseEUR);
            taxPaidEUR     += income.TaxWithheld * pm * GetRate(income.Currency, exchangeRates);

            if (netGain <= 0m)
            {
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section  = "tax",
                    Label    = "Plus-value immobilière: pas de gain / No taxable gain",
                    Amount   = 0m,
                    Currency = "EUR",
                    Note     = "Prix de cession ≤ prix d'acquisition. Aucune plus-value imposable."
                });
                continue;
            }

            var yearsHeld   = income.PropertyHoldingYears ?? 0;
            var irAbatement = GetPropertyIrAbatement(yearsHeld);
            var psAbatement = GetPropertyPsAbatement(yearsHeld);
            var irBase      = netGain * (1m - irAbatement);
            var psBase      = netGain * (1m - psAbatement);
            var irTax       = irBase * 0.19m;
            var psTax       = psBase * PrelevementsSociauxRate;
            propertySaleTaxEUR += irTax + psTax;

            if (yearsHeld == 0)
                warnings.Add("PropertyHoldingYears non renseigné pour PROPERTY_SALE — l'abattement plus-value peut être inexact.");

            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = $"Plus-value immobilière — {(income.PropertySaleType ?? "bien immeuble")} ({yearsHeld} ans de détention)",
                Amount   = irTax + psTax,
                Base     = netGain,
                Currency = "EUR",
                Note     = $"Abattement IR {irAbatement * 100:F0}% → base {irBase:F2} EUR × 19% = {irTax:F2} EUR. " +
                           $"Abattement PS {psAbatement * 100:F0}% → base {psBase:F2} EUR × 17.2% = {psTax:F2} EUR. " +
                           "(Art. 150 U + Art. 150 VC CGI)"
            });
        }

        // ── Rent income: micro-foncier abatement + prélèvements sociaux 17.2% ─
        // Art. 32 CGI: micro-foncier 30% abatement if gross rent ≤ 15,000 EUR/year.
        // PS 17.2% is levied on net rental income regardless of regime (Art. 1600-0 C CGI).
        decimal rentTaxableEUR = 0m;
        decimal rentPsEUR      = 0m;

        if (rentGrossEUR > 0m)
        {
            bool    isMicroFoncier = rentGrossEUR <= MicroFoncierThreshold;
            decimal foncierAbat   = isMicroFoncier ? MicroFoncierAbatement : 0m;
            rentTaxableEUR  = rentGrossEUR * (1m - foncierAbat);
            regularIncomeEUR += rentTaxableEUR;
            rentPsEUR        = rentTaxableEUR * PrelevementsSociauxRate;

            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "income",
                Label    = isMicroFoncier
                    ? "Revenus fonciers — micro-foncier (abattement 30%, Art. 32 CGI)"
                    : "Revenus fonciers — régime réel (sans abattement forfaitaire)",
                Amount   = rentTaxableEUR,
                Base     = rentGrossEUR,
                Rate     = foncierAbat,
                Currency = "EUR",
                Note     = isMicroFoncier
                    ? $"Revenus bruts {rentGrossEUR:F2} EUR ≤ 15 000 EUR → abattement forfaitaire 30%."
                    : $"Revenus bruts {rentGrossEUR:F2} EUR > 15 000 EUR → régime réel recommandé (Form 2044)."
            });

            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "social",
                Label    = "Prélèvements sociaux — revenus fonciers (17.2%)",
                Amount   = rentPsEUR,
                Base     = rentTaxableEUR,
                Rate     = PrelevementsSociauxRate,
                Currency = "EUR",
                Note     = "CSG 9.2% + CRDS 0.5% + prélèvement solidarité 7.5% (Art. 1600-0 C CGI). " +
                           "Applicables sur le revenu net foncier, quelle que soit la tranche IR."
            });

            if (rentGrossEUR > MicroFoncierThreshold)
                warnings.Add("Revenus fonciers > 15 000 EUR : régime réel obligatoire — déclarez les charges réelles sur Form 2044.");
        }

        // ── Social contributions for micro-entrepreneur ───────────────────────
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
                Note     = $"Taux {rate * 100:F1}% ({profile.SelfEmployedActivityType ?? "SERVICES"}). " +
                           "Calculées sur CA HT. Non déductibles du revenu imposable en régime micro."
            });

            decimal microAbatement = profile.SelfEmployedActivityType switch
            {
                "COMMERCIAL" => 0.71m,
                "LIBERAL"    => 0.34m,
                _            => 0.50m
            };
            var microTaxable = revenue * (1m - microAbatement);
            regularIncomeEUR += microTaxable;

            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "income",
                Label    = $"Revenu micro-entrepreneur (après abattement {microAbatement * 100:F0}%)",
                Base     = revenue,
                Amount   = microTaxable,
                Currency = "EUR",
                Note     = $"Abattement forfaitaire {microAbatement * 100:F0}% (Art. 50-0 ou 102 ter CGI)."
            });
        }
        else if (profile.IsSelfInsured == "YES" && (profile.SocialInsurance?.ContributionsPaidInFR ?? 0m) > 0)
        {
            // Regular TNS (travailleur non salarié): contributions deductible from income (Art. 154 bis CGI)
            var paid = profile.SocialInsurance!.ContributionsPaidInFR!.Value;
            selfEmployedContribEUR = paid;
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "social",
                Label    = "Cotisations sociales TNS (déductibles du revenu, Art. 154 bis CGI)",
                Amount   = paid,
                Currency = "EUR"
            });
            regularIncomeEUR = Math.Max(0m, regularIncomeEUR - paid);
        }

        // ── Salary expense abatement (abattement 10% OR frais réels, Art. 83 CGI) ─
        decimal salaryAllowance;
        string  fraisLabel;

        if (profile.FrFraisReelsEnabled && (profile.FrFraisReels ?? 0m) > 0m && employmentIncomeEUR > 0m)
        {
            // Frais réels: actual declared expenses, not capped but must exceed 10% floor to be worth it
            var reelsEUR = profile.FrFraisReels!.Value;
            salaryAllowance = reelsEUR;
            fraisLabel = $"Frais réels déclarés (Art. 83 CGI) — {reelsEUR:F2} EUR";
            warnings.Add("Frais réels sélectionnés : conservez vos justificatifs (note de frais, tickets, km) — vérification possible dans les 3 ans.");
        }
        else
        {
            salaryAllowance = employmentIncomeEUR > 0m
                ? Math.Min(Math.Max(employmentIncomeEUR * SalaryAllowanceRate, SalaryAllowanceMin), SalaryAllowanceMax)
                : 0m;
            fraisLabel = $"Abattement forfaitaire frais professionnels 10% (Art. 83 CGI)";
        }

        var preDeductionTaxable = Math.Max(0m, regularIncomeEUR - salaryAllowance);
        var deductions          = CalculateDeductions(profile, preDeductionTaxable);
        var appliedDeduction    = Math.Min(preDeductionTaxable, deductions.Total);
        var taxableRegularEUR   = Math.Max(0m, preDeductionTaxable - appliedDeduction);
        var donationsCredit     = CalculateDonationsCredit(profile, taxableRegularEUR);

        breakdown.Add(new CalculationBreakdownItem
        {
            Section  = "deduction",
            Label    = fraisLabel + " + déductions diverses",
            Amount   = salaryAllowance + appliedDeduction,
            Base     = regularIncomeEUR,
            Currency = "EUR",
            Note     = $"Abattement salarial {salaryAllowance:F2} EUR + déductions {appliedDeduction:F2} EUR."
        });

        // ── Quotient familial (Art. 197 CGI) ─────────────────────────────────
        var parts     = Math.Max(1m, FamilyParts(profile));
        var capHalf   = GetQfCapPerHalfPart(profile.TaxYear);
        var baseParts = profile.FilingMode switch
        {
            "JOINT_SPOUSE"  => 2m,
            "SINGLE_PARENT" => 1.5m,
            _               => 1m
        };

        var taxNoChildren     = ProgressiveTax(taxableRegularEUR / baseParts, profile.TaxYear) * baseParts;
        var taxWithQFUncapped = ProgressiveTax(taxableRegularEUR / parts, profile.TaxYear) * parts;
        var extraHalfParts    = (parts - baseParts) * 2m;
        var maxBenefit        = extraHalfParts * capHalf;
        var actualBenefit     = Math.Max(0m, taxNoChildren - taxWithQFUncapped);
        var cappedBenefit     = Math.Min(actualBenefit, maxBenefit);
        var regularTaxEUR     = Math.Max(0m, taxNoChildren - cappedBenefit);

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

        // ── PFU on DIVIDEND + INTEREST ─────────────────────────────────────────
        var pfuRate          = GetPfuRate(profile.TaxYear);
        var investmentTaxEUR = pfuBaseEUR * pfuRate;

        if (investmentTaxEUR > 0)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = $"PFU — Prélèvement Forfaitaire Unique ({pfuRate * 100:F0}%)",
                Amount   = investmentTaxEUR,
                Base     = pfuBaseEUR,
                Rate     = pfuRate,
                Currency = "EUR",
                Note     = "12.8% IR + 17.2% prélèvements sociaux. Dividendes et intérêts. (Art. 200 A CGI)"
            });

        // ── CEHR — Contribution Exceptionnelle sur les Hauts Revenus ─────────
        // Art. 223 sexies CGI. INDIVIDUAL: 3% on 250k–500k, 4% above 500k.
        // JOINT_SPOUSE: 3% on 500k–1M, 4% above 1M.
        var totalForCehr = taxableRegularEUR + pfuBaseEUR;
        var cehrEUR      = CalculateCehr(totalForCehr, profile.FilingMode);

        if (cehrEUR > 0m)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "tax",
                Label    = "CEHR — Contribution Exceptionnelle sur les Hauts Revenus",
                Amount   = cehrEUR,
                Base     = totalForCehr,
                Currency = "EUR",
                Note     = profile.FilingMode == "JOINT_SPOUSE"
                    ? "3% sur la tranche 500k–1M EUR, 4% au-delà de 1M EUR (foyer fiscal). (Art. 223 sexies CGI)"
                    : "3% sur la tranche 250k–500k EUR, 4% au-delà de 500k EUR (célibataire/veuf). (Art. 223 sexies CGI)"
            });

        // ── Tax credits ───────────────────────────────────────────────────────
        var gardeEnfantsCredit   = CalculateGardeEnfantsCredit(profile);
        var emploiDomicileCredit = CalculateEmploiDomicileCredit(profile);

        if (donationsCredit > 0m)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "credit",
                Label    = "Réduction d'impôt — dons aux œuvres (Art. 200 CGI)",
                Amount   = donationsCredit,
                Currency = "EUR",
                Note     = "75% sur les 2 000 premiers EUR (aide aux personnes en difficulté) ou 66% pour autres orgs. Plafond: 20% du RNI."
            });

        if (gardeEnfantsCredit > 0m)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "credit",
                Label    = "Crédit d'impôt — garde d'enfants hors domicile (Art. 200 quater B CGI)",
                Amount   = gardeEnfantsCredit,
                Currency = "EUR",
                Note     = $"50% des dépenses (crèche, assistante maternelle). Cap: {GardeEnfantsCapPerChild:F0} EUR crédit/enfant < 6 ans."
            });

        if (emploiDomicileCredit > 0m)
            breakdown.Add(new CalculationBreakdownItem
            {
                Section  = "credit",
                Label    = "Crédit d'impôt — emploi à domicile (Art. 199 sexdecies CGI)",
                Amount   = emploiDomicileCredit,
                Currency = "EUR",
                Note     = $"50% des dépenses de services à la personne. Plafond dépenses: {EmploiDomicileExpenseCap:F0} EUR/an."
            });

        var totalCredits    = donationsCredit + gardeEnfantsCredit + emploiDomicileCredit;
        var estimatedTaxEUR = Math.Max(0m,
            regularTaxEUR + investmentTaxEUR + rentPsEUR + propertySaleTaxEUR + cehrEUR - totalCredits);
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

        // ── Confidence ────────────────────────────────────────────────────────
        if (profile.Incomes.Any(i => i.Category == "PROPERTY_SALE" && (i.PropertyHoldingYears ?? 0) == 0))
            warnings.Add("Durée de détention immobilière non renseignée — l'abattement plus-value peut être inexact.");
        if (profile.Incomes.Any(i => !string.IsNullOrEmpty(i.SourceCountry)
                                     && !string.Equals(i.SourceCountry, "FR", StringComparison.OrdinalIgnoreCase)))
            warnings.Add("Revenus de source étrangère détectés. La convention France-Ukraine n'est pas en vigueur — risque de double imposition.");

        var confidenceLevel = warnings.Count == 0 ? "HIGH"
                            : warnings.Count == 1 ? "MEDIUM"
                            : "LOW";

        return new TaxCalculationResult
        {
            CountryCode           = "FR",
            Currency              = "EUR",
            TotalIncomeBGN        = totalIncomeEUR,
            SocialSecurityBGN     = selfEmployedContribEUR + rentPsEUR,
            HealthInsuranceBGN    = 0m,
            TotalTaxableIncomeBGN = taxableRegularEUR + pfuBaseEUR,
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
            RentTax             = rentPsEUR,
            InterestTax         = 0m,
            PropertySaleTax     = propertySaleTaxEUR,
            EarlyFilingDiscount = 0m,
            FinalTaxDue         = remainingTaxEUR,
            CalculationConfidence = new CalculationConfidenceResult
            {
                Level    = confidenceLevel,
                Warnings = warnings
            },
            Breakdown = breakdown
        };
    }

    // ── IR abatement on property gains (Art. 150 VC CGI) ─────────────────────
    // 0% for ≤5 years; 6%/yr for years 6–21; 4% for year 22; 100% exempt for 22+ years
    private static decimal GetPropertyIrAbatement(int yearsHeld)
    {
        if (yearsHeld >= 22) return 1.0m;
        if (yearsHeld <= 5)  return 0m;
        return Math.Min(1m, (yearsHeld - 5) * 0.06m); // year 21 = 96%, year 22 = 100%
    }

    // ── PS abatement on property gains (Art. 150 VC CGI) ─────────────────────
    // 1.65%/yr years 6–21; 1.6% year 22; 9%/yr years 23–30; 100% exempt for 30+ years
    private static decimal GetPropertyPsAbatement(int yearsHeld)
    {
        if (yearsHeld >= 30) return 1.0m;
        if (yearsHeld <= 5)  return 0m;
        if (yearsHeld <= 21) return (yearsHeld - 5) * 0.0165m;
        if (yearsHeld == 22) return 0.264m + 0.016m; // 16 × 1.65% + 1.6% = 28%
        return 0.28m + (yearsHeld - 22) * 0.09m;     // years 23–30
    }

    // ── CEHR (Art. 223 sexies CGI) ────────────────────────────────────────────
    private static decimal CalculateCehr(decimal totalTaxableIncome, string filingMode)
    {
        var (t1, t2) = filingMode == "JOINT_SPOUSE"
            ? (500_000m, 1_000_000m)
            : (250_000m, 500_000m);

        if (totalTaxableIncome <= t1) return 0m;

        return totalTaxableIncome > t2
            ? (t2 - t1) * 0.03m + (totalTaxableIncome - t2) * 0.04m
            : (totalTaxableIncome - t1) * 0.03m;
    }

    // ── Garde d'enfants crédit (Art. 200 quater B CGI) ───────────────────────
    // 50% of external childcare expenses, cap 3,500 EUR credit per child under 6
    private static decimal CalculateGardeEnfantsCredit(TaxProfile profile)
    {
        var expenses = profile.FrChildCareExpenses ?? 0m;
        if (expenses <= 0m) return 0m;

        var eligibleChildren = profile.Deductions.Children
            .Count(c => DateTime.TryParse(c.BirthDate, out var bd)
                        && (profile.TaxYear - bd.Year) < 6);

        if (eligibleChildren == 0) return 0m;

        var maxCredit = eligibleChildren * GardeEnfantsCapPerChild;
        return Math.Min(expenses * GardeEnfantsRate, maxCredit);
    }

    // ── Emploi à domicile crédit (Art. 199 sexdecies CGI) ────────────────────
    // 50% of eligible home-service expenses, expenses capped at 12,000 EUR/year
    private static decimal CalculateEmploiDomicileCredit(TaxProfile profile)
    {
        var expenses = profile.FrHomeServiceExpenses ?? 0m;
        if (expenses <= 0m) return 0m;

        return Math.Min(expenses, EmploiDomicileExpenseCap) * EmploiDomicileRate;
    }

    // ── Progressive tax (per income share, then ×parts) ──────────────────────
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

    // ── Quotient familial — number of fiscal parts (Art. 194 CGI) ────────────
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
        var perCap    = Math.Max(PerFloorEUR, Math.Min(Math.Max(0m, taxableIncome) * PerDeductionRate, PerCeilingEUR));
        var voluntary = Math.Min(Math.Max(0m, profile.Deductions.VoluntaryContributions.Pension), perCap);

        var disability = 0m;
        if (profile.Deductions.HasDisability)
        {
            var pct = profile.Deductions.DisabilityPercentage ?? 0;
            if (pct >= 80)
                disability = Math.Max(taxableIncome * 0.20m, 5_400m);
            else if (pct >= 50)
                disability = Math.Max(taxableIncome * 0.10m, 2_700m);
        }

        return (disability, voluntary, voluntary + disability);
    }

    // ── Donations tax credit (Art. 200 CGI) ───────────────────────────────────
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

        var cap = Math.Max(0m, taxableIncome) * DonationCapRatio;
        if (total > cap)
        {
            var ratio = cap / total;
            hardshipTotal *= ratio;
            standardTotal *= ratio;
        }

        var hardshipCredit = Math.Min(hardshipTotal, DonationHardshipThreshold) * DonationHardshipRate
                           + Math.Max(0m, hardshipTotal - DonationHardshipThreshold) * DonationStandardRate;
        return hardshipCredit + standardTotal * DonationStandardRate;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private static decimal GetRate(string? currency, Dictionary<string, decimal> rates) =>
        rates.TryGetValue(currency ?? "EUR", out var r) ? r : 1m;

    private static decimal GetPeriodMultiplier(string? period, int? monthsActive, decimal yearFraction = 1m) =>
        period == "MONTH" ? Math.Min(12, Math.Max(1, monthsActive ?? 12)) : yearFraction;

    private static decimal GetResidenceFraction(TaxProfile profile, string countryCode)
    {
        var cc   = countryCode.ToUpperInvariant();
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
