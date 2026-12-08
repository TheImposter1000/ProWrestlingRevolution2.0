namespace PWR.Gameplay.Broadcasting;

public enum LibraryAcquisitionType { OriginalOwnership,InactiveCompanyPurchase,CompanyTakeover }
public sealed record WrestlingLibrary(int UID,int OriginalCompanyUID,int OwnerCompanyUID,DateOnly AcquisitionDate,
    LibraryAcquisitionType AcquisitionType,decimal AcquisitionCost);
public sealed record LibraryHistory(int LibraryUID,int PreviousOwnerUID,int NewOwnerUID,DateOnly TransferDate,
    LibraryAcquisitionType TransferType,decimal TransferCost);
public sealed record LibraryTransfer(WrestlingLibrary Library,LibraryHistory History,decimal FundsAfter);
public sealed record LibraryAgreement(int UID,int LibraryUID,int LicensorCompanyUID,int LicenseeCompanyUID,
    DateOnly StartDate,DateOnly ExpiryDate,decimal AgreementValue,decimal MonthlyPayment,bool Exclusive,bool Active);
public sealed record LibraryValuationInputs(decimal CompanyPrestige,int OperationalYears,
    IReadOnlyList<decimal> HistoricalShowRatings,IReadOnlyList<int> HistoricalChampionshipUIDs);
public sealed record LibraryRotation(int BroadcasterUID,int LibraryUID,bool Active,DateOnly AddedOn,DateOnly? LastBroadcastOn);
public sealed record LibraryBroadcast(int UID,int BroadcasterUID,int LibraryUID,DateOnly Date,long Viewership,decimal AdvertisingRevenue);
public readonly record struct LibraryPayment(decimal Due,decimal PaidAfter);

