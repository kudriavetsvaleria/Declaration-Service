using DeclarationService.Application.Tax.Calculators;
using DeclarationService.Domain.Tax;
using Xunit;

namespace DeclarationService.Tests;

public class FranceCalculatorTests
{
    private readonly FranceCalculator _calc = new();

    private static readonly Dictionary<string, decimal> Rates = new()
    {
        ["EUR"] = 1m, ["PLN"] = 0.23m, ["USD"] = 0.92m,
        ["GBP"] = 1.17m, ["CZK"] = 0.04m, ["UAH"] = 0.022m, ["BGN"] = 0.51m
    };

    private static TaxProfile BaseProfile() => new()
    {
        TaxYear    = 2024,
        FilingMode = "INDIVIDUAL",
        ResidencePeriods = [new ResidencePeriod { Country = "FR", Start = "2024-01-01", End = "2024-12-31" }],
        Deductions = new TaxDeductions
        {
            Children              = [],
            MortgageInterest      = new MortgageInfo(),
            Education             = new EducationInfo(),
            VoluntaryContributions = new VoluntaryContributionsInfo(),
            Donations             = [],
            HomeRenovation        = new HomeRenovationInfo(),
            Spouse                = new SpouseDeductionInfo(),
            Dependents            = new DependentsInfo(),
            Medical               = new MedicalInfo(),
            Internet              = new InternetInfo(),
            Pension               = new PensionInfo()
        }
    };

    // ── Existing tests (name fixed for #10) ───────────────────────────────────

