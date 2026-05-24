using DeclarationService.Application.Tax.Calculators;
using DeclarationService.Domain.Tax;
using Xunit;

namespace DeclarationService.Tests;

public class GermanyCalculatorTests
{
        private readonly GermanyCalculator _calc = new();

    private static readonly Dictionary<string, decimal> Rates = new()
    {
        ["EUR"] = 1m, ["PLN"] = 0.23m, ["USD"] = 0.92m,
        ["GBP"] = 1.17m, ["CZK"] = 0.04m, ["UAH"] = 0.022m, ["BGN"] = 0.51m
    };

    private static TaxProfile BaseProfile() => new()
    {
        TaxYear = 2024,
        Deductions = new TaxDeductions
        {
            Children = [], MortgageInterest = new MortgageInfo(), Education = new EducationInfo(),
            VoluntaryContributions = new VoluntaryContributionsInfo(), Donations = [],
            HomeRenovation = new HomeRenovationInfo(), Spouse = new SpouseDeductionInfo(),
            Dependents = new DependentsInfo(), Medical = new MedicalInfo(),
            Internet = new InternetInfo(), Pension = new PensionInfo()
        }
    };

    // Below Grundfreibetrag (12,096 EUR) в†’ zero income tax
    [Fact]
    public void BelowBasicAllowance_ZeroTax()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 10_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal("DE", r.CountryCode);
        Assert.Equal(0m, r.EstimatedTaxBGN);
        Assert.Equal(0m, r.FinalTaxDue);
    }

    // 50,000 EUR employment: taxable = 48,770 after allowance; expected ~10,426 EUR (zone 2)
    [Fact]
    public void Employment50k_CorrectProgressiveTax()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 50_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        // taxable = 50,000 - 1,230 = 48,770
        Assert.Equal(48_770m, r.TotalTaxableIncomeBGN);
        // Expected ~10,426 EUR вЂ” allow В±5 due to double/decimal mix in polynomial
        Assert.InRange(r.EstimatedTaxBGN, 10_410m, 10_450m);
        // No solidarity surcharge (tax < 18,130)
        Assert.DoesNotContain(r.Breakdown, b => b.Label.Contains("Solidarity"));
    }

    // 400,000 EUR в†’ zone 4 (45%), solidarity surcharge applies
    [Fact]
    public void HighIncome_SolidarityApplies()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 400_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        // Solidarity surcharge must be in breakdown
        Assert.Contains(r.Breakdown, b => b.Label.Contains("Solidarity"));
        // Total must be higher than income tax alone
        var incomeTaxItem = r.Breakdown.First(b => b.Label == "Progressive income tax");
        Assert.True(r.EstimatedTaxBGN > incomeTaxItem.Amount);
    }

    // 10,000 EUR dividend в†’ Abgeltungssteuer 26.375%
    [Fact]
    public void DividendIncome_FlatTax26375()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "DIVIDEND", GrossAmount = 10_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(10_000m * 0.26375m, r.DividendTax);
        Assert.InRange(r.EstimatedTaxBGN, 2_637m, 2_638m);
    }

    // Monthly income: 3,000 EUR/month Г— 12 = 36,000 EUR/year
    [Fact]
    public void MonthlyIncome_AnnualisedCorrectly()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 3_000m, Currency = "EUR", Period = "MONTH", MonthsActive = 12 }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(36_000m, r.TotalIncomeBGN);
        // taxable = 36,000 - 1,230 = 34,770
        Assert.Equal(34_770m, r.TotalTaxableIncomeBGN);
    }

    // PLN income converted to EUR (rate 0.23)
    [Fact]
    public void PlnIncome_ConvertedToEur()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 100_000m, Currency = "PLN", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(100_000m * 0.23m, r.TotalIncomeBGN); // 23,000 EUR
    }

    // Tax already withheld: pre-paid amount reduces remaining tax
    [Fact]
    public void TaxWithheld_ReducesRemainingTax()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 50_000m, Currency = "EUR", Period = "YEAR", TaxWithheld = 9_000m }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(9_000m, r.TaxPaidBGN);
        Assert.True(r.RemainingTaxBGN < r.EstimatedTaxBGN);
    }

    // Overpayment: withheld > estimated tax
    [Fact]
    public void Overpayment_WhenWithheldExceedsDue()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 20_000m, Currency = "EUR", Period = "YEAR", TaxWithheld = 5_000m }];

        var r = _calc.Calculate(p, Rates);

        Assert.True(r.Overpayment > 0m);
        Assert.Equal(0m, r.RemainingTaxBGN);
    }

    // Disability deduction (в‰Ґ50%) = 3,700 EUR
    [Fact]
    public void DisabilityDeduction_Applied()
    {
        var pWithout = BaseProfile();
        pWithout.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 50_000m, Currency = "EUR", Period = "YEAR" }];

        var pWith = BaseProfile();
        pWith.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 50_000m, Currency = "EUR", Period = "YEAR" }];
        pWith.Deductions.HasDisability = true;
        pWith.Deductions.DisabilityPercentage = 60;

        var without = _calc.Calculate(pWithout, Rates);
        var with = _calc.Calculate(pWith, Rates);

        // With disability: taxable income reduced by 3,700 в†’ lower tax
        Assert.True(with.EstimatedTaxBGN < without.EstimatedTaxBGN);
        // Marginal rate at 48,770 EUR (zone 2) в‰€ 35% в†’ difference в‰€ 3,700 Г— 35% в‰€ 1,295вЂ“1,315 EUR
        Assert.InRange(without.EstimatedTaxBGN - with.EstimatedTaxBGN, 1_200m, 1_400m);
    }
}

