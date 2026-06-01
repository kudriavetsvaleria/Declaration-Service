using DeclarationService.Application.Tax.Calculators;
using DeclarationService.Domain.Tax;
using Xunit;

namespace DeclarationService.Tests;

public class UkraineCalculatorTests
{
        private readonly UkraineCalculator _calc = new();

    private static readonly Dictionary<string, decimal> Rates = new()
    {
        ["UAH"] = 1m, ["EUR"] = 45.5m, ["USD"] = 41.7m,
        ["GBP"] = 52.9m, ["PLN"] = 10.7m, ["CZK"] = 1.8m
    };

    private static TaxProfile BaseProfile() => new()
    {
        TaxYear = 2025,
        ResidencePeriods = [new ResidencePeriod { Country = "UA", Start = "2025-01-01", End = "2025-12-31" }],
        Deductions = new TaxDeductions
        {
            Children = [], MortgageInterest = new MortgageInfo(), Education = new EducationInfo(),
            VoluntaryContributions = new VoluntaryContributionsInfo(), Donations = [],
            HomeRenovation = new HomeRenovationInfo(), Spouse = new SpouseDeductionInfo(),
            Dependents = new DependentsInfo(), Medical = new MedicalInfo(),
            Internet = new InternetInfo(), Pension = new PensionInfo()
        }
    };

    // Standard employment 100,000 UAH, 2025 (military 5%)
    // PIT = 100,000 Г— 18% = 18,000; military = 100,000 Г— 5% = 5,000; total = 23,000
    [Fact]
    public void Employment100k_PitPlusMilitary_2025()
    {
        var p = BaseProfile();
        p.TaxYear = 2025;
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 100_000m, Currency = "UAH", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal("UA", r.CountryCode);
        Assert.Equal(100_000m, r.TotalIncomeBGN);
        Assert.Equal(23_000m, r.EstimatedTaxBGN);
    }

    // Military levy before 2025 = 1.5%
    [Fact]
    public void Employment100k_MilitaryLevyBefore2025()
    {
        var p = BaseProfile();
        p.TaxYear = 2024;
        // Residence period must match TaxYear to get yearFraction = 1.0
        p.ResidencePeriods = [new ResidencePeriod { Country = "UA", Start = "2024-01-01", End = "2024-12-31" }];
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 100_000m, Currency = "UAH", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        // PIT = 100,000 × 18% = 18,000; military (2024) = 100,000 × 1.5% = 1,500; total = 19,500
        Assert.Equal(19_500m, r.EstimatedTaxBGN);
    }