    [Fact]
    public void BelowFirstBracket_ZeroTax()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 8_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        // salary allowance = max(min(8000*0.1,14171),504) = 800; taxable = 7,200 < 11,497 → 0%
        Assert.Equal("FR", r.CountryCode);
        Assert.Equal(0m, r.EstimatedTaxBGN);
    }

    [Fact]
    public void Employment40k_CorrectProgressiveTax()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 40_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(36_000m, r.TotalTaxableIncomeBGN);
        Assert.InRange(r.EstimatedTaxBGN, 3_960m, 3_975m);
    }

    [Fact]
    public void JointWithTwoChildren_FamilyQuotient()
    {
        var p = BaseProfile();
        p.FilingMode = "JOINT_SPOUSE";
        p.Incomes    = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 40_000m, Currency = "EUR", Period = "YEAR" }];
        p.Deductions.Children = [
            new ChildInfo { Id = "c1", BirthDate = "2010-01-01" },
            new ChildInfo { Id = "c2", BirthDate = "2014-01-01" }
        ];

        var pSingle = BaseProfile();
        pSingle.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 40_000m, Currency = "EUR", Period = "YEAR" }];
        var single = _calc.Calculate(pSingle, Rates);
        var r = _calc.Calculate(p, Rates);

        Assert.True(r.EstimatedTaxBGN < single.EstimatedTaxBGN);
        Assert.InRange(r.EstimatedTaxBGN, 150m, 200m);
    }

    [Fact]
    public void SingleParentOneChild_TwoParts()
    {
        var p = BaseProfile();
        p.FilingMode = "SINGLE_PARENT";
        p.Incomes    = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 40_000m, Currency = "EUR", Period = "YEAR" }];
        p.Deductions.Children = [new ChildInfo { Id = "c1", BirthDate = "2015-01-01" }];

        var pSingle = BaseProfile();
        pSingle.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 40_000m, Currency = "EUR", Period = "YEAR" }];
        var single = _calc.Calculate(pSingle, Rates);
        var r = _calc.Calculate(p, Rates);

        Assert.True(r.EstimatedTaxBGN < single.EstimatedTaxBGN);
    }

    // Fixed name: was DividendIncome_PFU31Point4Percent but checked 30% (2024 rate = 30%)
    [Fact]
    public void DividendIncome_PFU30Percent_For2024()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "DIVIDEND", GrossAmount = 20_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(20_000m * 0.30m, r.DividendTax);
        Assert.Equal(20_000m * 0.30m, r.EstimatedTaxBGN);
    }

    [Fact]
    public void SalaryAllowance_MinApplied_LowIncome()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 3_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        // 10% of 3,000 = 300 < 504 min → apply 504; taxable = 2,496 < 11,497 → 0 tax
        Assert.Equal(0m, r.EstimatedTaxBGN);
    }

    [Fact]
    public void SalaryAllowance_MaxApplied_HighIncome()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 200_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(200_000m - 14_171m, r.TotalTaxableIncomeBGN);
    }

    [Fact]
    public void Disability80pct_ReducesTax()
    {
        var p = BaseProfile();
        p.Incomes                       = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 50_000m, Currency = "EUR", Period = "YEAR" }];
        p.Deductions.HasDisability      = true;
        p.Deductions.DisabilityPercentage = 80;

        var pWithout = BaseProfile();
        pWithout.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 50_000m, Currency = "EUR", Period = "YEAR" }];
        var without = _calc.Calculate(pWithout, Rates);
        var r = _calc.Calculate(p, Rates);

        Assert.True(r.EstimatedTaxBGN < without.EstimatedTaxBGN);
    }

    // ── New tests ─────────────────────────────────────────────────────────────

    // PROPERTY_SALE: must use 19% IR + 17.2% PS regime, NOT PFU 30%
    [Fact]
    public void PropertySale_5YearsHeld_NoAbatement_CorrectRate()
    {
        var p = BaseProfile();
        // Net gain = 100,000 − 60,000 = 40,000 EUR; 5 years → 0% abatement
        // IR = 40,000 × 19% = 7,600; PS = 40,000 × 17.2% = 6,880; total = 14,480
        p.Incomes = [new IncomeItem
        {
            Category             = "PROPERTY_SALE",
            GrossAmount          = 100_000m,
            Currency             = "EUR",
            Period               = "YEAR",
            PropertyPurchasePrice = 60_000m,
            PropertyHoldingYears = 5
        }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(14_480m, r.PropertySaleTax);
        Assert.Equal(14_480m, r.EstimatedTaxBGN);
        // Must NOT equal PFU 30%
        Assert.NotEqual(40_000m * 0.30m, r.EstimatedTaxBGN);
    }

    // After 22 years IR is fully exempt; PS still applies (partial abatement)
    [Fact]
    public void PropertySale_22YearsHeld_IrExempt_PsPartial()
    {
        var p = BaseProfile();
        // Net gain = 50,000 EUR; 22 years → IR 100% exempt, PS abatement = 28%
        // IR = 0; PS base = 50,000 × 72% = 36,000; PS = 36,000 × 17.2% = 6,192
        p.Incomes = [new IncomeItem
        {
            Category             = "PROPERTY_SALE",
            GrossAmount          = 100_000m,
            Currency             = "EUR",
            Period               = "YEAR",
            PropertyPurchasePrice = 50_000m,
            PropertyHoldingYears = 22
        }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(0m, r.DividendTax); // not PFU
        Assert.InRange(r.PropertySaleTax, 6_150m, 6_220m); // ~6,192 EUR PS only
    }

    // After 30 years both IR and PS are fully exempt
    [Fact]
    public void PropertySale_30YearsHeld_FullyExempt()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem
        {
            Category             = "PROPERTY_SALE",
            GrossAmount          = 200_000m,
            Currency             = "EUR",
            Period               = "YEAR",
            PropertyPurchasePrice = 80_000m,
            PropertyHoldingYears = 30
        }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(0m, r.PropertySaleTax);
        Assert.Equal(0m, r.EstimatedTaxBGN);
    }

    // RENT: prélèvements sociaux 17.2% must be applied on net rental income
    [Fact]
    public void RentIncome_MicroFoncier_PS172Applied()
    {
        var p = BaseProfile();
        // 8,000 EUR rent < 15,000 → micro-foncier; abatement 30% → taxable 5,600
        // PS = 5,600 × 17.2% = 963.2; IR = progressive on 5,600 < 11,497 → 0
        // Total = 963.2 EUR
        p.Incomes = [new IncomeItem { Category = "RENT", GrossAmount = 8_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.InRange(r.RentTax, 960m, 967m); // PS on net rent
        Assert.InRange(r.EstimatedTaxBGN, 960m, 967m);
    }

    // RENT above micro-foncier threshold: régime réel, full PS on gross net income
    [Fact]
    public void RentIncome_AboveMicroFoncier_NoAbatement()
    {
        var p = BaseProfile();
        // 20,000 EUR rent > 15,000 → régime réel, no abatement
        // PS = 20,000 × 17.2% = 3,440 + progressive IR
        p.Incomes = [new IncomeItem { Category = "RENT", GrossAmount = 20_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.InRange(r.RentTax, 3_430m, 3_450m); // PS on full 20,000 EUR
        Assert.Equal("MEDIUM", r.CalculationConfidence.Level); // warning about régime réel
    }

    // CEHR: individual > 250,000 EUR
    [Fact]
    public void HighIncome_Cehr3Percent_Applied()
    {
        var p = BaseProfile();
        // 300,000 EUR → taxable ≈ 285,829 (after 14,171 abatement)
        // CEHR: (285,829 − 250,000) × 3% ≈ 1,075
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 300_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        var cehrBreakdown = r.Breakdown.FirstOrDefault(b => b.Label.Contains("CEHR"));
        Assert.NotNull(cehrBreakdown);
        Assert.True(cehrBreakdown.Amount > 0m);
        Assert.True(r.EstimatedTaxBGN > 300_000m * 0.35m); // ~35% effective rate at this level + CEHR
    }

    // CEHR: income ≤ 250,000 EUR → no CEHR
    [Fact]
    public void Income200k_NoCehr()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 200_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        var cehrBreakdown = r.Breakdown.FirstOrDefault(b => b.Label.Contains("CEHR"));
        Assert.Null(cehrBreakdown);
    }

    // Garde d'enfants crédit: child under 6
    [Fact]
    public void GardeEnfants_ChildUnder6_CreditApplied()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 40_000m, Currency = "EUR", Period = "YEAR" }];
        p.Deductions.Children = [new ChildInfo { Id = "c1", BirthDate = "2021-06-01" }]; // age 3 in 2024
        p.FrChildCareExpenses = 5_000m; // 50% of 5,000 = 2,500, capped at 3,500 per child → credit = 2,500

        var pWithout = BaseProfile();
        pWithout.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 40_000m, Currency = "EUR", Period = "YEAR" }];
        var without = _calc.Calculate(pWithout, Rates);
        var r = _calc.Calculate(p, Rates);

        var gardeItem = r.Breakdown.FirstOrDefault(b => b.Label.Contains("garde") || b.Label.Contains("quater B"));
        Assert.NotNull(gardeItem);
        Assert.Equal(2_500m, gardeItem.Amount); // 50% × 5,000
        Assert.True(r.EstimatedTaxBGN < without.EstimatedTaxBGN);
    }

    // Emploi à domicile crédit
    [Fact]
    public void EmploiDomicile_CreditApplied()
    {
        var p = BaseProfile();
        p.Incomes             = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 60_000m, Currency = "EUR", Period = "YEAR" }];
        p.FrHomeServiceExpenses = 8_000m; // 50% of 8,000 = 4,000 EUR credit

        var r = _calc.Calculate(p, Rates);

        var emploiItem = r.Breakdown.FirstOrDefault(b => b.Label.Contains("domicile") || b.Label.Contains("sexdecies"));
        Assert.NotNull(emploiItem);
        Assert.Equal(4_000m, emploiItem.Amount);
    }

    // Emploi à domicile: expenses capped at 12,000
    [Fact]
    public void EmploiDomicile_ExpensesCappedAt12000()
    {
        var p = BaseProfile();
        p.Incomes             = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 100_000m, Currency = "EUR", Period = "YEAR" }];
        p.FrHomeServiceExpenses = 20_000m; // capped at 12,000 → credit = 6,000

        var r = _calc.Calculate(p, Rates);

        var emploiItem = r.Breakdown.FirstOrDefault(b => b.Label.Contains("domicile") || b.Label.Contains("sexdecies"));
        Assert.NotNull(emploiItem);
        Assert.Equal(6_000m, emploiItem.Amount); // 50% × 12,000 cap
    }

    // Confidence: high income with foreign source → MEDIUM or LOW
    [Fact]
    public void ForeignSourceIncome_ConfidenceLowered()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 30_000m, Currency = "EUR", Period = "YEAR", SourceCountry = "UA" }];

        var r = _calc.Calculate(p, Rates);

        Assert.NotEqual("HIGH", r.CalculationConfidence.Level);
        Assert.True(r.CalculationConfidence.Warnings.Count > 0);
    }
}
