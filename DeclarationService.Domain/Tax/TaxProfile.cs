namespace DeclarationService.Domain.Tax;

public class TaxProfile
{
    public TaxProfileMeta Meta { get; set; } = new();
    public int TaxYear { get; set; }
    public List<ResidencePeriod> ResidencePeriods { get; set; } = new();
    public bool HasWorkLocationMismatch { get; set; }
    public List<WorkPeriod> WorkPeriods { get; set; } = new();
    public string CenterOfVitalInterests { get; set; } = "UNCERTAIN";

    // Poland-specific
    public string? TaxClass { get; set; }
    public string TaxRegime { get; set; } = "PROGRESSIVE";
    public string FilingMode { get; set; } = "INDIVIDUAL";
    public decimal? SpouseAnnualIncome { get; set; }
    public string? SpouseAnnualIncomeCurrency { get; set; }
    public decimal? LumpSumRate { get; set; }
    public string? TaxpayerBirthDate { get; set; }
    public bool Under26Relief { get; set; }
    public string EmploymentCostMode { get; set; } = "STANDARD";
    public decimal? EmploymentCostAmount { get; set; }

    public ForeignTaxReliefInfo? ForeignTaxRelief { get; set; }

    public string IsSelfInsured { get; set; } = "NO";
    public SocialInsuranceInfo? SocialInsurance { get; set; }

    // Spain
    public string? AutonomousCommunity { get; set; }

    // France-specific tax credits
    public decimal? FrChildCareExpenses { get; set; }   // Art. 200 quater B CGI — garde d'enfants (< 6 ans), crédit 50%, cap 3 500 EUR/child
    public decimal? FrHomeServiceExpenses { get; set; } // Art. 199 sexdecies CGI — emploi à domicile, crédit 50%, cap dépenses 12 000 EUR/an
    public bool FrFraisReelsEnabled { get; set; }        // true = use actual professional expenses instead of abattement forfaitaire 10%
    public decimal? FrFraisReels { get; set; }           // Art. 83 CGI — frais réels (actual work expenses declared by employee)

    // Poland-specific flags
    public bool? PlIsEntrepreneur { get; set; }  // Affects IKZE deduction cap (1.5× for entrepreneurs)

    // Germany — Kirchensteuer, Pendlerpauschale, Home-Office (mirrors frontend TaxProfile)
    public decimal? DeChurchTaxRate { get; set; }       // 0, 0.08 (BY/BW), or 0.09 (other Länder)
    public decimal? DeCommuteDistanceKm { get; set; }    // one-way home→work distance in km
    public int? DeCommuteWorkingDays { get; set; }       // working days per year (~220)
    public int? DeHomeOfficeDays { get; set; }           // home-office days, capped at 210
    public decimal? DeChurchTaxPaidPriorYear { get; set; } // Sonderausgabe (§10 Abs. 1 Nr. 4 EStG)
    public decimal? DeKrankengeld { get; set; }            // Progressionsvorbehalt
    public decimal? DeElterngeld { get; set; }
    public decimal? DeKurzarbeitergeld { get; set; }
    public decimal? DeMutterschaftsgeld { get; set; }
    public bool? DePropertyOwnUseFullPeriod { get; set; }  // §23 own-use exemption requirement
    public decimal? DePropertyAcquisitionCosts { get; set; } // notary, Grunderwerbsteuer, broker
    public bool? DeIsSingleParentWithChildInHousehold { get; set; } // §24b EStG
    public int? DeAdditionalChildrenInHousehold { get; set; }       // +240 EUR each beyond first
    public bool? DeCommuteOwnCar { get; set; }                       // §9 Abs. 1 Nr. 4 — waives 4 500 EUR cap
    public bool? DeDisabilityIsBlindOrHelpless { get; set; }         // §33b Abs. 3 Satz 3 — flat 7 400 EUR
    public decimal? DeChildcareCostsTotal { get; set; }              // §10 Abs. 1 Nr. 5 — 2/3 deductible
    public decimal? DeHouseholdServiceCosts { get; set; }            // §35a Abs. 2 — 20% credit, cap 4 000
    public decimal? DeCraftsmanLabourCosts { get; set; }             // §35a Abs. 3 — 20% credit, cap 1 200

