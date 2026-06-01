using DeclarationService.Application.Tax.Calculators;
using DeclarationService.Domain.Tax;
using Xunit;

namespace DeclarationService.Tests;

public class SpainCalculatorTests
{
        private readonly SpainCalculator _calc = new();

    private static readonly Dictionary<string, decimal> Rates = new()
    {
        ["EUR"] = 1m, ["PLN"] = 0.23m, ["USD"] = 0.92m,
        ["GBP"] = 1.17m, ["CZK"] = 0.04m, ["UAH"] = 0.022m, ["BGN"] = 0.51m
    };

    private static TaxProfile BaseProfile() => new()
    {
        TaxYear = 2024,
        ResidencePeriods = [new ResidencePeriod { Country = "ES", Start = "2024-01-01", End = "2024-12-31" }],
        Deductions = new TaxDeductions
        {
            Children = [], MortgageInterest = new MortgageInfo(), Education = new EducationInfo(),
            VoluntaryContributions = new VoluntaryContributionsInfo(), Donations = [],
            HomeRenovation = new HomeRenovationInfo(), Spouse = new SpouseDeductionInfo(),
            Dependents = new DependentsInfo(), Medical = new MedicalInfo(),
            Internet = new InternetInfo(), Pension = new PensionInfo()
        }
    };

    // 30,000 EUR employment, no community selected
    // empAllowance=2,000 + personal=5,550 в†’ pre-deduction=22,450
    // State tax: 19%Г—12,450=2,365.50 + 24%Г—7,750=1,860 + 30%Г—2,250=675 = 4,900.50
    [Fact]
    public void Employment30k_StateTaxOnly_NoCommunity()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 30_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal("ES", r.CountryCode);
        Assert.Equal(22_450m, r.TotalTaxableIncomeBGN); // regular taxable only
        Assert.InRange(r.EstimatedTaxBGN, 4_895m, 4_910m);

        // Breakdown should contain a regional/autonómica line with zero amount (no community selected)
        var regionalItem = r.Breakdown.FirstOrDefault(b => b.Label.Contains("autonómico"));
        Assert.NotNull(regionalItem);
        Assert.Equal(0m, regionalItem.Amount);
    }

    // Same income with Madrid (MAD) community
    // MAD brackets: 9%Г—12,450 + 9.5%Г—5,257 + 10%Г—4,743 (22,450 vs brackets)
    // 9%Г—12,450=1,120.5 + 9.5%Г—(17,707-12,450=5,257)=499.415 + 10%Г—(22,450-17,707=4,743)=474.3 = 2,094.215
    [Fact]
    public void Employment30k_Madrid_CombinedTax()
    {
        var p = BaseProfile();
        p.AutonomousCommunity = "MAD";
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 30_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        var stateTax = r.Breakdown.First(b => b.Label.Contains("tramo estatal")).Amount;
        var regionalTax = r.Breakdown.First(b => b.Label.Contains("autonómico")).Amount;

        Assert.InRange(stateTax, 4_895m, 4_910m);
        Assert.InRange(regionalTax, 2_080m, 2_110m);
        // Combined IRPF = state + regional
        Assert.InRange(r.EstimatedTaxBGN, 6_970m, 7_020m);
    }

    // CAT (CataluГ±a) is the highest-taxed community вЂ” should yield more than MAD
    [Fact]
    public void Cataluna_HigherThanMadrid_SameIncome()
    {
        var p1 = BaseProfile();
        p1.AutonomousCommunity = "MAD";
        p1.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 60_000m, Currency = "EUR", Period = "YEAR" }];

        var p2 = BaseProfile();
        p2.AutonomousCommunity = "CAT";
        p2.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 60_000m, Currency = "EUR", Period = "YEAR" }];

        var madResult = _calc.Calculate(p1, Rates);
        var catResult = _calc.Calculate(p2, Rates);

        Assert.True(catResult.EstimatedTaxBGN > madResult.EstimatedTaxBGN);
    }

    // Savings income (DIVIDEND) в†’ rentas del ahorro, NOT state brackets
    // 20,000 EUR dividend: 19%Г—6,000=1,140 + 21%Г—14,000=2,940 = 4,080
    [Fact]
    public void DividendIncome_SavingsBrackets()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "DIVIDEND", GrossAmount = 20_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.InRange(r.DividendTax, 4_075m, 4_085m);
        // No state progressive tax on dividend income
        var stateTaxItem = r.Breakdown.FirstOrDefault(b => b.Label.Contains("tramo estatal"));
        var stateTax = stateTaxItem?.Amount ?? 0m;
        Assert.Equal(0m, stateTax);
    }

    // Large savings income crosses multiple savings brackets
    // 300,000 EUR: 19%Г—6k + 21%Г—44k + 23%Г—150k + 27%Г—100k + 28%Г—0 = 1140+9240+34500+27000 = 71,880
    [Fact]
    public void LargeSavingsIncome_AllBrackets()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "DIVIDEND", GrossAmount = 300_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.InRange(r.DividendTax, 71_870m, 71_890m);
    }

    // Employment with no income в†’ zero tax
    [Fact]
    public void NoIncome_ZeroTax()
    {
        var p = BaseProfile();
        p.Incomes = [];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(0m, r.EstimatedTaxBGN);
    }

    // Disability в‰Ґ75% в†’ 9,000 EUR deduction
    [Fact]
    public void Disability75pct_9000Deduction()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 50_000m, Currency = "EUR", Period = "YEAR" }];
        p.Deductions.HasDisability = true;
        p.Deductions.DisabilityPercentage = 75;

        var pWithout = BaseProfile();
        pWithout.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 50_000m, Currency = "EUR", Period = "YEAR" }];
        var without = _calc.Calculate(pWithout, Rates);
        var r = _calc.Calculate(p, Rates);

        // Taxable income reduced by 9,000 в†’ lower tax
        Assert.True(r.EstimatedTaxBGN < without.EstimatedTaxBGN);
    }

    // Monthly income: 2,500 EUR/month Г— 12 = 30,000 EUR
    [Fact]
    public void MonthlyIncome_AnnualisedCorrectly()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 2_500m, Currency = "EUR", Period = "MONTH", MonthsActive = 12 }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(30_000m, r.TotalIncomeBGN);
    }

    // All 10 communities must produce a valid (non-zero) regional tax for income of 40,000 EUR
    [Theory]
    [InlineData("MAD")] [InlineData("CAT")] [InlineData("AND")] [InlineData("VAL")]
    [InlineData("GAL")] [InlineData("ARA")] [InlineData("AST")] [InlineData("CAN")]
    [InlineData("BAL")] [InlineData("MUR")]
    public void AllCommunities_ProduceNonZeroRegionalTax(string community)
    {
        var p = BaseProfile();
        p.AutonomousCommunity = community;
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 40_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        var regionalTax = r.Breakdown.First(b => b.Label.Contains("autonómico")).Amount;
        Assert.True(regionalTax > 0m, $"Community {community} should produce non-zero regional tax");
    }
}

