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
        TaxYear = 2024,
        FilingMode = "INDIVIDUAL",
        ResidencePeriods = [new ResidencePeriod { Country = "FR", Start = "2024-01-01", End = "2024-12-31" }],
        Deductions = new TaxDeductions
        {
            Children = [], MortgageInterest = new MortgageInfo(), Education = new EducationInfo(),
            VoluntaryContributions = new VoluntaryContributionsInfo(), Donations = [],
            HomeRenovation = new HomeRenovationInfo(), Spouse = new SpouseDeductionInfo(),
            Dependents = new DependentsInfo(), Medical = new MedicalInfo(),
            Internet = new InternetInfo(), Pension = new PensionInfo()
        }
    };

    // Below first bracket (в‰¤11,497 EUR) в†’ zero tax
    [Fact]
    public void BelowFirstBracket_ZeroTax()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 8_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        // salary allowance = max(min(8000*0.1,14171),504) = max(800,504) = 800
        // taxable = 8,000 - 800 = 7,200 < 11,497 в†’ 0% bracket
        Assert.Equal("FR", r.CountryCode);
        Assert.Equal(0m, r.EstimatedTaxBGN);
    }

    // 40,000 EUR employment income
    // salary allowance = 4,000; taxable = 36,000; 1 part
    // 11% on (11,497-29,315)=17,818 в†’ 1,959.98; 30% on (29,315-36,000)=6,685 в†’ 2,005.50; total = 3,965.48
    [Fact]
    public void Employment40k_CorrectProgressiveTax()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 40_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(36_000m, r.TotalTaxableIncomeBGN);
        Assert.InRange(r.EstimatedTaxBGN, 3_960m, 3_975m);
    }

    // Family quotient: JOINT_SPOUSE + 2 children = 2 + (2 Г— 0.5) = 3 parts
    // 40,000 EUR; taxable = 36,000; income/part = 12,000
    // 12,000 < 11,497? No в†’ 11% on (12,000-11,497)=503 в†’ 55.33 Г— 3 parts = 166 EUR total
    [Fact]
    public void JointWithTwoChildren_FamilyQuotient()
    {
        var p = BaseProfile();
        p.FilingMode = "JOINT_SPOUSE";
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 40_000m, Currency = "EUR", Period = "YEAR" }];
        p.Deductions.Children = [
            new ChildInfo { Id = "c1", BirthDate = "2010-01-01" },
            new ChildInfo { Id = "c2", BirthDate = "2014-01-01" }
        ];

        var pSingle = BaseProfile();
        pSingle.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 40_000m, Currency = "EUR", Period = "YEAR" }];
        var single = _calc.Calculate(pSingle, Rates);
        var r = _calc.Calculate(p, Rates);

        // Family with 3 parts pays significantly less tax than single person
        Assert.True(r.EstimatedTaxBGN < single.EstimatedTaxBGN);
        // Tax should be ~166 EUR (3 parts Г— (55.33 per part))
        Assert.InRange(r.EstimatedTaxBGN, 150m, 200m);
    }

    // SINGLE_PARENT + 1 child = 1.5 + 0.5 = 2 parts
    [Fact]
    public void SingleParentOneChild_TwoParts()
    {
        var p = BaseProfile();
        p.FilingMode = "SINGLE_PARENT";
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 40_000m, Currency = "EUR", Period = "YEAR" }];
        p.Deductions.Children = [new ChildInfo { Id = "c1", BirthDate = "2015-01-01" }];

        var r = _calc.Calculate(p, Rates);

        var pSingle = BaseProfile();
        pSingle.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 40_000m, Currency = "EUR", Period = "YEAR" }];
        var single = _calc.Calculate(pSingle, Rates);
        Assert.True(r.EstimatedTaxBGN < single.EstimatedTaxBGN);
    }

    // PFU: investment income at 30% (Prélèvement Forfaitaire Unique, current rate)
    [Fact]
    public void DividendIncome_PFU31Point4Percent()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "DIVIDEND", GrossAmount = 20_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(20_000m * 0.30m, r.DividendTax);
        Assert.Equal(20_000m * 0.30m, r.EstimatedTaxBGN);
    }

    // Salary allowance: min 504, max 14,171
    [Fact]
    public void SalaryAllowance_MinApplied_LowIncome()
    {
        var p = BaseProfile();
        // 10% of 3,000 = 300 < 504 min в†’ apply 504
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 3_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        // taxable = 3,000 - 504 = 2,496 в†’ below 11,497 bracket в†’ 0 tax
        Assert.Equal(0m, r.EstimatedTaxBGN);
    }

    [Fact]
    public void SalaryAllowance_MaxApplied_HighIncome()
    {
        var p = BaseProfile();
        // 10% of 200,000 = 20,000 > 14,171 max в†’ apply 14,171
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 200_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(200_000m - 14_171m, r.TotalTaxableIncomeBGN);
    }

    // Disability: в‰Ґ80% в†’ max(20%Г—income, 5,400)
    [Fact]
    public void Disability80pct_ReducesTax()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 50_000m, Currency = "EUR", Period = "YEAR" }];
        p.Deductions.HasDisability = true;
        p.Deductions.DisabilityPercentage = 80;

        var pWithout = BaseProfile();
        pWithout.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 50_000m, Currency = "EUR", Period = "YEAR" }];
        var without = _calc.Calculate(pWithout, Rates);
        var r = _calc.Calculate(p, Rates);

        Assert.True(r.EstimatedTaxBGN < without.EstimatedTaxBGN);
    }
}