    // Self-employment (BG / PL / DE / FR / ES)
    // JDG=Poland, SVOBODNA_PRAKTIKA/ET_BG=Bulgaria, FREIBERUFLER/GEWERBETREIBENDER=Germany,
    // MICRO_ENTREPRENEUR=France, AUTONOMO=Spain
    public string? SelfEmployedStatus { get; set; }
    public decimal? SelfEmployedRevenue { get; set; }    // Annual gross revenue in local currency
    public decimal? SelfEmployedExpenses { get; set; }   // Declared annual expenses (0 = use standard %)
    public bool SelfEmployedUseStandardExpenses { get; set; } = true;
    public string? SelfEmployedActivityType { get; set; } // COMMERCIAL | SERVICES | LIBERAL
    public string? SelfEmployedCurrency { get; set; }

    // Ukraine FOP (individual entrepreneur)
    public string? EntrepreneurStatus { get; set; }   // NONE | FOP
    public string? FopGroup { get; set; }              // 1 | 2 | 3 | GENERAL
    public decimal? FopAnnualRevenue { get; set; }
    public decimal? FopAnnualExpenses { get; set; }
    public bool FopVatRegistered { get; set; }
    public decimal? FopUscActual { get; set; }
    public UkraineAssetsInfo? UkraineAssets { get; set; }
    public UkraineInheritanceInfo? UkraineInheritance { get; set; }

    public List<IncomeItem> Incomes { get; set; } = new();
    public TaxDeductions Deductions { get; set; } = new();
}

public class TaxProfileMeta
{
    public string Version { get; set; } = "3.3.0";
}

public class ResidencePeriod
{
    public string Country { get; set; } = "";
    public string Start { get; set; } = "";
    public string End { get; set; } = "";
}

public class WorkPeriod
{
    public string Country { get; set; } = "";
    public string Start { get; set; } = "";
    public string End { get; set; } = "";
}

public class ForeignTaxReliefInfo
{
    public string Method { get; set; } = "NONE"; // NONE | EXEMPTION | CREDIT
    public decimal ForeignTaxPaid { get; set; }
    public string? Currency { get; set; }
}

public class SocialInsuranceInfo
{
    public bool IsRegisteredInBG { get; set; }
    public bool IsVoluntary { get; set; }
    public decimal? ContributionsPaidInBG { get; set; }
    // Quarterly advance PIT payments made during the year (чл. 67а ЗДДФЛ).
    // Credited against final PIT liability in the annual tax return.
    public decimal? AdvanceTaxPaidBG { get; set; }
    public decimal? ContributionsPaidInPL { get; set; }
    public decimal? ContributionsPaidInDE { get; set; }
    public decimal? ContributionsPaidInFR { get; set; }
    public decimal? ContributionsPaidInES { get; set; }
    public decimal? ContributionsPaidInUkraine { get; set; }
}

public class IncomeItem
{
    public string Id { get; set; } = "";
    public string? EmployerId { get; set; }
    public string Category { get; set; } = ""; // EMPLOYMENT|FREELANCE|BUSINESS|RENT|DIVIDEND|INTEREST|PENSION|ROYALTY|PROPERTY_SALE|OTHER
    public string SourceCountry { get; set; } = "";
    public string? WorkCountry { get; set; }
    public decimal GrossAmount { get; set; }
    public string? Currency { get; set; }
    public string? Period { get; set; } // MONTH | YEAR
    public int? MonthsActive { get; set; }
    public decimal TaxWithheld { get; set; }
    public bool HasProofOfTax { get; set; }
    public bool? PitPaid { get; set; }     // ПДФО / income tax withheld by employer (UA, BG)
    public bool? EsvPaid { get; set; }     // ЄСВ / social contributions withheld by employer (UA)
    public bool? IsFinalTax { get; set; }

    // For PROPERTY_SALE: determines BG/UA tax exemption rules
    public string? PropertySaleType { get; set; }  // RESIDENTIAL_PRIMARY | RESIDENTIAL_OTHER | COMMERCIAL | LAND | OTHER
    public int? PropertyHoldingYears { get; set; } // years owned at time of sale
    public decimal? PropertyPurchasePrice { get; set; } // acquisition cost (same currency as GrossAmount)

