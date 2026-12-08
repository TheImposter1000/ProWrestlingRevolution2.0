namespace PWR.Gameplay.Championships;

// Existing legacy TitleBeltEditorLookups.Status codes.
public enum ChampionshipStatus : byte { Active=1, Retired=2 }
public enum ChampionshipTransferType : byte { Acquisition=1, CompanyTakeover=2 }
public enum CompanyOperatingStatus { Unknown, Active, Defunct }

// Projection of the authoritative championship record, not a second championship catalogue.
// Unknown historical owner or creation date remains unknown. Persistence updates current owner only.
public sealed record ChampionshipInvestmentAsset(int UID,string Name,string? Picture,int? OriginalCompanyUID,
    int? CurrentCompanyUID,DateOnly? CreationDate,int Prestige,ChampionshipStatus Status);
public sealed record ChampionshipOwnershipTransfer(int UID,int ChampionshipUID,int? PreviousCompanyUID,
    int NewCompanyUID,DateOnly TransferDate,ChampionshipTransferType TransferType,decimal AcquisitionCost);
public sealed record ChampionshipPurchaseOption(ChampionshipInvestmentAsset Championship,decimal PurchasePrice);
public sealed record ChampionshipPurchaseResult(ChampionshipInvestmentAsset Championship,
    ChampionshipOwnershipTransfer Transfer,decimal FundsAfter);
public sealed record ChampionshipTakeoverResult(IReadOnlyList<ChampionshipInvestmentAsset> Championships,
    IReadOnlyList<ChampionshipOwnershipTransfer> Transfers,decimal AdditionalCost);

public static class ChampionshipInvestmentRules
{
    // TODO(PWR-CI-01): Verify actual title, company and lineage fields, creation date source and history schema.
    // TODO(PWR-CI-02): Review proposed acquisition prices during Economy balancing.
    // TODO(PWR-CI-03): Confirm missing ownership/history handling and eligibility after previous transfers.
    // TODO(PWR-CI-04): Finalize AI acquisition decisions and historical/creative justification.
    // TODO(PWR-CI-05): Connect Investments, existing Championships, lineage, takeover and Finance.
    // Persist only ownership update, transfer history and financial expenditure atomically.

    // Supplied prestige brackets, centralized for future economic balancing.
    public static decimal PurchasePrice(int prestige)
    {
        if(prestige is <0 or >100)throw new ArgumentOutOfRangeException(nameof(prestige));
        return prestige switch
        {
            <20=>5_000m,<40=>10_000m,<60=>25_000m,<80=>50_000m,<90=>100_000m,_=>250_000m
        };
    }

    public static bool Eligible(ChampionshipInvestmentAsset championship,
        Func<int,CompanyOperatingStatus> companyStatus,IEnumerable<ChampionshipOwnershipTransfer> history)
    {
        if(championship.UID<=0||championship.Status!=ChampionshipStatus.Retired||
            championship.Prestige is <0 or >100||!championship.OriginalCompanyUID.HasValue||
            companyStatus(championship.OriginalCompanyUID.Value)!=CompanyOperatingStatus.Defunct)
            return false;
        // A missing current owner is not an active owner; an unknown existing company status
        // is not proof of defunct ownership. Confirm legacy null semantics before persistence.
        if(championship.CurrentCompanyUID.HasValue&&
            companyStatus(championship.CurrentCompanyUID.Value)!=CompanyOperatingStatus.Defunct)
            return false;
        // A completed investment acquisition permanently removes this identity from this catalogue.
        // A takeover is not a paid individual championship acquisition.
        return !history.Any(h=>h.ChampionshipUID==championship.UID&&
            h.TransferType==ChampionshipTransferType.Acquisition);
    }