public static class WrestlingLibraryRules
{
    // TODO(PWR-WL-01): Finalize baseline valuation, historical longevity, ratings and championship significance only.
    // TODO(PWR-WL-02): Finalize acquisition fees, licensing duration, exclusivity and negotiation/payment terms.
    // TODO(PWR-WL-03): Finalize organization access, takeover commitments, renewal and expiry handling.
    // TODO(PWR-WL-04): Finalize catalogue contribution, rotation audience and advertising; no duplicate revenue or production expenses.
    // TODO(PWR-WL-05): Reconcile save-only schema, single original library identity, AI and atomic ownership/finance/history.
    public static decimal Value(LibraryValuationInputs inputs,Func<decimal,int,decimal> baselineEvaluator,
        Func<LibraryValuationInputs,decimal> historicalAdditionEvaluator)
    {
        if(inputs.OperationalYears<0)throw new ArgumentOutOfRangeException(nameof(inputs));
        var baseline=baselineEvaluator(inputs.CompanyPrestige,inputs.OperationalYears);
        var additional=historicalAdditionEvaluator(inputs);
        if(baseline<0m||additional<0m)throw new InvalidOperationException("Invalid library valuation.");
        return baseline+additional;
    }
    public static WrestlingLibrary OriginalLibrary(int uid,int originalCompanyUID,DateOnly date,
        IEnumerable<WrestlingLibrary> existing)
    {
        if(uid<=0||originalCompanyUID<=0||existing.Any(l=>l.UID==uid||l.OriginalCompanyUID==originalCompanyUID))
            throw new InvalidOperationException("Library identity already exists or is invalid.");
        return new(uid,originalCompanyUID,originalCompanyUID,date,LibraryAcquisitionType.OriginalOwnership,0m);
    }
    // A permanent purchase from a defunct original company must not resell an already transferred library.
    public static bool CanPurchase(WrestlingLibrary library,int buyer,bool originalCompanyInactive)=>
        originalCompanyInactive&&buyer>0&&buyer!=library.OwnerCompanyUID&&
        library.OwnerCompanyUID==library.OriginalCompanyUID&&library.AcquisitionType==LibraryAcquisitionType.OriginalOwnership;
    public static LibraryTransfer Purchase(WrestlingLibrary library,int buyer,DateOnly date,bool originalCompanyInactive,
        decimal fee,decimal funds)
    {
        if(!CanPurchase(library,buyer,originalCompanyInactive)||date<library.AcquisitionDate||fee<0m||funds<fee)
            throw new InvalidOperationException("Library cannot be purchased.");
        return Transfer(library,buyer,date,LibraryAcquisitionType.InactiveCompanyPurchase,fee,funds);
    }
    public static LibraryTransfer IncludeInTakeover(WrestlingLibrary library,int acquiredCompany,int buyer,DateOnly date,decimal funds)
    {
        if(library.OwnerCompanyUID!=acquiredCompany||buyer==acquiredCompany||buyer<=0||date<library.AcquisitionDate)
            throw new InvalidOperationException("Takeover does not include this library.");
        return Transfer(library,buyer,date,LibraryAcquisitionType.CompanyTakeover,0m,funds);
    }
    private static LibraryTransfer Transfer(WrestlingLibrary l,int owner,DateOnly date,LibraryAcquisitionType type,decimal fee,decimal funds)=>
        new(l with {OwnerCompanyUID=owner,AcquisitionDate=date,AcquisitionType=type,AcquisitionCost=fee},
            new(l.UID,l.OwnerCompanyUID,owner,date,type,fee),funds-fee);
    public static bool AgreementActive(LibraryAgreement a,DateOnly date)=>a.Active&&date>=a.StartDate&&date<a.ExpiryDate;
    public static bool CanLicense(WrestlingLibrary library,LibraryAgreement proposed,bool licensorActive,
        IEnumerable<LibraryAgreement> existing)
    {
        if(!licensorActive||proposed.LibraryUID!=library.UID||proposed.LicensorCompanyUID!=library.OwnerCompanyUID||
            proposed.LicenseeCompanyUID==proposed.LicensorCompanyUID||proposed.LicenseeCompanyUID<=0||
            proposed.StartDate>=proposed.ExpiryDate||proposed.AgreementValue<0m||proposed.MonthlyPayment<0m)return false;
        return !existing.Any(a=>a.UID!=proposed.UID&&a.LibraryUID==library.UID&&a.Active&&
            a.StartDate<proposed.ExpiryDate&&proposed.StartDate<a.ExpiryDate&&
            a.LicenseeCompanyUID!=proposed.LicenseeCompanyUID&&(a.Exclusive||proposed.Exclusive));
    }
    // Existing licences survive ownership transfer; do not require old licensor to still own library.
    // Organization set is supplied by parent/child ownership service, not alliance membership.
    public static bool HasRights(WrestlingLibrary library,IReadOnlySet<int> organizationCompanyUIDs,
        IEnumerable<LibraryAgreement> agreements,DateOnly date)=>
        organizationCompanyUIDs.Contains(library.OwnerCompanyUID)||
        agreements.Any(a=>a.LibraryUID==library.UID&&organizationCompanyUIDs.Contains(a.LicenseeCompanyUID)&&AgreementActive(a,date));
    public static IReadOnlyList<WrestlingLibrary> Available(OwnedBroadcaster b,IEnumerable<WrestlingLibrary> libraries,
        IReadOnlySet<int> organizationCompanyUIDs,IEnumerable<LibraryAgreement> agreements,DateOnly date)
    {
        if(!OwnedBroadcasterRules.Operational(b,date)||!OwnedBroadcasterRules.HasProgramming(b.Definition.Type)||
            !b.Definition.OwnerCompanyId.HasValue||!organizationCompanyUIDs.Contains(b.Definition.OwnerCompanyId.Value))
            return Array.Empty<WrestlingLibrary>();
        var rows=libraries.ToArray();
        if(rows.Select(l=>l.OriginalCompanyUID).Distinct().Count()!=rows.Length||rows.Select(l=>l.UID).Distinct().Count()!=rows.Length)
            throw new InvalidOperationException("Library must have one original identity.");
        var rights=agreements.ToArray();
        return Array.AsReadOnly(rows.Where(l=>HasRights(l,organizationCompanyUIDs,rights,date)).ToArray());
    }
    public static decimal CatalogueValue(IEnumerable<WrestlingLibrary> available,Func<WrestlingLibrary,decimal> value)=>
        available.GroupBy(l=>l.OriginalCompanyUID).Sum(g=>value(g.First()));
    public static LibraryPayment Payment(LibraryAgreement agreement,decimal earnedAmount,decimal alreadyPaid)
    {
        // Caller supplies negotiated cumulative entitlement, including partial periods. No duplicate charge.
        if(earnedAmount<0m||alreadyPaid<0m||earnedAmount>agreement.AgreementValue||alreadyPaid>agreement.AgreementValue)
            throw new ArgumentOutOfRangeException(nameof(earnedAmount));
        var due=Math.Max(0m,earnedAmount-alreadyPaid);
        return new(due,alreadyPaid+due);
    }
    public static LibraryRotation SetRotation(OwnedBroadcaster b,WrestlingLibrary library,bool active,DateOnly date,
        bool hasRights,LibraryRotation? previous=null)
    {
        if(!OwnedBroadcasterRules.Operational(b,date)||b.Definition.Type!=BroadcastType.InternetCommercial||active&&!hasRights)
            throw new InvalidOperationException("Library cannot enter rotation.");
        return new(b.Definition.Id,library.UID,active,previous?.AddedOn??date,previous?.LastBroadcastOn);
    }
    public static LibraryBroadcast Broadcast(OwnedBroadcaster b,LibraryRotation rotation,WrestlingLibrary library,
        DateOnly date,bool hasRights,int uid,long viewers,decimal advertising)
    {
        if(!OwnedBroadcasterRules.Operational(b,date)||b.Definition.Type!=BroadcastType.InternetCommercial||
            !rotation.Active||rotation.BroadcasterUID!=b.Definition.Id||rotation.LibraryUID!=library.UID||
            !hasRights||uid<=0||viewers<0||advertising<0m)throw new InvalidOperationException("Library distribution is not authorized.");
        // Only existing broadcaster advertising revenue; no separate library revenue or production charge.
        return new(uid,b.Definition.Id,library.UID,date,viewers,advertising);
    }
}