    // For INTEREST: determines taxation regime in BG (bank deposits vs other)
    public string? InterestType { get; set; }  // BANK_DEPOSIT | OTHER
}

public class TaxDeductions
{
    public List<ChildInfo> Children { get; set; } = new();
    public bool HasDisability { get; set; }
    public int? DisabilityPercentage { get; set; }
    public MortgageInfo MortgageInterest { get; set; } = new();
    public EducationInfo Education { get; set; } = new();
    public VoluntaryContributionsInfo VoluntaryContributions { get; set; } = new();
    public List<DonationInfo> Donations { get; set; } = new();
    public HomeRenovationInfo HomeRenovation { get; set; } = new();
    public bool EarlyFilingDiscount { get; set; }

    // Poland-specific
    public SpouseDeductionInfo Spouse { get; set; } = new();
    public DependentsInfo Dependents { get; set; } = new();
    public MedicalInfo Medical { get; set; } = new();
    public InternetInfo Internet { get; set; } = new();
    public PensionInfo Pension { get; set; } = new();
}

public class ChildInfo
{
    public string Id { get; set; } = "";
    public string BirthDate { get; set; } = "";
    public bool? IsDisabled { get; set; }
    public bool? IsWorking { get; set; }
    public bool? IsStudying { get; set; }
}

public class MortgageInfo
{
    public bool HasMortgage { get; set; }
    public bool IsYoungFamily { get; set; }
    public decimal InterestPaid { get; set; }
    public string? PropertyType { get; set; } // PRIMARY | SECONDARY
}

public class EducationInfo
{
    public bool HasEducationExpenses { get; set; }
    public List<EducationExpense> Expenses { get; set; } = new();
}

public class EducationExpense
{
    public string Id { get; set; } = "";
    public string Type { get; set; } = ""; // SELF | CHILD | SPOUSE
    public decimal Amount { get; set; }
}

public class VoluntaryContributionsInfo
{
    public decimal Pension { get; set; }
    public decimal Health { get; set; }
}

public class DonationInfo
{
    public string Id { get; set; } = "";
    public string Organization { get; set; } = "";
    public decimal Amount { get; set; }
    public bool? IsPublicBenefit { get; set; }
}

public class HomeRenovationInfo
{
    public bool HasRenovation { get; set; }
    public decimal Amount { get; set; }
}

public class SpouseDeductionInfo
{
    public bool HasSpouse { get; set; }
    public decimal Amount { get; set; }
}

public class DependentsInfo
{
    public bool HasDependents { get; set; }
    public List<DependentItem> Dependents { get; set; } = new();
}

public class DependentItem
{
    public string Id { get; set; } = "";
    public decimal Amount { get; set; }
}

public class MedicalInfo
{
    public bool HasMedicalExpenses { get; set; }
    public decimal Amount { get; set; }
}

public class InternetInfo
{
    public bool HasInternetExpenses { get; set; }
    public decimal Amount { get; set; }
}

public class PensionInfo
{
    public bool HasPensionContributions { get; set; }
    public decimal Ikze { get; set; }
    public decimal Ike { get; set; }
}

public class UkraineAssetsInfo
{
    public List<SoldAssetDetail> SoldAssetsDetails { get; set; } = new();
}

public class UkraineInheritanceInfo
{
    public List<UkraineInheritanceItem> Items { get; set; } = new();
}

public class UkraineInheritanceItem
{
    // FIRST_DEGREE → 0% | OTHER_RESIDENT → 5% | NON_RESIDENT → 18%
    public string RelationshipType { get; set; } = "FIRST_DEGREE";
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "UAH";
    public decimal TaxAlreadyPaid { get; set; }
}

public class SoldAssetDetail
{
    public string? Type { get; set; }       // RESIDENTIAL_PRIMARY | RESIDENTIAL_OTHER | COMMERCIAL | LAND | OTHER
    public decimal SaleAmount { get; set; }
    public decimal? PurchasePrice { get; set; }   // acquisition cost in UAH (for gain calculation)
    public int? HoldingYears { get; set; }         // years owned at time of sale
    public decimal TaxPaidInUkraine { get; set; }
}
