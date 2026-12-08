namespace PWR.Gameplay.Investments;

public enum CorporateBuilding { Headquarters, PhysicalHallOfFame }

// Projection of existing company information, not a new company or building table.
// Prestige uses decimal precision until the actual MDB rating type is verified.
public sealed record CorporateBuildingState(int CompanyUID,bool HasCorporateHeadquarters,
    DateOnly? CorporateHeadquartersConstructionDate,bool HasPhysicalHallOfFame,decimal Prestige);
public readonly record struct CorporateBuildingTerms(decimal ConstructionCost,decimal MonthlyAdministrativeExpense,
    decimal PrestigeIncreaseFraction,decimal InfluenceIncreaseFraction,int MinimumInductees);
public sealed record CorporateConstructionResult(CorporateBuildingState Company,CorporateBuilding Building,
    decimal ConstructionExpense,decimal PrestigeIncrease,decimal FundsAfter);
public readonly record struct CorporateAdministrativeResult(int CompanyUID,DateOnly ProcessingMonth,
    decimal AdditionalAdministrativeExpense,decimal FundsAfter,bool Applied);

public static class CorporateBuildingRules
{
    // TODO(PWR-CB-01): Verify existing tblCompany.HOF, Prestige, Influence and equivalent headquarters fields.
    // TODO(PWR-CB-02): Finalize Hall of Fame inductee counting from actual company-specific induction records.
    // TODO(PWR-CB-03): Confirm Prestige storage precision and rounding; preserve relative percentage calculation.
    // TODO(PWR-CB-04): Approve combined additive influence proposal and integrate base Influence Score calculation.
    // TODO(PWR-CB-05): Finalize monthly administrative posting date/proration and durable finance checkpoint.
    // TODO(PWR-CB-06): Finalize AI purchasing decisions, company editor/new game and Investments integration.
    public static CorporateBuildingTerms Terms(CorporateBuilding building)=>building switch
    {
        CorporateBuilding.Headquarters=>new(15_000_000m,25_000m,.10m,.25m,0),
        CorporateBuilding.PhysicalHallOfFame=>new(10_000_000m,15_000m,.05m,.15m,15),
        _=>throw new ArgumentOutOfRangeException(nameof(building))
    };

    public static bool Owns(CorporateBuildingState company,CorporateBuilding building)=>building switch
    {
        CorporateBuilding.Headquarters=>company.HasCorporateHeadquarters,
        CorporateBuilding.PhysicalHallOfFame=>company.HasPhysicalHallOfFame,
        _=>throw new ArgumentOutOfRangeException(nameof(building))
    };

    public static bool CanConstruct(CorporateBuildingState company,CorporateBuilding building,
        decimal funds,int confirmedCompanyInductees)
    {
        var terms=Terms(building);
        return company.CompanyUID>0&&company.Prestige is >=0m and <=100m&&
            !Owns(company,building)&&funds>=terms.ConstructionCost&&
            (building==CorporateBuilding.Headquarters||confirmedCompanyInductees>=terms.MinimumInductees);
    }

    // Relative increase, not percentage points. No arbitrary integer rounding.
    public static decimal PrestigeAfterConstruction(decimal current,CorporateBuilding building)
    {
        if(current is <0m or >100m)throw new ArgumentOutOfRangeException(nameof(current));
        return Math.Min(100m,current*(1m+Terms(building).PrestigeIncreaseFraction));
    }

    // Called only on successful construction. Persist the company ownership, prestige and
    // finance expense atomically. A repeated request against the resulting state is ineligible.
    public static CorporateConstructionResult Construct(CorporateBuildingState company,CorporateBuilding building,
        decimal funds,int confirmedCompanyInductees,DateOnly date)
    {
        if(!CanConstruct(company,building,funds,confirmedCompanyInductees))
            throw new InvalidOperationException("Building is already owned or construction requirements are not met.");
        var terms=Terms(building);
        var prestige=PrestigeAfterConstruction(company.Prestige,building);
        var updated=building==CorporateBuilding.Headquarters
            ?company with {HasCorporateHeadquarters=true,CorporateHeadquartersConstructionDate=date,Prestige=prestige}
            :company with {HasPhysicalHallOfFame=true,Prestige=prestige};
        return new(updated,building,terms.ConstructionCost,prestige-company.Prestige,funds-terms.ConstructionCost);
    }

    // New game initialization and save loading preserve existing ownership and prestige.
    // No construction transaction or immediate reward; historical HQ date may be unknown.
    public static CorporateBuildingState PreserveExistingOwnership(CorporateBuildingState company)
    {
        if(company.CompanyUID<=0||company.Prestige is <0m or >100m||
            !company.HasCorporateHeadquarters&&company.CorporateHeadquartersConstructionDate.HasValue)
            throw new ArgumentException("Invalid company building state.",nameof(company));
        return company;
    }

    public static decimal AdditionalMonthlyAdministration(CorporateBuildingState company)=>
        (company.HasCorporateHeadquarters?Terms(CorporateBuilding.Headquarters).MonthlyAdministrativeExpense:0m)+
        (company.HasPhysicalHallOfFame?Terms(CorporateBuilding.PhysicalHallOfFame).MonthlyAdministrativeExpense:0m);

    // Explicit provisional additive model; final approval remains PWR-CB-04.
    public static decimal ProposedAdditiveInfluenceFraction(CorporateBuildingState company)=>
        (company.HasCorporateHeadquarters?Terms(CorporateBuilding.Headquarters).InfluenceIncreaseFraction:0m)+
        (company.HasPhysicalHallOfFame?Terms(CorporateBuilding.PhysicalHallOfFame).InfluenceIncreaseFraction:0m);

    // Daily Simulation supplies the unmodified base every time. Do not write the result
    // back as the base score. For both buildings the combination policy is explicit.
    public static decimal EffectiveInfluence(decimal baseInfluence,CorporateBuildingState company,
        Func<CorporateBuildingState,decimal> combinedModifierPolicy)
    {
        if(baseInfluence<0m)throw new ArgumentOutOfRangeException(nameof(baseInfluence));
        decimal modifier=company.HasCorporateHeadquarters&&company.HasPhysicalHallOfFame
            ?combinedModifierPolicy(company):ProposedAdditiveInfluenceFraction(company);
        if(modifier<0m)throw new InvalidOperationException("Invalid combined influence modifier.");
        return baseInfluence*(1m+modifier);
    }

    private static DateOnly MonthStart(DateOnly date)=>new(date.Year,date.Month,1);

    // Caller passes the same company's existing durable finance processing checkpoint.
    // No new company field or table. Additional expenses are mandatory, even in a deficit.
    // Exact billing date, mid-month construction and catch-up handling belong to Finance.
    public static CorporateAdministrativeResult ProcessMonthlyAdministration(CorporateBuildingState company,
        DateOnly processingDate,DateOnly? lastProcessedMonth,decimal funds)
    {
        if(company.CompanyUID<=0)throw new ArgumentException("Invalid company identity.",nameof(company));
        var month=MonthStart(processingDate);
        if(lastProcessedMonth.HasValue&&MonthStart(lastProcessedMonth.Value)>=month)
            return new(company.CompanyUID,month,0m,funds,false);
        var expense=AdditionalMonthlyAdministration(company);
        return new(company.CompanyUID,month,expense,funds-expense,true);
    }
}
