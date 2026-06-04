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
    // Мінімальна зарплата (UAH, станом на 01.01 відповідного року).
    // Source: Закон України «Про Державний бюджет» відповідного року.
    private static decimal GetFopMinWage(int taxYear) => taxYear switch
    {
        >= 2026 => 8_000m,  // попередня оцінка (уточнити після прийняття держбюджету)
        2025    => 8_000m,
        2024    => 7_100m,
        2023    => 6_700m,
        2022    => 6_500m,
        _       => 6_000m
    };

    private static decimal GetUscMonthly(int taxYear) =>
        Math.Round(GetFopMinWage(taxYear) * 0.22m); // 22% від мін. зарплати

    // FOP group 1: ліміт = 167 × мін. зарплата (ПКУ ст. 291.4 пп.1)
    private static decimal GetFop1RevenueLimit(int taxYear)    => 167m  * GetFopMinWage(taxYear);
    private static decimal GetFop1SingleTaxMonthly(int taxYear) => Math.Round(GetFopMinWage(taxYear) * 0.10m);
    private static decimal GetFop1MilitaryMonthly(int taxYear)  => taxYear >= 2025 ? Math.Round(GetFopMinWage(taxYear) * 0.10m) : 0m;

    // FOP group 2: ліміт = 834 × мін. зарплата (ПКУ ст. 291.4 пп.2)
    private static decimal GetFop2RevenueLimit(int taxYear)    => 834m  * GetFopMinWage(taxYear);
    private static decimal GetFop2SingleTaxMonthly(int taxYear) => Math.Round(GetFopMinWage(taxYear) * 0.20m);
    private static decimal GetFop2MilitaryMonthly(int taxYear)  => taxYear >= 2025 ? Math.Round(GetFopMinWage(taxYear) * 0.10m) : 0m;

    // FOP group 3: ліміт = 1167 × мін. зарплата (ПКУ ст. 291.4 пп.3)
    private static decimal GetFop3RevenueLimit(int taxYear)    => 1_167m * GetFopMinWage(taxYear);
    private const decimal Fop3SingleTaxRate    = 0.05m;
    private const decimal Fop3VatSingleTaxRate = 0.03m;
    private const decimal Fop3MilitaryRate     = 0.01m;

    // FOP general system (загальна система)
    private const decimal FopGeneralPitRate = 0.18m;
    // ВЗ для ФОП на загальній системі: введено Законом № 4015-IX від 10.10.2024.
    //   До 2024 р.: ФОП загальна система ВЗ НЕ сплачували
    //   2024 р.:    ВЗ 1.5% (з 01.08.2024; умовно пропорційно або повний рік за вибором)
    //   2025+ р.:   ВЗ 5%
    private static decimal GetFopGeneralMilitaryRate(int taxYear) => taxYear switch
    {
        >= 2025 => 0.05m,
        2024    => 0.015m,  // Введено з 01.08.2024; для річного розрахунку застосовуємо 1.5%
        _       => 0m
    };

    private static readonly HashSet<string> StandardCategories =
        new() { "EMPLOYMENT", "FREELANCE", "BUSINESS", "RENT", "ROYALTY", "PENSION", "OTHER" };

    public string CountryCode  => "UA";
    public string BaseCurrency => "UAH";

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
        decimal employmentBaseUAH = 0m; // ст. 166.4: база для пожертв/освіти/добровільних — тільки зарплата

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

            // ст. 166.4: для розрахунку бази пожертв/знижок — тільки зарплата
            if (income.Category == "EMPLOYMENT")
                employmentBaseUAH += amountUAH;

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

            // ЄСВ мінімум: 22% від мінімальної зарплати на 01.01 відповідного року.
            // Обов'язковий для ФОП починаючи з 2024 р. (після скасування воєнного звільнення).
            var uscMonthlyForYear = GetUscMonthly(profile.TaxYear);
            var uscMinimum = profile.TaxYear >= 2024 ? uscMonthlyForYear * 12m : 0m;
            var fopUscUAH = profile.FopUscActual.HasValue && profile.FopUscActual.Value >= 0m
                ? profile.FopUscActual.Value
                : uscMinimum;

            if (fopGroup == "1" || fopGroup == "2")
            {
                var singleTaxMonthly = fopGroup == "1"
                    ? GetFop1SingleTaxMonthly(profile.TaxYear)
                    : GetFop2SingleTaxMonthly(profile.TaxYear);
                var militaryMonthly = fopGroup == "1"
                    ? GetFop1MilitaryMonthly(profile.TaxYear)
                    : GetFop2MilitaryMonthly(profile.TaxYear);
                var revenueLimit = fopGroup == "1"
                    ? GetFop1RevenueLimit(profile.TaxYear)
                    : GetFop2RevenueLimit(profile.TaxYear);
                var minWage = GetFopMinWage(profile.TaxYear);

                fopTaxUAH     = singleTaxMonthly * 12m;
                fopMilitaryUAH = militaryMonthly * 12m;

                fopNote = $"Фіксоване оподаткування ФОП {fopGroup} групи ({profile.TaxYear} р., мін. зарплата {minWage:N0} UAH). " +
                          $"Ліміт доходу: {revenueLimit:N0} UAH.";

                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "fop", Label = $"ФОП {fopGroup} група — єдиний податок",
                    Amount = fopTaxUAH, Base = fopRevenueUAH, Currency = "UAH",
                    Note = $"Фіксований місячний платіж {singleTaxMonthly:F2} UAH × 12 місяців."
                });
                if (fopMilitaryUAH > 0)
                    breakdown.Add(new CalculationBreakdownItem
                    {
                        Section = "fop", Label = $"ФОП {fopGroup} група — військовий збір (з 01.01.2025)",
                        Amount = fopMilitaryUAH, Base = fopRevenueUAH, Currency = "UAH",
                        Note = $"Закон № 4015-IX від 10.10.2024. 10% від мін. зарплати × 12 = {fopMilitaryUAH:N0} UAH."
                    });
                else
                    breakdown.Add(new CalculationBreakdownItem
                    {
                        Section = "fop", Label = "Військовий збір ФОП — не нараховується",
                        Amount = 0m, Currency = "UAH",
                        Note = $"ФОП 1 і 2 груп сплачують ВЗ лише з 01.01.2025 (Закон № 4015-IX). Рік {profile.TaxYear} — не підпадає."
                    });
                if (fopRevenueUAH > revenueLimit)
                {
                    var nextGroup = fopGroup == "1" ? "2" : "3";
                    breakdown.Add(new CalculationBreakdownItem
                    {
                        Section = "fop",
                        Label   = $"⛔ Перевищено ліміт доходу для групи {fopGroup}",
                        Amount  = fopRevenueUAH - revenueLimit,
                        Currency = "UAH",
                        Note    = $"Ліміт групи {fopGroup}: {revenueLimit:N0} UAH/рік. " +
                                  $"Задекларовано: {fopRevenueUAH:N0} UAH. " +
                                  $"Згідно ПКУ ст. 293.8, ФОП зобов'язаний перейти до групи {nextGroup} або на загальну систему " +
                                  $"з 1-го числа наступного місяця після перевищення. " +
                                  $"Сума понад ліміт ({fopRevenueUAH - revenueLimit:N0} UAH) оподатковується за ставкою 15%."
                    });
                }
            }
            else if (fopGroup == "3")
            {
                var singleTaxRate = profile.FopVatRegistered ? Fop3VatSingleTaxRate : Fop3SingleTaxRate;
                fopTaxUAH = fopRevenueUAH * singleTaxRate;

                // Військовий збір 1% для ФОП групи 3: введено Законом № 4015-IX з 01.08.2024.
                // Для 2024 р. — пропорційно: 5 місяців із 12 (серпень–грудень).
                // Для 2023 р. і раніше — ВЗ не застосовується.
                decimal fop3MilitaryEffectiveRate;
                if (profile.TaxYear >= 2025)
                    fop3MilitaryEffectiveRate = Fop3MilitaryRate;          // 1% повний рік
                else if (profile.TaxYear == 2024)
                    fop3MilitaryEffectiveRate = Fop3MilitaryRate * (5m / 12m); // 5/12 (серп–груд)
                else
                    fop3MilitaryEffectiveRate = 0m;                        // До 2024 — не діє

                fopMilitaryUAH = fopRevenueUAH * fop3MilitaryEffectiveRate;
                fopNote = $"Group 3 at {singleTaxRate * 100:F0}% single tax{(profile.FopVatRegistered ? " with VAT" : " without VAT")}" +
                          (fop3MilitaryEffectiveRate > 0m ? $" and {fop3MilitaryEffectiveRate * 100:F2}% military levy." : " (no military levy before 2024).");

                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "fop", Label = "ФОП група 3 — єдиний податок",
                    Amount = fopTaxUAH, Rate = singleTaxRate, Base = fopRevenueUAH, Currency = "UAH"
                });
                if (fop3MilitaryEffectiveRate > 0m)
                    breakdown.Add(new CalculationBreakdownItem
                    {
                        Section = "fop", Label = profile.TaxYear == 2024
                            ? "ФОП група 3 — військовий збір 1% (пропорційно серп–груд 2024)"
                            : "ФОП група 3 — військовий збір 1%",
                        Amount = fopMilitaryUAH, Rate = fop3MilitaryEffectiveRate, Base = fopRevenueUAH, Currency = "UAH",
                        Note = profile.TaxYear == 2024
                            ? "Закон № 4015-IX від 10.10.2024: ВЗ введено з 01.08.2024. Пропорція: 5/12 від річного доходу."
                            : "Закон № 4015-IX від 10.10.2024."
                    });
                else
                    breakdown.Add(new CalculationBreakdownItem
                    {
                        Section = "fop", Label = "ФОП група 3 — військовий збір не нараховується",
                        Amount = 0m, Currency = "UAH",
                        Note = $"ВЗ 1% введено лише з 01.08.2024 (Закон № 4015-IX). Рік {profile.TaxYear} — не підпадає."
                    });
                var fop3Limit = GetFop3RevenueLimit(profile.TaxYear);
                if (fopRevenueUAH > fop3Limit)
                    breakdown.Add(new CalculationBreakdownItem
                    {
                        Section  = "fop",
                        Label    = "⛔ Перевищено ліміт доходу для групи 3",
                        Amount   = fopRevenueUAH - fop3Limit,
                        Currency = "UAH",
                        Note     = $"Ліміт групи 3 ({profile.TaxYear} р.): {fop3Limit:N0} UAH/рік " +
                                   $"(1167 × {GetFopMinWage(profile.TaxYear):N0} UAH мін. зарплати). " +
                                   $"Задекларовано: {fopRevenueUAH:N0} UAH. " +
                                   "Згідно ПКУ ст. 293.8, ФОП зобов'язаний перейти на загальну систему " +
                                   "з 1-го числа наступного місяця після перевищення. " +
                                   $"Сума понад ліміт ({fopRevenueUAH - fop3Limit:N0} UAH) оподатковується ПДФО 18% + ВЗ 5%."
                    });
            }
            else // GENERAL
            {
                var fopExpenses = Math.Max(0m, profile.FopAnnualExpenses ?? 0m);
                var taxableBase = Math.Max(0m, fopRevenueUAH - fopExpenses);
                var generalMilitaryRate = GetFopGeneralMilitaryRate(profile.TaxYear);
                fopTaxUAH      = taxableBase * FopGeneralPitRate;
                fopMilitaryUAH = taxableBase * generalMilitaryRate;
                fopNote = $"Загальна система: ПДФО 18% + ВЗ {generalMilitaryRate * 100:F1}% від чистого доходу.";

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
                if (generalMilitaryRate > 0m)
                    breakdown.Add(new CalculationBreakdownItem
                    {
                        Section = "fop", Label = profile.TaxYear == 2024
                            ? "Загальна система — військовий збір 1.5% (введено з 01.08.2024)"
                            : "Загальна система — військовий збір 5%",
                        Amount = fopMilitaryUAH, Base = taxableBase, Rate = generalMilitaryRate, Currency = "UAH",
                        Note = profile.TaxYear == 2024
                            ? "Закон № 4015-IX від 10.10.2024. До 2025 р. — 1.5%; з 2025 р. — 5%."
                            : "Закон № 4015-IX від 10.10.2024, чинний з 01.01.2025."
                    });
                else
                    breakdown.Add(new CalculationBreakdownItem
                    {
                        Section = "fop", Label = "Загальна система — військовий збір не нараховується",
                        Amount = 0m, Currency = "UAH",
                        Note = $"ФОП на загальній системі сплачують ВЗ лише з 01.08.2024. Рік {profile.TaxYear} — не підпадає."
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
                        ? $"Actual ЄСВ entered by user. Statutory minimum: {uscMonthlyForYear:N0} UAH/month × 12 = {uscMinimum:N0} UAH ({profile.TaxYear})."
                        : $"Statutory minimum: 22% of min wage ({GetFopMinWage(profile.TaxYear):N0} UAH, {profile.TaxYear}) = {uscMonthlyForYear:N0} UAH/month × 12 = {uscMinimum:N0} UAH."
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

        // ── Спадщина та подарунки (ст. 174 ПКУ) ─────────────────────────────
        var inheritancePitUAH      = 0m;
        var inheritanceMilitaryUAH = 0m;
        var inheritanceTaxPaidUAH  = 0m;
        if (profile.UkraineInheritance?.Items?.Count > 0)
        {
            foreach (var item in profile.UkraineInheritance.Items)
            {
                var amountUAH = item.Amount * GetRate(item.Currency, exchangeRates);
                var pitRate = item.RelationshipType switch
                {
                    "NON_RESIDENT"   => StandardPit,   // 18%
                    "OTHER_RESIDENT" => 0.05m,         // 5%
                    _                => 0m             // FIRST_DEGREE → 0%
                };
                var mlRate = item.RelationshipType == "FIRST_DEGREE" ? 0m : militaryRate;
                inheritancePitUAH      += amountUAH * pitRate;
                inheritanceMilitaryUAH += amountUAH * mlRate;
                inheritanceTaxPaidUAH  += Math.Max(0m, item.TaxAlreadyPaid) * GetRate(item.Currency, exchangeRates);
            }

            if (inheritancePitUAH + inheritanceMilitaryUAH > 0m)
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "tax",
                    Label   = "Податок на спадщину/подарунки (ст. 174 ПКУ)",
                    Amount  = inheritancePitUAH + inheritanceMilitaryUAH,
                    Currency = "UAH",
                    Note = $"ПДФО: {inheritancePitUAH:F2} грн + ВЗ: {inheritanceMilitaryUAH:F2} грн."
                });
            if (inheritanceTaxPaidUAH > 0m)
            {
                taxPaidUAH += inheritanceTaxPaidUAH;
                breakdown.Add(new CalculationBreakdownItem
                {
                    Section = "payment",
                    Label   = "Сплачено нотаріусом (утримано при оформленні спадщини)",
                    Amount  = inheritanceTaxPaidUAH,
                    Currency = "UAH"
                });
            }
        }

        var deductions    = CalculateDeductions(profile, standardBaseUAH, employmentBaseUAH);
        var appliedDeduction = Math.Min(standardBaseUAH, deductions.Total);
        var taxableStandardUAH = Math.Max(0m, standardBaseUAH - appliedDeduction);

        var standardPitUAH = taxableStandardUAH * StandardPit;
        var totalPitUAH    = standardPitUAH + dividendTaxUAH + interestTaxUAH + propertySaleTaxUAH + inheritancePitUAH;

        var militaryTaxBase = taxableStandardUAH + dividendBaseUAH + interestBaseUAH + propertySaleBaseUAH;
        var militaryLevyUAH = militaryTaxBase * militaryRate + inheritanceMilitaryUAH;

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
        CalculateDeductions(TaxProfile profile, decimal taxableIncome, decimal employmentIncomeUAH = 0m)
    {
        // ст. 166.3.2 ПКУ: ліміт 4% — база ТІЛЬКИ зарплатний дохід (ст. 166.4 ПКУ)
        var donationsBase = Math.Max(0m, employmentIncomeUAH > 0 ? employmentIncomeUAH : taxableIncome);
        var donations = Math.Min(
            profile.Deductions.Donations.Sum(d => Math.Max(0m, d.Amount)),
            donationsBase * DonationCapRatio);

        var education = profile.Deductions.Education.Expenses
            .Sum(e => Math.Max(0m, e.Amount));
        // ст. 166.3.3 ПКУ: ліміт — тільки зарплатна база
        var educationBase = Math.Max(0m, employmentIncomeUAH > 0 ? employmentIncomeUAH : taxableIncome);
        education = Math.Min(education, educationBase);

        // ст. 166.3.5 ПКУ: cap = 1.4 × прожитковий мінімум per month per insurance contract.
        // Living wage: 3,028 UAH (2024); 3,226 UAH (2025+).
        var livingWage     = profile.TaxYear >= 2025 ? 3_226m : 3_028m;
        var voluntaryAnnualCap = livingWage * 1.4m * 12m;
        var voluntary = Math.Min(
            Math.Max(0m, profile.Deductions.VoluntaryContributions.Pension)
          + Math.Max(0m, profile.Deductions.VoluntaryContributions.Health),
            voluntaryAnnualCap);

        var disability = 0m;
        if (profile.Deductions.HasDisability && (profile.Deductions.DisabilityPercentage ?? 0) >= 50)
            disability = DisabilityDeduction;

        // ст. 166.3.1 ПКУ: відсотки за іпотечним кредитом на основне місце проживання.
        var mortgage = 0m;
        if (profile.Deductions.MortgageInterest.HasMortgage &&
            profile.Deductions.MortgageInterest.PropertyType == "PRIMARY" &&
            profile.Deductions.MortgageInterest.InterestPaid > 0)
        {
            mortgage = Math.Max(0m, profile.Deductions.MortgageInterest.InterestPaid);
        }

        var total = donations + education + voluntary + disability + mortgage;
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