    // Resident dividend (UA source) = 5%
    [Fact]
    public void ResidentDividend_5Percent()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "DIVIDEND", GrossAmount = 50_000m, Currency = "UAH", SourceCountry = "UA", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        // dividend 5% + military 5% = 10%
        Assert.Equal(50_000m * 0.05m, r.DividendTax);
        Assert.Equal(50_000m * 0.10m, r.EstimatedTaxBGN);
    }

    // Non-resident dividend (foreign source) = 9%
    [Fact]
    public void NonResidentDividend_9Percent()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "DIVIDEND", GrossAmount = 50_000m, Currency = "UAH", SourceCountry = "PL", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(50_000m * 0.09m, r.DividendTax);
    }

    // First property sale в†’ 0% (exempt)
    [Fact]
    public void FirstPropertySale_ZeroTax()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "PROPERTY_SALE", GrossAmount = 500_000m, Currency = "UAH", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(0m, r.PropertySaleTax);
        // Only military levy remains (0 PIT on sale + 5% military on 500k = 25,000)
        Assert.Equal(25_000m, r.EstimatedTaxBGN);
    }

    // Second property sale from UkraineAssets в†’ 5%
    [Fact]
    public void SecondPropertySale_5Percent()
    {
        var p = BaseProfile();
        p.UkraineAssets = new UkraineAssetsInfo
        {
            SoldAssetsDetails = [
                new SoldAssetDetail { SaleAmount = 200_000m, TaxPaidInUkraine = 0m },
                new SoldAssetDetail { SaleAmount = 100_000m, TaxPaidInUkraine = 0m }
            ]
        };

        var r = _calc.Calculate(p, Rates);

        // First: 0%; second: 100,000 Г— 5% = 5,000
        Assert.Equal(5_000m, r.PropertySaleTax);
    }

    // Interest income = 18%
    [Fact]
    public void InterestIncome_18Percent()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "INTEREST", GrossAmount = 30_000m, Currency = "UAH", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(30_000m * 0.18m, r.InterestTax);
    }

    // FOP Group 1: fixed monthly tax 800 + military 800 Г— 12
    [Fact]
    public void FopGroup1_FixedMonthlyTax()
    {
        var p = BaseProfile();
        p.EntrepreneurStatus = "FOP";
        p.FopGroup = "1";
        p.FopAnnualRevenue = 800_000m;
        p.FopUscActual = 0m; // override USC to 0 for clean test

        var r = _calc.Calculate(p, Rates);

        var singleTax = r.Breakdown.First(b => b.Label.Contains("єдиний") || b.Label.Contains("single tax")).Amount;
        var military = r.Breakdown.First(b => (b.Label.Contains("військовий") || b.Label.Contains("military")) && b.Section == "fop").Amount;

        Assert.Equal(800m * 12m, singleTax);    // 9,600
        Assert.Equal(800m * 12m, military);      // 9,600
    }

    // FOP Group 2: fixed monthly 1,600 + military 800
    [Fact]
    public void FopGroup2_FixedMonthlyTax()
    {
        var p = BaseProfile();
        p.EntrepreneurStatus = "FOP";
        p.FopGroup = "2";
        p.FopAnnualRevenue = 2_000_000m;
        p.FopUscActual = 0m;

        var r = _calc.Calculate(p, Rates);

        var singleTax = r.Breakdown.First(b => b.Label.Contains("єдиний") || b.Label.Contains("single tax")).Amount;
        Assert.Equal(1_600m * 12m, singleTax);  // 19,200
    }

    // FOP Group 3, no VAT: 5% of revenue + 1% military
    [Fact]
    public void FopGroup3_NoVat_5PercentSingleTax()
    {
        var p = BaseProfile();
        p.EntrepreneurStatus = "FOP";
        p.FopGroup = "3";
        p.FopVatRegistered = false;
        p.FopAnnualRevenue = 500_000m;
        p.FopUscActual = 0m;

        var r = _calc.Calculate(p, Rates);

        var singleTax = r.Breakdown.First(b => b.Label.Contains("єдиний") || b.Label.Contains("single tax")).Amount;
        var military = r.Breakdown.First(b => (b.Label.Contains("військовий") || b.Label.Contains("military")) && b.Section == "fop").Amount;

        Assert.Equal(500_000m * 0.05m, singleTax);   // 25,000
        Assert.Equal(500_000m * 0.01m, military);     // 5,000
    }

    // FOP Group 3 with VAT: 3% single tax
    [Fact]
    public void FopGroup3_WithVat_3PercentSingleTax()
    {
        var p = BaseProfile();
        p.EntrepreneurStatus = "FOP";
        p.FopGroup = "3";
        p.FopVatRegistered = true;
        p.FopAnnualRevenue = 500_000m;
        p.FopUscActual = 0m;

        var r = _calc.Calculate(p, Rates);

        var singleTax = r.Breakdown.First(b => b.Label.Contains("єдиний") || b.Label.Contains("single tax")).Amount;
        Assert.Equal(500_000m * 0.03m, singleTax);   // 15,000
    }

    // FOP General system: PIT 18% + military 5% on net income
    [Fact]
    public void FopGeneral_PitOnNetIncome()
    {
        var p = BaseProfile();
        p.EntrepreneurStatus = "FOP";
        p.FopGroup = "GENERAL";
        p.FopAnnualRevenue = 1_000_000m;
        p.FopAnnualExpenses = 400_000m;
        p.FopUscActual = 0m;

        var r = _calc.Calculate(p, Rates);

        var pit = r.Breakdown.First(b => b.Label.Contains("General system PIT")).Amount;
        // net = 1,000,000 - 400,000 = 600,000; PIT = 600,000 Г— 18% = 108,000
        Assert.Equal(108_000m, pit);
    }

    // Р„РЎР’ minimum for 2025: 1,760 Г— 12 = 21,120
    [Fact]
    public void FopUsc_MinimumApplied_2025()
    {
        var p = BaseProfile();
        p.TaxYear = 2025;
        p.EntrepreneurStatus = "FOP";
        p.FopGroup = "3";
        p.FopAnnualRevenue = 500_000m;
        // FopUscActual not set в†’ minimum applied

        var r = _calc.Calculate(p, Rates);

        var usc = r.Breakdown.First(b => b.Label.Contains("Unified Social")).Amount;
        Assert.Equal(1_760m * 12m, usc);  // 21,120
    }

    // EUR income converted to UAH (rate 45.5)
    [Fact]
    public void EurIncome_ConvertedToUah()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 10_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(10_000m * 45.5m, r.TotalIncomeBGN); // 455,000 UAH
    }

    // Foreign tax credit reduces PIT (capped at total PIT)
    [Fact]
    public void ForeignTaxCredit_ReducesPit()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 100_000m, Currency = "UAH", Period = "YEAR" }];
        p.ForeignTaxRelief = new ForeignTaxReliefInfo { Method = "CREDIT", ForeignTaxPaid = 10_000m, Currency = "UAH" };

        var r = _calc.Calculate(p, Rates);

        // PIT before credit = 18,000; credit = 10,000; net PIT = 8,000; total = 8,000 + 5,000 military = 13,000
        Assert.Equal(13_000m, r.EstimatedTaxBGN);
    }

    // Tax withheld creates overpayment
    [Fact]
    public void TaxWithheld_Overpayment()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 50_000m, Currency = "UAH", Period = "YEAR", TaxWithheld = 20_000m }];

        var r = _calc.Calculate(p, Rates);

        // estimated = 50,000 Г— 23% = 11,500; paid = 20,000 в†’ overpayment = 8,500
        Assert.True(r.Overpayment > 0m);
        Assert.Equal(0m, r.RemainingTaxBGN);
    }
}