    // Catalogue availability and affordability are distinct. No company-size gate or quantity cap.
    public static IReadOnlyList<ChampionshipPurchaseOption> Catalogue(IEnumerable<ChampionshipInvestmentAsset> championships,
        Func<int,CompanyOperatingStatus> companyStatus,IEnumerable<ChampionshipOwnershipTransfer> history)
    {
        var assets=championships.ToArray();
        if(assets.Select(c=>c.UID).Distinct().Count()!=assets.Length)
            throw new InvalidOperationException("Duplicate championship identity.");
        var transfers=history.ToArray();
        return Array.AsReadOnly(assets.Where(c=>Eligible(c,companyStatus,transfers))
            .Select(c=>new ChampionshipPurchaseOption(c,PurchasePrice(c.Prestige))).ToArray());
    }

    public static bool CanPurchase(ChampionshipInvestmentAsset championship,int buyerCompanyUID,decimal funds,
        Func<int,CompanyOperatingStatus> companyStatus,IEnumerable<ChampionshipOwnershipTransfer> history)=>
        buyerCompanyUID>0&&companyStatus(buyerCompanyUID)==CompanyOperatingStatus.Active&&
        championship.CurrentCompanyUID!=buyerCompanyUID&&Eligible(championship,companyStatus,history)&&
        funds>=PurchasePrice(championship.Prestige);

    public static ChampionshipPurchaseResult Purchase(ChampionshipInvestmentAsset championship,int buyerCompanyUID,
        int transferUID,DateOnly date,decimal funds,Func<int,CompanyOperatingStatus> companyStatus,
        IEnumerable<ChampionshipOwnershipTransfer> history)
    {
        var transfers=history.ToArray();
        if(transferUID<=0||transfers.Any(h=>h.UID==transferUID)||
            !CanPurchase(championship,buyerCompanyUID,funds,companyStatus,transfers))
            throw new InvalidOperationException("Championship purchase is not eligible or has already been processed.");
        var cost=PurchasePrice(championship.Prestige);
        // Retired status, original company, identity, prestige, creation date and picture remain unchanged.
        // Lineage is deliberately not a mutable input or output of this transaction.
        return new(championship with {CurrentCompanyUID=buyerCompanyUID},
            new(transferUID,championship.UID,championship.CurrentCompanyUID,buyerCompanyUID,date,
                ChampionshipTransferType.Acquisition,cost),funds-cost);
    }

    // Called by the approved company takeover transaction. No eligibility/price calculation for individual belts.
    // All currently owned championships transfer, regardless of status or original company.
    public static ChampionshipTakeoverResult TransferForTakeover(IEnumerable<ChampionshipInvestmentAsset> championships,
        int acquiredCompanyUID,int buyerCompanyUID,DateOnly date,IEnumerable<ChampionshipOwnershipTransfer> history,
        Func<int> allocateTransferUID)
    {
        if(acquiredCompanyUID<=0||buyerCompanyUID<=0||acquiredCompanyUID==buyerCompanyUID)
            throw new ArgumentException("Invalid company takeover identity.");
        var rows=championships.ToArray();
        if(rows.Any(c=>c.UID<=0)||rows.Select(c=>c.UID).Distinct().Count()!=rows.Length)
            throw new InvalidOperationException("Invalid or duplicate championship identity.");
        var used=history.Select(h=>h.UID).ToHashSet();
        var changes=new List<ChampionshipOwnershipTransfer>();
        var updated=rows.Select(c=>
        {
            if(c.CurrentCompanyUID!=acquiredCompanyUID)return c;
            var id=allocateTransferUID();
            if(id<=0||!used.Add(id))throw new InvalidOperationException("Duplicate or invalid transfer UID.");
            changes.Add(new(id,c.UID,acquiredCompanyUID,buyerCompanyUID,date,ChampionshipTransferType.CompanyTakeover,0m));
            return c with {CurrentCompanyUID=buyerCompanyUID};
        }).ToArray();
        return new(Array.AsReadOnly(updated),changes.AsReadOnly(),0m);
    }
}
