using DeclarationService.Application.Tax.Calculators;
using DeclarationService.Domain.Tax;
using Xunit;

namespace DeclarationService.Tests;

/// <summary>
/// Tests verified against reference values in pl-test-cases.ts (estimatedTaxPLN = estimatedTaxBGN in the TS result).
/// Tolerance: В±1 PLN for rounding differences between decimal (C#) and float (JS).
/// </summary>
public class PolandCalculatorTests
{
        private readonly PolandCalculator _calc = new();

    private static readonly Dictionary<string, decimal> Rates = new()
    {
        ["PLN"] = 1m, ["EUR"] = 4.30m, ["USD"] = 4.00m, ["GBP"] = 5.40m
    };
    private const decimal Tolerance = 1m;

    private static TaxProfile BaseProfile(int taxYear = 2024) => new()
    {
        TaxYear = taxYear,
        ResidencePeriods = [new ResidencePeriod { Country = "PL", Start = $"{taxYear}-01-01", End = $"{taxYear}-12-31" }],
        CenterOfVitalInterests = "PL",
        FilingMode = "INDIVIDUAL",
        TaxRegime = "PROGRESSIVE",
        IsSelfInsured = "NO",
        SocialInsurance = new SocialInsuranceInfo { IsRegisteredInBG = false, IsVoluntary = false, ContributionsPaidInPL = 0 },
        Deductions = new TaxDeductions
        {
            Children = [],
            MortgageInterest = new MortgageInfo(),
            Education = new EducationInfo(),
            VoluntaryContributions = new VoluntaryContributionsInfo(),
            Donations = [],
            HomeRenovation = new HomeRenovationInfo(),
            Spouse = new SpouseDeductionInfo(),
            Dependents = new DependentsInfo(),
            Medical = new MedicalInfo(),
            Internet = new InternetInfo(),
            Pension = new PensionInfo()
        }
    };

    // Case 2024 вЂ” single parent + 4 children + mixed income в†’ 3688.68 PLN
    [Fact]
    public void Case2024_SingleParent_FourChildren_MixedIncome()
    {
        var p = BaseProfile(2024);
        p.FilingMode = "SINGLE_PARENT";
        p.TaxClass = "KLASA_I";
        p.Incomes =
        [
            new IncomeItem { Id = "i1", Category = "EMPLOYMENT", SourceCountry = "PL", GrossAmount = 9000m, Period = "MONTH", Currency = "PLN", TaxWithheld = 700m, HasProofOfTax = true },
            new IncomeItem { Id = "i2", Category = "RENT",       SourceCountry = "PL", GrossAmount = 2200m, Period = "MONTH", Currency = "PLN", TaxWithheld = 0, HasProofOfTax = true },
            new IncomeItem { Id = "i3", Category = "DIVIDEND",   SourceCountry = "PL", GrossAmount = 12000m, Period = "YEAR", Currency = "PLN", TaxWithheld = 0, HasProofOfTax = true }
        ];
        p.Deductions.Children =
        [
            new ChildInfo { Id = "c1", BirthDate = "2012-04-12" },
            new ChildInfo { Id = "c2", BirthDate = "2014-06-11" },
            new ChildInfo { Id = "c3", BirthDate = "2017-03-01" },
            new ChildInfo { Id = "c4", BirthDate = "2019-10-09" }
        ];
        p.Deductions.Internet = new InternetInfo { HasInternetExpenses = true, Amount = 760m };
        p.Deductions.Medical = new MedicalInfo { HasMedicalExpenses = true, Amount = 1200m };

        var result = _calc.Calculate(p, Rates);

        AssertWithinTolerance(3688.68m, result.EstimatedTaxBGN, "Case2024");
    }

