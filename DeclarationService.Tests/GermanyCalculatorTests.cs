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
        ResidencePeriods = [new ResidencePeriod { Country = "DE", Start = "2024-01-01", End = "2024-12-31" }],
        Deductions = new TaxDeductions
        {
            Children = [], MortgageInterest = new MortgageInfo(), Education = new EducationInfo(),
            VoluntaryContributions = new VoluntaryContributionsInfo(), Donations = [],
            HomeRenovation = new HomeRenovationInfo(), Spouse = new SpouseDeductionInfo(),
            Dependents = new DependentsInfo(), Medical = new MedicalInfo(),
            Internet = new InternetInfo(), Pension = new PensionInfo()
        }
    };

    // Below Grundfreibetrag → zero income tax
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

    // 50,000 EUR employment: taxable = 50,000 − 9,150 (Vorsorgepauschale ≈ 18.3% of wage)
    //                                       − 1,230 (Arbeitnehmer-Pauschbetrag) = 39,620
    [Fact]
    public void Employment50k_CorrectProgressiveTax()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 50_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(39_620m, r.TotalTaxableIncomeBGN);
        // Tax on 39,620 in zone 2/3 ≈ 7,400–7,500 EUR
        Assert.InRange(r.EstimatedTaxBGN, 7_300m, 7_600m);
        Assert.DoesNotContain(r.Breakdown, b => b.Label.Contains("Solidarit"));
    }

    // 400,000 EUR → zone 4 (45%), solidarity surcharge applies
    [Fact]
    public void HighIncome_SolidarityApplies()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 400_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        // Solidarity surcharge (Solidaritätszuschlag) must appear in breakdown
        Assert.Contains(r.Breakdown, b => b.Label.Contains("Solidarit"));
        // Total tax must exceed income tax alone (surcharge adds on top)
        var incomeTaxItem = r.Breakdown.First(b => b.Label.Contains("Einkommensteuer"));
        Assert.True(r.EstimatedTaxBGN > incomeTaxItem.Amount);
    }

    // 10,000 EUR dividend → Abgeltungssteuer 26.375% after 1,000 EUR Sparer-Pauschbetrag
    // Taxable dividend: 10,000 - 1,000 = 9,000; tax = 9,000 × 26.375% = 2,373.75
    [Fact]
    public void DividendIncome_FlatTax26375()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "DIVIDEND", GrossAmount = 10_000m, Currency = "EUR", Period = "YEAR" }];

        var r = _calc.Calculate(p, Rates);

        // After 1,000 EUR saver's allowance: 9,000 × 26.375% = 2,373.75
        Assert.Equal(9_000m * 0.26375m, r.DividendTax);
        Assert.InRange(r.EstimatedTaxBGN, 2_370m, 2_380m);
    }

    // Monthly income: 3,000 EUR/month × 12 = 36,000 EUR/year
    [Fact]
    public void MonthlyIncome_AnnualisedCorrectly()
    {
        var p = BaseProfile();
        p.Incomes = [new IncomeItem { Category = "EMPLOYMENT", GrossAmount = 3_000m, Currency = "EUR", Period = "MONTH", MonthsActive = 12 }];

        var r = _calc.Calculate(p, Rates);

        Assert.Equal(36_000m, r.TotalIncomeBGN);
        // taxable = 36,000 − Vorsorgepauschale (36,000 × 0.183 = 6,588) − 1,230 = 28,182
        Assert.Equal(28_182m, r.TotalTaxableIncomeBGN);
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

    // Tax already withheld reduces remaining tax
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

    // Disability deduction (≥50%) — §33b EStG (amounts doubled from 2021)
    // For 60% GdB: 1,440 EUR deduction; reduces tax by ~deduction × marginal_rate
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
        var with    = _calc.Calculate(pWith, Rates);

        // Disability reduces tax (deduction = 1,440 EUR per §33b for 60% GdB)
        Assert.True(with.EstimatedTaxBGN < without.EstimatedTaxBGN);
        // After Vorsorgepauschale taxable base ≈ 39,620 → marginal rate ~32%
        // 1,440 × ~32% ≈ 460 EUR tax saving
        Assert.InRange(without.EstimatedTaxBGN - with.EstimatedTaxBGN, 420m, 520m);
    }
}
