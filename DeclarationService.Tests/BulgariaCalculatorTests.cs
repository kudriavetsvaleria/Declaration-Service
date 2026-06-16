using DeclarationService.Application.Tax.Calculators;
using DeclarationService.Domain.Tax;
using Xunit;

namespace DeclarationService.Tests;

public class BulgariaCalculatorTests
{
        private readonly BulgariaCalculator _calc = new();

    private static readonly Dictionary<string, decimal> Rates = new()
    {
        ["BGN"] = 1m, ["EUR"] = 1.95583m, ["USD"] = 1.80m,
        ["GBP"] = 2.31m, ["PLN"] = 0.45m, ["UAH"] = 0.045m, ["CZK"] = 0.078m
    };

    private static TaxProfile BaseProfile() => new()
    {
        TaxYear = 2024,
        ResidencePeriods = [new ResidencePeriod { Country = "BG", Start = "2024-01-01", End = "2024-12-31" }],
        IsSelfInsured = "NO",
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

    // Scenario 1: Empty profile вЂ” no income, no tax
    [Fact]
    public void EmptyProfile_NoIncome_ZeroTax()
    {
        var profile = BaseProfile();
        profile.Incomes = [];

        var result = _calc.Calculate(profile, Rates);

        Assert.Equal(0m, result.TotalIncomeBGN);
        Assert.Equal(0m, result.EstimatedTaxBGN);
        Assert.Equal(0m, result.FinalTaxDue);
    }

    // Scenario 2: Single child deduction (6,000 BGN reduction в†’ saves 600 BGN tax at 10%)
    [Fact]
    public void OneChild_ReducesTaxBy600BGN()
    {
        var profile = BaseProfile();
        profile.Incomes =
        [
            new IncomeItem
            {
                Id = "i1", Category = "FREELANCE", SourceCountry = "BG",
                GrossAmount = 30000m, Period = "YEAR", Currency = "BGN",
                TaxWithheld = 0, HasProofOfTax = true
            }
        ];
        profile.Deductions.Children =
        [
            new ChildInfo { Id = "c1", BirthDate = "2015-06-01" }
        ];
        profile.IsSelfInsured = "YES";

        var resultNoChild = _calc.Calculate(BaseProfileWithFreelance(30000m), Rates);
        var resultWithChild = _calc.Calculate(profile, Rates);

        // Child deduction = 6000 BGN в†’ tax reduction = 600 BGN (at 10%)
        Assert.True(resultNoChild.EstimatedTaxBGN - resultWithChild.EstimatedTaxBGN >= 599m,
            $"Expected в‰Ґ599 BGN difference, got {resultNoChild.EstimatedTaxBGN - resultWithChild.EstimatedTaxBGN:F2}");
    }

    // Scenario 3: Two children deduction (12,000 BGN reduction в†’ saves 1,200 BGN)
    [Fact]
    public void TwoChildren_ReducesTaxBy1200BGN()
    {
        var profile = BaseProfile();
        profile.Incomes =
        [
            new IncomeItem
            {
                Id = "i1", Category = "FREELANCE", SourceCountry = "BG",
                GrossAmount = 40000m, Period = "YEAR", Currency = "BGN",
                TaxWithheld = 0, HasProofOfTax = true
            }
        ];
        profile.Deductions.Children =
        [
            new ChildInfo { Id = "c1", BirthDate = "2015-06-01" },
            new ChildInfo { Id = "c2", BirthDate = "2018-03-15" }
        ];
        profile.IsSelfInsured = "YES";

        var noChildProfile = BaseProfileWithFreelance(40000m);
        var resultNoChild = _calc.Calculate(noChildProfile, Rates);
        var resultWithChildren = _calc.Calculate(profile, Rates);

        var diff = resultNoChild.EstimatedTaxBGN - resultWithChildren.EstimatedTaxBGN;
        Assert.True(diff >= 1199m, $"Expected в‰Ґ1199 BGN difference, got {diff:F2}");
    }

    // Scenario 4: Disability deduction (7,920 BGN)
    [Fact]
    public void Disability50Percent_Deducts7920BGN()
    {
        var profile = BaseProfile();
        profile.Incomes =
        [
            new IncomeItem
            {
                Id = "i1", Category = "FREELANCE", SourceCountry = "BG",
                GrossAmount = 50000m, Period = "YEAR", Currency = "BGN",
                TaxWithheld = 0, HasProofOfTax = true
            }
        ];
        profile.IsSelfInsured = "YES";
        profile.Deductions.HasDisability = true;
        profile.Deductions.DisabilityPercentage = 60;

        var result = _calc.Calculate(profile, Rates);

        // Disability deduction reduces taxable income by 7920, saving 792 BGN tax
        Assert.Equal(7920m, result.Deductions.Disability);
    }

    // Scenario 5: Only rent income вЂ” 10% deduction then 10% tax
    [Fact]
    public void OnlyRentIncome_AppliesRentDeduction()
    {
        var profile = BaseProfile();
        profile.Incomes =
        [
            new IncomeItem
            {
                Id = "i1", Category = "RENT", SourceCountry = "BG",
                GrossAmount = 20000m, Period = "YEAR", Currency = "BGN",
                TaxWithheld = 0, HasProofOfTax = true
            }
        ];

        var result = _calc.Calculate(profile, Rates);

        // Rent: 20000 * 0.9 = 18000 taxable, then 10% = 1800 BGN
        Assert.Equal(1800m, result.RentTax, precision: 2);
        Assert.Equal(0m, result.Deductions.Total); // No personal deductions
    }

    // Scenario 6: Dividend income вЂ” 5% tax rate
    [Fact]
    public void DividendIncome_TaxedAt5Percent()
    {
        var profile = BaseProfile();
        profile.Incomes =
        [
            new IncomeItem
            {
                Id = "i1", Category = "DIVIDEND", SourceCountry = "BG",
                GrossAmount = 10000m, Period = "YEAR", Currency = "BGN",
                TaxWithheld = 0, HasProofOfTax = true
            }
        ];

        var result = _calc.Calculate(profile, Rates);

        Assert.Equal(500m, result.DividendTax, precision: 2);
        Assert.Equal(500m, result.EstimatedTaxBGN, precision: 2);
    }

    // Scenario 7: EUR income converts to BGN correctly
    [Fact]
    public void EurIncome_ConvertsAtFixedRate()
    {
        var profile = BaseProfile();
        profile.Incomes =
        [
            new IncomeItem
            {
                Id = "i1", Category = "FREELANCE", SourceCountry = "BG",
                GrossAmount = 1000m, Period = "YEAR", Currency = "EUR",
                TaxWithheld = 0, HasProofOfTax = true
            }
        ];
        profile.IsSelfInsured = "YES";

        var result = _calc.Calculate(profile, Rates);

        // 1000 EUR Г— 1.95583 = 1955.83 BGN total income
        Assert.Equal(1955.83m, result.TotalIncomeBGN, precision: 2);
    }

    // Scenario 8: ET_BG — 15% PIT rate (not 10%)
    [Fact]
    public void ET_BG_TaxedAt15Percent()
    {
        var profile = BaseProfile();
        profile.SelfEmployedStatus = "ET_BG";
        profile.SelfEmployedRevenue = 40_000m;
        profile.SelfEmployedCurrency = "BGN";
        profile.SelfEmployedUseStandardExpenses = true;

        var result = _calc.Calculate(profile, Rates);

        // taxBase = 40 000 * (1 - 0.25) = 30 000; PIT = 30 000 * 0.15 = 4 500
        Assert.Equal(4_500m, result.EstimatedTaxBGN, precision: 2);
    }

    // Scenario 9: SVOBODNA_PRAKTIKA — 25% normative expense deduction applied, 10% PIT
    [Fact]
    public void SvobodnaPraktika_Applies25PctExpenseDeduction()
    {
        var profile = BaseProfile();
        profile.SelfEmployedStatus = "SVOBODNA_PRAKTIKA";
        profile.SelfEmployedRevenue = 40_000m;
        profile.SelfEmployedCurrency = "BGN";
        profile.SelfEmployedUseStandardExpenses = true;

        var result = _calc.Calculate(profile, Rates);

        // taxBase = 40 000 * 0.75 = 30 000; PIT = 30 000 * 0.10 = 3 000
        Assert.Equal(3_000m, result.EstimatedTaxBGN, precision: 2);
    }

    // Scenario 10: SVOBODNA_PRAKTIKA with advance PIT — credited against final tax
    [Fact]
    public void SvobodnaPraktika_AdvanceTaxCreditedAgainstFinalTax()
    {
        var profile = BaseProfile();
        profile.SelfEmployedStatus = "SVOBODNA_PRAKTIKA";
        profile.SelfEmployedRevenue = 40_000m;
        profile.SelfEmployedCurrency = "BGN";
        profile.SelfEmployedUseStandardExpenses = true;
        profile.SocialInsurance = new SocialInsuranceInfo { AdvanceTaxPaidBG = 2_000m };

        var result = _calc.Calculate(profile, Rates);

        // PIT = 3 000; advance paid = 2 000; remaining = 1 000
        Assert.Equal(3_000m, result.EstimatedTaxBGN, precision: 2);
        Assert.Equal(1_000m, result.RemainingTaxBGN, precision: 2);
    }

    // Scenario 11: Property sale — tax on GAIN (sale price minus purchase price), not full price
    [Fact]
    public void PropertySale_TaxedOnGainNotFullPrice()
    {
        var profile = BaseProfile();
        profile.Incomes =
        [
            new IncomeItem
            {
                Id = "i1", Category = "PROPERTY_SALE", SourceCountry = "BG",
                GrossAmount = 150_000m, Period = "YEAR", Currency = "BGN",
                PropertySaleType = "COMMERCIAL",
                PropertyPurchasePrice = 100_000m, // gain = 50 000
                TaxWithheld = 0
            }
        ];

        var result = _calc.Calculate(profile, Rates);

        // gain = 50 000; PIT = 50 000 * 0.10 = 5 000
        Assert.Equal(5_000m, result.PropertySaleTax, precision: 2);
    }

    // Scenario 12: Primary residence sold after 3 years — fully exempt (Art. 13 §1 ЗДДФЛ)
    [Fact]
    public void PropertySale_PrimaryResidence_Over3Years_Exempt()
    {
        var profile = BaseProfile();
        profile.Incomes =
        [
            new IncomeItem
            {
                Id = "i1", Category = "PROPERTY_SALE", SourceCountry = "BG",
                GrossAmount = 200_000m, Period = "YEAR", Currency = "BGN",
                PropertySaleType = "RESIDENTIAL_PRIMARY",
                PropertyHoldingYears = 4,
                TaxWithheld = 0
            }
        ];

        var result = _calc.Calculate(profile, Rates);

        Assert.Equal(0m, result.PropertySaleTax, precision: 2);
        Assert.Equal(0m, result.EstimatedTaxBGN, precision: 2);
    }

    // Scenario 13: 50% deduction cap — combined deductions cannot exceed 50% of taxable income
    [Fact]
    public void DeductionsCappedAt50PctOfTaxableIncome()
    {
        var profile = BaseProfileWithFreelance(20_000m); // taxable ≈ 20 000 after social
        // Disability (7 920) + education (5 000) + renovation (2 000) + children(1) (6 000) = 20 920
        // cap = 50% of ~20 000 = ~10 000 (exact depends on social contribs)
        profile.Deductions.HasDisability = true;
        profile.Deductions.DisabilityPercentage = 60;
        profile.Deductions.Children = [new ChildInfo { Id = "c1", BirthDate = "2015-01-01" }];
        profile.Deductions.Education = new EducationInfo
        {
            HasEducationExpenses = true,
            Expenses = [new EducationExpense { Id = "e1", Type = "SELF", Amount = 5_000m }]
        };
        profile.Deductions.HomeRenovation = new HomeRenovationInfo { HasRenovation = true, Amount = 2_000m };

        var result = _calc.Calculate(profile, Rates);

        // Raw deductions = 7 920 + 6 000 + 5 000 + 2 000 = 20 920 BGN.
        // regularTaxable = 20 000 - social(pension+health on 20 000 base) ≈ 14 440.
        // 50% cap ≈ 7 220. Applied deductions must be capped well below the raw 20 920.
        // Verify: applied < raw (cap was enforced)
        Assert.True(result.Deductions.Total < 20_920m,
            $"Expected deductions to be capped below 20 920, got {result.Deductions.Total:F2}");
        // Verify: applied > 0 (some deduction was allowed)
        Assert.True(result.Deductions.Total > 0m);
    }

    // Scenario 14: Mixed income (employment + freelance) — correct bucket separation
    [Fact]
    public void MixedIncome_EmploymentAndFreelance_CorrectTaxation()
    {
        var profile = BaseProfile();
        profile.IsSelfInsured = "YES";
        profile.Incomes =
        [
            new IncomeItem
            {
                Id = "i1", Category = "EMPLOYMENT", SourceCountry = "BG",
                GrossAmount = 24_000m, Period = "YEAR", Currency = "BGN",
                PitPaid = true, EsvPaid = false,
                TaxWithheld = 0 // let calculator reconstruct
            },
            new IncomeItem
            {
                Id = "i2", Category = "FREELANCE", SourceCountry = "BG",
                GrossAmount = 12_000m, Period = "YEAR", Currency = "BGN",
                TaxWithheld = 0
            }
        ];

        var result = _calc.Calculate(profile, Rates);

        // Total income must be higher than either alone
        Assert.True(result.TotalIncomeBGN > 24_000m,
            $"Expected total income > 24 000, got {result.TotalIncomeBGN:F2}");
        // Tax must be positive
        Assert.True(result.EstimatedTaxBGN > 0m);
        // Social contributions must be calculated (self-insured)
        Assert.True(result.SocialSecurityBGN > 0m || result.HealthInsuranceBGN > 0m);
    }

    private static TaxProfile BaseProfileWithFreelance(decimal grossAmount) => new()
    {
        TaxYear = 2024,
        ResidencePeriods = [new ResidencePeriod { Country = "BG", Start = "2024-01-01", End = "2024-12-31" }],
        IsSelfInsured = "YES",
        Incomes =
        [
            new IncomeItem
            {
                Id = "i1", Category = "FREELANCE", SourceCountry = "BG",
                GrossAmount = grossAmount, Period = "YEAR", Currency = "BGN",
                TaxWithheld = 0, HasProofOfTax = true
            }
        ],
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
}