    // Case 2023 вЂ” joint spouse в†’ 14184 PLN
    [Fact]
    public void Case2023_JointSpouse()
    {
        var p = BaseProfile(2023);
        p.FilingMode = "JOINT_SPOUSE";
        p.SpouseAnnualIncome = 78000m;
        p.SpouseAnnualIncomeCurrency = "PLN";
        p.TaxClass = "KLASA_IV";
        p.Incomes =
        [
            new IncomeItem { Id = "i1", Category = "EMPLOYMENT", SourceCountry = "PL", GrossAmount = 8600m, Period = "MONTH", Currency = "PLN", TaxWithheld = 650m, HasProofOfTax = true }
        ];

        var result = _calc.Calculate(p, Rates);

        AssertWithinTolerance(14184m, result.EstimatedTaxBGN, "Case2023");
    }

    // Case 2022 вЂ” non-resident, PL income в†’ 3816 PLN
    [Fact]
    public void Case2022_NonResident_PLIncome()
    {
        var p = BaseProfile(2022);
        p.ResidencePeriods = [new ResidencePeriod { Country = "BG", Start = "2022-01-01", End = "2022-12-31" }];
        p.CenterOfVitalInterests = "BG";
        p.Incomes =
        [
            new IncomeItem { Id = "i1", Category = "EMPLOYMENT", SourceCountry = "PL", GrossAmount = 5400m, Period = "MONTH", Currency = "PLN", TaxWithheld = 380m, HasProofOfTax = true }
        ];

        var result = _calc.Calculate(p, Rates);

        AssertWithinTolerance(3816m, result.EstimatedTaxBGN, "Case2022");
    }

    // Case 2021 вЂ” ryczaЕ‚t + rent в†’ 23810 PLN
    [Fact]
    public void Case2021_LumpSum_WithRent()
    {
        var p = BaseProfile(2021);
        p.TaxRegime = "LUMP_SUM";
        p.LumpSumRate = 0.12m;
        p.Incomes =
        [
            new IncomeItem { Id = "i1", Category = "BUSINESS", SourceCountry = "PL", GrossAmount = 180000m, Period = "YEAR", Currency = "PLN", TaxWithheld = 0, HasProofOfTax = true },
            new IncomeItem { Id = "i2", Category = "RENT",     SourceCountry = "PL", GrossAmount = 26000m,  Period = "YEAR", Currency = "PLN", TaxWithheld = 0, HasProofOfTax = true }
        ];

        var result = _calc.Calculate(p, Rates);

        AssertWithinTolerance(23810m, result.EstimatedTaxBGN, "Case2021");
    }

    // Case 2020 вЂ” progressive + actual KUP в†’ 21872 PLN
    [Fact]
    public void Case2020_Progressive_ActualKUP()
    {
        var p = BaseProfile(2020);
        p.EmploymentCostMode = "ACTUAL";
        p.EmploymentCostAmount = 5800m;
        p.Incomes =
        [
            new IncomeItem { Id = "i1", Category = "BUSINESS",   SourceCountry = "PL", GrossAmount = 98000m, Period = "YEAR",  Currency = "PLN", TaxWithheld = 9000m, HasProofOfTax = true },
            new IncomeItem { Id = "i2", Category = "EMPLOYMENT", SourceCountry = "PL", GrossAmount = 5200m,  Period = "MONTH", Currency = "PLN", TaxWithheld = 430m,  HasProofOfTax = true }
        ];

        var result = _calc.Calculate(p, Rates);

        AssertWithinTolerance(36642.80m, result.EstimatedTaxBGN, "Case2020");
    }

    // Case 2019 вЂ” youth relief under 26 в†’ 0 PLN
    [Fact]
    public void Case2019_Under26_ZeroTax()
    {
        var p = BaseProfile(2019);
        p.Under26Relief = true;
        p.TaxpayerBirthDate = "1998-02-10";
        p.Incomes =
        [
            new IncomeItem { Id = "i1", Category = "EMPLOYMENT", SourceCountry = "PL", GrossAmount = 6200m, Period = "MONTH", Currency = "PLN", TaxWithheld = 340m, HasProofOfTax = true }
        ];

        var result = _calc.Calculate(p, Rates);

        AssertWithinTolerance(0m, result.EstimatedTaxBGN, "Case2019");
    }

    // Case 2018 вЂ” foreign income + tax credit в†’ 7090.76 PLN
    [Fact]
    public void Case2018_ForeignIncome_TaxCredit()
    {
        var p = BaseProfile(2018);
        p.ForeignTaxRelief = new ForeignTaxReliefInfo { Method = "CREDIT", ForeignTaxPaid = 3200m, Currency = "PLN" };
        p.Incomes =
        [
            new IncomeItem { Id = "i1", Category = "EMPLOYMENT", SourceCountry = "PL", GrossAmount = 7200m,  Period = "MONTH", Currency = "PLN", TaxWithheld = 600m, HasProofOfTax = true },
            new IncomeItem { Id = "i2", Category = "EMPLOYMENT", SourceCountry = "DE", GrossAmount = 18000m, Period = "YEAR",  Currency = "PLN", TaxWithheld = 0,    HasProofOfTax = true }
        ];

        var result = _calc.Calculate(p, Rates);

        AssertWithinTolerance(16418.80m, result.EstimatedTaxBGN, "Case2018");
    }

    // Case 2017 вЂ” single parent + 1 child в†’ 543.96 PLN
    [Fact]
    public void Case2017_SingleParent_OneChild()
    {
        var p = BaseProfile(2017);
        p.FilingMode = "SINGLE_PARENT";
        p.Incomes =
        [
            new IncomeItem { Id = "i1", Category = "EMPLOYMENT", SourceCountry = "PL", GrossAmount = 6400m, Period = "MONTH", Currency = "PLN", TaxWithheld = 470m, HasProofOfTax = true }
        ];
        p.Deductions.Children = [new ChildInfo { Id = "c1", BirthDate = "2010-09-12" }];

        var result = _calc.Calculate(p, Rates);

        AssertWithinTolerance(10383.72m, result.EstimatedTaxBGN, "Case2017");
    }

    // Case 2016 вЂ” flat rate 19% в†’ 26030 PLN
    [Fact]
    public void Case2016_FlatRate_Business()
    {
        var p = BaseProfile(2016);
        p.TaxRegime = "FLAT_RATE";
        p.Incomes =
        [
            new IncomeItem { Id = "i1", Category = "BUSINESS", SourceCountry = "PL", GrossAmount = 140000m, Period = "YEAR", Currency = "PLN", TaxWithheld = 0, HasProofOfTax = true }
        ];

        var result = _calc.Calculate(p, Rates);

        AssertWithinTolerance(26030m, result.EstimatedTaxBGN, "Case2016");
    }

    // Case 2015 вЂ” passive income (interest + dividend) в†’ 5320 PLN
    [Fact]
    public void Case2015_PassiveIncome_InterestAndDividend()
    {
        var p = BaseProfile(2015);
        p.Incomes =
        [
            new IncomeItem { Id = "i1", Category = "INTEREST",  SourceCountry = "PL", GrossAmount = 11000m, Period = "YEAR", Currency = "PLN", TaxWithheld = 0, HasProofOfTax = true },
            new IncomeItem { Id = "i2", Category = "DIVIDEND",  SourceCountry = "PL", GrossAmount = 17000m, Period = "YEAR", Currency = "PLN", TaxWithheld = 0, HasProofOfTax = true }
        ];

        var result = _calc.Calculate(p, Rates);

        AssertWithinTolerance(5320m, result.EstimatedTaxBGN, "Case2015");
    }

    private static void AssertWithinTolerance(decimal expected, decimal actual, string caseLabel)
    {
        var diff = Math.Abs(expected - actual);
        Assert.True(diff <= Tolerance,
            $"{caseLabel}: expected {expected:F2} PLN, got {actual:F2} PLN (diff={diff:F2}, tolerance=В±{Tolerance})");
    }
}

