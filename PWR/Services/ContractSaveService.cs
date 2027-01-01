using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Text.Json;
using PWR.Editor;
using PWR.Gameplay.Contracts;
using PWR.Gameplay.Management;
using PWR.ViewModels;

namespace PWR.Services;

public sealed record ContractDisplay(string Type, string Pay, string Expires, IReadOnlyList<string> KeyPoints,
    ActiveContract? Contract, string? Error = null);
public sealed record ContractOfferState(int Uid, int ContractUid, int CompanyUid, int WorkerUid, DateOnly Submitted,
    DateOnly DueDate, ContractTerms Terms, OfferResponse Response, int Attempts, string Feedback, DateOnly? ResponseDate = null);
public sealed record ContractNegotiationContext(ActiveContract Current, DateOnly Date, decimal AppearanceMarket,
    decimal MonthlyMarket, string InitialInterest, ContractOfferState? Offer);
public sealed record ContractReleaseQuote(ActiveContract Contract, DateOnly Date, decimal Fee, decimal Earned)
{
    public decimal Total => Fee + Earned;
}

/// <summary>Contract reads and writes target a verified independent save only. Never opens an editor MDB.</summary>
public static class ContractSaveService
{
    private const string Offers = "tblContractOffer";
    private static readonly CultureInfo Currency = CultureInfo.GetCultureInfo("en-US");
    private static readonly string[] OfferColumns = ["UID","ContractUID","CompanyUID","WorkerUID","SubmittedDate",
        "DueDate","TermsJson","Response","Attempts","Feedback","ResponseDate"];

    private static DataTable Read(OleDbConnection c, OleDbTransaction? tx, string sql, params object[] values)
    {
        using var cmd = new OleDbCommand(sql,c,tx);
        foreach (var value in values) cmd.Parameters.AddWithValue("?",value);
        using var reader = cmd.ExecuteReader();
        var data = new DataTable();
        data.Load(reader);
        return data;
    }
    private static int Execute(OleDbConnection c, OleDbTransaction? tx, string sql, params object[] values)
    {
        using var cmd = new OleDbCommand(sql,c,tx);
        foreach (var value in values) cmd.Parameters.AddWithValue("?",value);
        return cmd.ExecuteNonQuery();
    }
    private static void ExpectOne(int count)
    {
        if (count != 1) throw new InvalidOperationException("The contract record changed or is not unique; reload the save.");
    }
    private static bool TableExists(OleDbConnection c,string table) =>
        c.GetSchema("Tables", [null,null,table,"TABLE"]).Rows.Count > 0;
    private static object? Value(DataRow? r,string field) =>
        r is not null && r.Table.Columns.Contains(field) && r[field] != DBNull.Value ? r[field] : null;
    private static int Number(DataRow? r,string field,int fallback = 0)
    {
        if (Value(r,field) is not object value) return fallback;
        // Imported dates, nonintegral codes and Boolean values are not valid classification codes.
        // Report the actual field instead of guessing a legacy encoding or aborting a whole new save.
        if (value is bool || !decimal.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),
            NumberStyles.Number,CultureInfo.InvariantCulture,out var n)
            || n != decimal.Truncate(n) || n < int.MinValue || n > int.MaxValue)
            throw new InvalidDataException($"Contract field {field} requires an integer classification or identity.");
        return (int)n;
    }
    private static decimal? Amount(DataRow? r,string field)
    {
        var value = Value(r,field);
        if (value is null || value is string s && string.IsNullOrWhiteSpace(s)) return null;
        if (value is bool || !decimal.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),NumberStyles.Number,
                CultureInfo.InvariantCulture,out var amount) || amount < 0)
            throw new InvalidDataException($"Contract field {field} requires a nonnegative numeric amount.");
        return amount;
    }
    private static bool Flag(DataRow? r,string field) => Value(r,field) is object v && Convert.ToBoolean(v,CultureInfo.InvariantCulture);
    private static DateOnly? Date(DataRow? r,string field)
    {
        var value = Value(r,field);
        if (value is null || value is string s && string.IsNullOrWhiteSpace(s)) return null;
        if (value is DateTime date && date.Year >= 1900) return DateOnly.FromDateTime(date);
        if (value is string iso && DateOnly.TryParseExact(iso,"yyyy-MM-dd",CultureInfo.InvariantCulture,
            DateTimeStyles.None,out var parsed) && parsed.Year >= 1900) return parsed;
        // Access installations sometimes use a zero/sentinel date for an open history record;
        // that is still handled as missing, not a real historical date.
        if (value is DateTime sentinel && sentinel.Year < 1900) return null;
        throw new InvalidDataException($"Contract field {field} requires a valid date.");
    }
    private static DateTime DbDate(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);
    private static string Text(DataRow? r,string field) => Convert.ToString(Value(r,field),CultureInfo.InvariantCulture) ?? "";
    private static DataRow One(DataTable table,string subject) => table.Rows.Count == 1 ? table.Rows[0]
        : throw new InvalidDataException($"Expected one {subject} record in this save.");
    private static DataRow ContractRow(OleDbConnection c,OleDbTransaction? tx,int uid,int employer) =>
        One(Read(c,tx,"SELECT * FROM [tblContract] WHERE [UID]=? AND [Employer]=?",uid,employer),"contract");
    private static DataRow CompanyRow(OleDbConnection c,OleDbTransaction? tx,int uid) =>
        One(Read(c,tx,"SELECT * FROM [tblCompany] WHERE [FedUID]=?",uid),"company");
    private static string Cash(decimal value) => value.ToString("C0",Currency);
    private static string Label(IReadOnlyList<WorkerOption> options,int code) =>
        options.FirstOrDefault(o => o.Code == code)?.Label ?? $"Unrecognized value ({code})";

    // Source editor values are intentionally translated, not passed through its display labels.
    public static ActiveContract FromRow(DataRow row)
    {
        var begins = Date(row,"ContractBegins") ?? throw new InvalidDataException("The contract has no valid start date.");
        var kind = (ContractKind)Number(row,"ContractType");
        var pay = (ContractPay)Number(row,"Pay");
        if (!Enum.IsDefined(kind)) throw new InvalidDataException("ContractType must be Written (1) or Handshake (2).");
        if (!Enum.IsDefined(pay)) throw new InvalidDataException("Pay must be Per Appearance (1) or Monthly (2). The imported value requires review.");
        var months = Number(row,"ExpiresIn");
        var appearances = Number(row,"AppearancesLeft");
        var wage = Amount(row,"Wage") ?? throw new InvalidDataException("The starting wage has not been initialized.");
        var t = new ContractTerms(kind,pay,wage,months,Flag(row,"Exclusive"),
            appearances == 0 ? null : appearances,Amount(row,"Downside") ?? 0m,
            (ContractBonus)Number(row,"BonusType"),Amount(row,"BonusAmount") ?? 0m,Number(row,"MerchandiseCut"),
            Number(row,"RosterUsage"),Number(row,"IntendedRole"),ContractRules.FromLegacyShows(Number(row,"ShowsControl")),
            Flag(row,"IronClad"),Flag(row,"CreativeControl"),Flag(row,"HiringVeto"),Flag(row,"WageMatching"),Flag(row,"TravelCover"),
            Touring:Flag(row,"Touring"));
        ContractRules.Validate(t);
        return new(Number(row,"UID"),Number(row,"Employee"),Number(row,"Employer"),begins,t,Flag(row,"OnLoan"),Flag(row,"Developmental"));
    }

    public static ContractDisplay Display(DataRow row, DateOnly date, string company)
    {
        try
        {
            var c = FromRow(row);
            var t = c.Terms;
            var type = t.Kind == ContractKind.Handshake ? (t.Exclusive ? "Exclusive Handshake" : "Handshake")
                : t.Exclusive ? "Exclusive Written" : "Nonexclusive Written";
            var pay = Cash(t.Wage) + (t.Pay == ContractPay.Monthly ? " / month" : " / appearance");
            var expiry = c.Expires?.ToString("dd MMM yyyy",CultureInfo.InvariantCulture) ?? "Ongoing";
            var remaining = c.Expires is DateOnly end ? Math.Max(0,end.DayNumber-date.DayNumber) : 0;
            var facts = new List<string>
            {
                t.Exclusive ? $"Works exclusively for {company}, apart from authorized assignments."
                    : $"May work for other companies while contracted to {company}.",
                t.Pay == ContractPay.Monthly ? "Receives a guaranteed monthly wage, subject to unpaid absence rules."
                    : "Is paid once per completed show appearance."
            };
            if (c.Expires is not null) facts.Add(remaining == 0 ? "The agreement has reached its expiry date." :
                $"Has {remaining} calendar days remaining on the agreement.");
            else facts.Add("Has an ongoing agreement.");
            if (t.Appearances is int count) facts.Add($"Has {count} {(count==1?"appearance":"appearances")} remaining.");
            if (t.Downside > 0) facts.Add($"Has a {Cash(t.Downside)} monthly downside guarantee.");
            if (t.Bonus != ContractBonus.None) facts.Add($"Receives a {Cash(t.BonusAmount)} {Label(DatabaseClassificationCatalog.Contract.BonusTypeOptions,(int)t.Bonus).ToLowerInvariant()} bonus.");
            if (t.MerchandiseCut != 0) facts.Add($"Receives {t.MerchandiseCut}% of gross individual merchandise sales.");
            if (t.Shows != ContractShows.All) facts.Add("May work " + Label(DatabaseClassificationCatalog.Contract.ShowsControlOptions,ContractRules.ToLegacyShows(t.Shows)).ToLowerInvariant() + ".");
            if (t.RosterUsage != 0) facts.Add("Is contracted for " + Label(DatabaseClassificationCatalog.Contract.RosterUsageOptions,t.RosterUsage).ToLowerInvariant() + ".");
            if (t.IntendedRole != 0) facts.Add("Expects to be used as " + Label(DatabaseClassificationCatalog.Contract.IntendedRoleOptions,t.IntendedRole) + ".");
            if (t.IronClad) facts.Add("Has an Iron Clad agreement.");
            if (t.CreativeControl) facts.Add("Has creative control over their presentation and booking outcomes.");
            if (t.HiringVeto) facts.Add("Can object to incompatible hires.");
            if (t.WageMatching) facts.Add("Has wage matching protection within their payment type.");
            if (t.TravelCover) facts.Add("Has travel expenses covered.");
            if (t.Touring) facts.Add("Is on a touring agreement.");
            if (c.OnLoan || c.Developmental) facts.Add("Is on an authorized temporary talent assignment.");
            return new(type,pay,expiry,facts.AsReadOnly(),c);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException or InvalidOperationException or FormatException or OverflowException)
        {
            return new("Review required","Unavailable","Unavailable",[ex.Message],null,ex.Message);
        }
    }

    public static string HomeArea(int location)
    {
        var label = DatabaseClassificationCatalog.CompanyGeneral.Location.FirstOrDefault(o => o.Code == location)?.Label;
        return WorkerSpecializedLayouts.PopularityRegions.FirstOrDefault(r => r.Region == label).Area
            ?? throw new InvalidDataException("The employer has no recognized home region.");
    }
    // The worker editor defaults popularity to zero. A new worker may never have opened
    // their popularity page, leaving no related row at all. Initialize that missing row
    // only in the staged save, not in PWRDefault.mdb and not during an ordinary roster read.
    internal static IReadOnlyDictionary<string,object> StartingPopularityDefaults(int worker, string identity = "WorkerUID")
    {
        if (worker <= 0) throw new ArgumentOutOfRangeException(nameof(worker));
        var values = new Dictionary<string,object>(StringComparer.OrdinalIgnoreCase) { [identity] = worker };
        foreach (var column in WorkerSpecializedLayouts.PopularityColumns) values[column] = (byte)0;
        return values;
    }
    private static DataRow ReadPopularity(OleDbConnection c,OleDbTransaction? tx,int worker,bool initializeMissing, bool company = false)
    {
        var table = company ? "tblCompanyPopularity" : "tblWorkerPopularity";
        var identity = company ? "FedUID" : "WorkerUID";
        var rows = Read(c,tx,$"SELECT * FROM [{table}] WHERE [{identity}]=?",worker);
        if (rows.Rows.Count == 0 && initializeMissing)
        {
            if (tx is null) throw new InvalidOperationException("Starting popularity must be initialized inside the save transaction.");
            if (!WorkerSpecializedLayouts.HasCompletePopularitySchema(rows.Columns.Cast<DataColumn>().Select(col=>col.ColumnName)))
                throw new InvalidDataException("The worker popularity table lacks the verified regional columns.");
            _ = company ? CompanyRow(c,tx,worker) : One(Read(c,tx,"SELECT [WorkerUID] FROM [tblWorker] WHERE [WorkerUID]=?",worker),"worker");
            var defaults = StartingPopularityDefaults(worker,identity);
            ExpectOne(Execute(c,tx,$"INSERT INTO [{table}] ({string.Join(",",defaults.Keys.Select(col=>$"[{col}]"))}) VALUES ({string.Join(",",defaults.Keys.Select(_=>"?"))})",defaults.Values.ToArray()));
            rows = Read(c,tx,$"SELECT * FROM [{table}] WHERE [{identity}]=?",worker);
        }
        return One(rows,"worker popularity");
    }
    internal static decimal RegionalMarket(DataRow row,string area,ContractPay pay)
    {
        var values = WorkerSpecializedLayouts.PopularityRegions.Where(r => r.Area == area)
            .Select(r => Amount(row,r.Column) ?? throw new InvalidDataException($"Missing popularity for {r.Region}."));
        return ContractRules.MarketValue(values,pay);
    }
    private static decimal Market(OleDbConnection c,OleDbTransaction? tx,int worker,int company,ContractPay pay,
        bool initializeMissing = false)
    {
        var area = HomeArea(Number(CompanyRow(c,tx,company),"Based_In"));
        return RegionalMarket(ReadPopularity(c,tx,worker,initializeMissing),area,pay);
    }

    // Pure starting-row planning: explicitly preserve supplied dates, wages, and fixed durations.
    // A fresh weighted term is used only for the editor Random code in a new game.
    internal static IReadOnlyDictionary<string,object> StartingUpdates(DataRow row,DateOnly date,
        Func<int,int,ContractPay,decimal> market, Random? random = null)
    {
        var updates = new Dictionary<string,object>(StringComparer.OrdinalIgnoreCase);
        var uid = Number(row,"UID"); var company = Number(row,"Employer");
        var worker = Number(row,"Employee"); var kind = (ContractKind)Number(row,"ContractType");
        if (uid <= 0 || worker <= 0 || company <= 0) return updates;
        var pay = (ContractPay)Number(row,"Pay");
        if (!Enum.IsDefined(kind)) throw new InvalidDataException("ContractType must be Written (1) or Handshake (2).");
        if (!Enum.IsDefined(pay)) throw new InvalidDataException("Pay must be Per Appearance (1) or Monthly (2). The imported value requires review.");
        var begins = Date(row,"ContractBegins") ?? date;
        var months = Number(row,"ExpiresIn");
        if (Date(row,"ContractBegins") is null) updates["ContractBegins"] = DbDate(begins);
        if (months == 0)
        {
            if (kind == ContractKind.Handshake) updates["ExpiresIn"] = -1;
            else
            {
                updates["ExpiresIn"] = StartingContractRules.WrittenDuration(begins,date,random ?? Random.Shared);
            }
        }
        if (Amount(row,"Wage") is null)
            updates["Wage"] = market(worker,company,pay);
        return updates;
    }

    // These are save-owned state columns; the source editor continues to store its classifications.
    // DDL is performed before the staged save transaction, never on the source or an existing save.
    public static void EnsureStartingSchema(OleDbConnection c)
    {
        foreach (var (table,column,sql,type) in new (string,string,string,Type)[]
        {
            ("tblWorker","LastTurnDate","DATETIME",typeof(DateTime)),
            ("tblContract","ShortTermMomentum","DOUBLE",typeof(double)),
            ("tblContract","LongTermMomentum","DOUBLE",typeof(double))
        })
        {
            var schema = Read(c,null,$"SELECT * FROM [{table}] WHERE 1=0");
            if (!schema.Columns.Contains(column))
                Execute(c,null,$"ALTER TABLE [{table}] ADD COLUMN [{column}] {sql}");
            else if (schema.Columns[column]!.DataType != type)
                throw new InvalidDataException($"The starting save column {table}.{column} has an incompatible type.");
        }
    }

    private static decimal Popularity(DataRow row,string column) =>
        Amount(row,column) ?? throw new InvalidDataException($"Missing regional popularity {column}.");

    private static int Push(OleDbConnection c,OleDbTransaction tx,int worker,int company)
    {
        var location = Number(CompanyRow(c,tx,company),"Based_In");
        var label = DatabaseClassificationCatalog.CompanyGeneral.Location.FirstOrDefault(o=>o.Code==location)?.Label;
        var column = WorkerSpecializedLayouts.PopularityRegions.FirstOrDefault(r=>r.Region==label).Column
            ?? throw new InvalidDataException("The employer has no recognized home region.");
        return StartingContractRules.AutomaticPush(Popularity(ReadPopularity(c,tx,worker,true),column),
            Popularity(ReadPopularity(c,tx,company,true,company:true),column));
    }

    private static int Merchandise(OleDbConnection c,OleDbTransaction tx,int worker,bool initializeMissing)
    {
        var popularity = ReadPopularity(c,tx,worker,initializeMissing);
        return StartingContractRules.AutomaticMerchandiseCut(WorkerSpecializedLayouts.PopularityColumns.Select(col=>Popularity(popularity,col)));
    }

    private static bool IsRandom(DataRow row,string column) => Value(row,column) is not null && Number(row,column)==0;

    // A missing or invalid legacy term is not a Random setting. Individual presentation
    // settings can still be initialized independently of an unreconciled wage or duration.
    internal static IReadOnlyDictionary<string,object> StartingPresentationUpdates(DataRow row,
        Func<int> push, Func<int> merchandise, int? turnCode, Random random)
    {
        var updates = new Dictionary<string,object>(StringComparer.OrdinalIgnoreCase);
        if (IsRandom(row,"Push") && (Flag(row,"Wrestler") || Flag(row,"PartTime"))
            && Number(row,"RosterUsage") is 0 or 1)
            updates["Push"] = push();
        if (IsRandom(row,"LastTurn") && turnCode is int turn)
            updates["LastTurn"] = turn;
        if (IsRandom(row,"GimmickRating"))
            updates["GimmickRating"] = StartingContractRules.RandomGimmickRating(random);
        if (IsRandom(row,"GimmickStatus"))
            updates["GimmickStatus"] = StartingContractRules.RandomGimmickStatus(random);
        var momentum = Number(row,"Momentum");
        if (IsRandom(row,"Momentum"))
            updates["Momentum"] = momentum = StartingContractRules.RandomMomentum(random);
        if (momentum is >=1 and <=10)
        {
            var score = (double)StartingContractRules.MomentumScore(momentum);
            if (row.Table.Columns.Contains("ShortTermMomentum") && Value(row,"ShortTermMomentum") is null)
                updates["ShortTermMomentum"] = score;
            if (row.Table.Columns.Contains("LongTermMomentum") && Value(row,"LongTermMomentum") is null)
                updates["LongTermMomentum"] = score;
        }
        if (IsRandom(row,"MerchandiseCut"))
            updates["MerchandiseCut"] = merchandise();
        return updates;
    }

    private static void LogStartingData(string subject,Exception ex) =>
        new DiagnosticLog().Write($"Starting contract data requires review: {subject}.",ex);

    public static void InitializeStartingContracts(OleDbConnection c,OleDbTransaction tx,DateOnly date)
    {
        // NewGameService calls this only on the selected database's staged independent save.
        var rows = Read(c,tx,"SELECT * FROM [tblContract]");
        var random = Random.Shared;
        var turns = new Dictionary<int,int>();
        var workers = Read(c,tx,"SELECT [WorkerUID],[Debut],[LastTurnDate] FROM [tblWorker]");
        var byWorker = workers.Rows.Cast<DataRow>().ToLookup(row=>Number(row,"WorkerUID"));
        foreach (var group in rows.Rows.Cast<DataRow>().Where(row=>Value(row,"LastTurn") is not null)
                     .GroupBy(row=>Number(row,"Employee")))
        {
            try
            {
                var worker = group.Key;
                var w = byWorker[worker].SingleOrDefault()
                    ?? throw new InvalidDataException("Missing worker record.");
                var debut = Date(w,"Debut");
                var codes = group.Select(row=>Number(row,"LastTurn")).Where(code=>code is >=1 and <=7).Distinct().ToArray();
                var existing = Date(w,"LastTurnDate");
                if (existing is DateOnly prior)
                {
                    if (debut is DateOnly d && prior<d) throw new InvalidDataException("Last turn predates debut.");
                    turns[worker] = StartingContractRules.TurnCode(date,prior);
                    continue;
                }
                var turn = StartingContractRules.CareerTurn(date,debut,codes,random);
                if (turn is null) continue; // Future debut: a career turn cannot exist yet.
                if (codes.Length>1 || codes.Any(code=>code!=turn.Code))
                    LogStartingData($"worker {worker} manual LastTurn values",new InvalidDataException("Conflicting or ineligible manual classifications preserved; one feasible career date was selected."));
                ExpectOne(Execute(c,tx,"UPDATE [tblWorker] SET [LastTurnDate]=? WHERE [WorkerUID]=?",DbDate(turn.Date),worker));
                turns[worker] = turn.Code;
            }
            catch (InvalidDataException ex) { LogStartingData($"worker {group.Key} LastTurn",ex); }
        }
        foreach (DataRow row in rows.Rows)
        {
            var uid = Number(row,"UID");
            var worker = Number(row,"Employee");
            var company = Number(row,"Employer");
            if (uid<=0 || worker<=0 || company<=0) continue;
            var planned = new Dictionary<string,object>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach(var field in StartingUpdates(row,date,(w,e,pay)=>Market(c,tx,w,e,pay,initializeMissing:true),random))
                    planned[field.Key] = field.Value;
            }
            catch (InvalidDataException ex) { LogStartingData($"contract {uid} terms",ex); }
            try
            {
                foreach(var field in StartingPresentationUpdates(row,()=>Push(c,tx,worker,company),
                    ()=>Merchandise(c,tx,worker,true),turns.TryGetValue(worker,out var turn)?turn:null,random))
                    planned[field.Key] = field.Value;
            }
            catch (InvalidDataException ex) { LogStartingData($"contract {uid} presentation",ex); }
            if (planned.Count == 0) continue;
            var args = planned.Values.Concat(new object[]{uid,company}).ToArray();
            ExpectOne(Execute(c,tx,"UPDATE [tblContract] SET "+string.Join(",",planned.Keys.Select(column=>$"[{column}]=?"))+
                " WHERE [UID]=? AND [Employer]=?",args));
        }
    }

    // Older saves are not reinitialized when opened. A future explicit migration must preserve
    // their actual dated terms and compensation and make a backup before changing any data.

    private static decimal Demand(OleDbConnection c,OleDbTransaction? tx,int worker,int company,ContractPay pay,DateOnly date)
    {
        var market = Market(c,tx,worker,company,pay);
        var table = Read(c,tx,"SELECT * FROM [tblCompanyPower] WHERE [FedUID]=?",company);
        if (table.Rows.Count == 0) return ContractRules.Money(FigureheadSaveService.WageDemand(c,tx,date,company,worker,market));
        var row = One(table,"company management");
        int? Id(string field) { var value=Number(row,field); return value>0?value:null; }
        var locker = new List<LockerRoomAppointment>();
        for (int i=1;i<=5;i++)
            if (Id($"LockerRoomLeader{i}") is int uid) locker.Add(new(LockerRoomPosition.Leader,i,uid,null));
        for (int i=1;i<=3;i++)
            if (Id($"ChiefEnforcer{i}") is int uid) locker.Add(new(LockerRoomPosition.ChiefEnforcer,i,uid,null));
        var staff = new List<SeniorStaffAppointment>();
        foreach (var (field,position) in new[]{("SeniorProducer",SeniorStaffPosition.SeniorProducer),
            ("SeniorReferee",SeniorStaffPosition.SeniorReferee),("TravelOrganiser",SeniorStaffPosition.TravelOrganiser),("Stooge",SeniorStaffPosition.Stooge)})
            if (Id(field) is int uid) staff.Add(new(position,uid,null));
        var demand = ManagementAppointmentWageRules.WageDemand(market,company,worker,
            new LockerRoomAppointments(company,locker),
            new TalentAppointments(company,Id("HeadMensTrainer"),Id("HeadWomensTrainer"),Id("HeadOfTalentDevelopment")),
            new TalentRelationsWageAppointment(company,Id("HeadOfTalentRelations")),
            new SeniorStaffAppointments(company,staff),new MoraleOfficerAppointment(company,Id("MoraleOfficer"),null));
        return ContractRules.Money(FigureheadSaveService.WageDemand(c,tx,date,company,worker,demand));
    }

    private static HashSet<int> Attributes(OleDbConnection c,OleDbTransaction? tx,int worker) =>
        Read(c,tx,"SELECT [Attribute] FROM [tblAttribute] WHERE [WorkerUID]=?",worker).Rows.Cast<DataRow>()
            .Select(r=>Number(r,"Attribute")).ToHashSet();
    internal static InterestFactors CurrentInterest(DataRow? row,HashSet<int> attributes,ContractTerms? offer = null)
    {
        // Initial runtime factors that are backed by current save fields. Unavailable source projections stay neutral.
        var morale = Value(row,"Morale") is null ? 55 : Number(row,"Morale");
        decimal preference = attributes.Contains(92) ? 10m : 0m;
        if (offer is not null)
        {
            if (attributes.Contains(96) && offer.Exclusive) preference -= 12m;
            if (attributes.Contains(95) && offer.Pay == ContractPay.Monthly) preference += 8m;
            if (attributes.Contains(93) && offer.Shows != ContractShows.All) preference += 5m;
        }
        return new(WorkerAttributes:preference,Morale:Math.Clamp((morale-55m)*.4m,-20m,20m));
    }

    private static ContractOfferState ToOffer(DataRow r) =>
        new(Number(r,"UID"),Number(r,"ContractUID"),Number(r,"CompanyUID"),Number(r,"WorkerUID"),
            Date(r,"SubmittedDate")!.Value,Date(r,"DueDate")!.Value,
            JsonSerializer.Deserialize<ContractTerms>(Text(r,"TermsJson")) ?? throw new InvalidDataException("Invalid saved offer terms."),
            (OfferResponse)Number(r,"Response"),Number(r,"Attempts"),Text(r,"Feedback"),Date(r,"ResponseDate"));
    private static void VerifyOfferSchema(OleDbConnection c,OleDbTransaction? tx)
    {
        var schema = Read(c,tx,"SELECT * FROM ["+Offers+"] WHERE 1=0");
        if (OfferColumns.Any(col=>!schema.Columns.Contains(col)))
            throw new InvalidDataException("The existing tblContractOffer schema needs reconciliation. No offer records were changed.");
    }
    private static ContractOfferState? LatestOffer(OleDbConnection c,OleDbTransaction? tx,int contract)
    {
        VerifyOfferSchema(c,tx);
        var rows = Read(c,tx,"SELECT TOP 1 * FROM ["+Offers+"] WHERE [ContractUID]=? ORDER BY [UID] DESC",contract);
        return rows.Rows.Count == 0 ? null : ToOffer(rows.Rows[0]);
    }

    private static void EnsureOffers(string path)
    {
        // No destructive migration: an existing incompatible table needs physical schema review.
        using (var inspect = SaveDatabase.Open(path,true))
        {
            if (TableExists(inspect,Offers)) { VerifyOfferSchema(inspect,null); return; }
        }
        var backup = path + ".before-contract-offers." + Guid.NewGuid().ToString("N") + ".bak";
        File.Copy(SaveDatabase.ValidatePath(path),backup,false);
        using var c = SaveDatabase.Open(path);
        if (TableExists(c,Offers)) { VerifyOfferSchema(c,null); return; }
        Execute(c,null,"CREATE TABLE ["+Offers+"] ([UID] COUNTER PRIMARY KEY, [ContractUID] LONG NOT NULL, "+
            "[CompanyUID] LONG NOT NULL, [WorkerUID] LONG NOT NULL, [SubmittedDate] DATETIME NOT NULL, [DueDate] DATETIME NOT NULL, "+
            "[TermsJson] MEMO, [Response] LONG NOT NULL, [Attempts] LONG NOT NULL, [Feedback] MEMO, [ResponseDate] DATETIME)");
        VerifyOfferSchema(c,null);
    }

    public static ContractNegotiationContext Negotiation(string path,int company,int contract)
    {
        using var c = SaveDatabase.Open(path,true);
        var date = DateOnly.FromDateTime(SaveDatabase.RequireGameDate(c));
        var row = ContractRow(c,null,contract,company);
        var current = FromRow(row);
        if (!ContractRules.CanRenew(current,date))
            throw new InvalidOperationException("This worker is not available for renegotiation. Written contracts may be renegotiated in their final 30 days; authorized assignments are handled by their original employer.");
        var a = Attributes(c,null,current.WorkerUid);
        var offer = TableExists(c,Offers) ? LatestOffer(c,null,contract) : null;
        return new(current,date,ContractRules.Money(FigureheadSaveService.WageDemand(c,null,date,company,current.WorkerUid,
                Market(c,null,current.WorkerUid,company,ContractPay.PerAppearance))),
            ContractRules.Money(FigureheadSaveService.WageDemand(c,null,date,company,current.WorkerUid,
                Market(c,null,current.WorkerUid,company,ContractPay.Monthly))),
            ContractNegotiationRules.Classification(ContractNegotiationRules.Interest(CurrentInterest(row,a))),offer);
    }

    public static ContractOfferState SubmitOffer(string path,int company,int contract,ContractTerms terms)
    {
        ContractRules.Validate(terms);
        // Check permissions and source data before creating any persistence objects.
        _ = Negotiation(path,company,contract);
        EnsureOffers(path);
        using var c = SaveDatabase.Open(path);
        var date = DateOnly.FromDateTime(SaveDatabase.RequireGameDate(c));
        using var tx = c.BeginTransaction();
        var row = ContractRow(c,tx,contract,company); var current = FromRow(row);
        if (!ContractRules.CanRenew(current,date)) throw new InvalidOperationException("This contract cannot currently be renegotiated.");
        var old = LatestOffer(c,tx,contract);
        if (old?.Response == OfferResponse.Withdrawn && !ContractNegotiationRules.MayApproach(date,old.ResponseDate ?? old.DueDate))
            throw new InvalidOperationException("The worker has withdrawn. Try again after 30 calendar days.");
        var attrs = Attributes(c,tx,current.WorkerUid);
        var days = ContractNegotiationRules.ConsiderationDays(Random.Shared,attrs.Contains(473),attrs.Contains(474));
        var due = old is { Response: OfferResponse.Pending or OfferResponse.Counteroffer or OfferResponse.Rejected }
            ? (old.DueDate < date ? date : old.DueDate) : date.AddDays(days);
        var attempts = old is { Response: OfferResponse.Rejected or OfferResponse.Counteroffer } ? old.Attempts+1
            : old?.Response == OfferResponse.Pending ? old.Attempts : 0;
        if (old?.Response == OfferResponse.Pending)
            ExpectOne(Execute(c,tx,"UPDATE ["+Offers+"] SET [TermsJson]=?, [Feedback]=? WHERE [UID]=? AND [Response]=?",
                JsonSerializer.Serialize(terms),"Revised offer under consideration.",old.Uid,(int)OfferResponse.Pending));
        else
            ExpectOne(Execute(c,tx,"INSERT INTO ["+Offers+"] ([ContractUID],[CompanyUID],[WorkerUID],[SubmittedDate],[DueDate],[TermsJson],[Response],[Attempts],[Feedback]) VALUES (?,?,?,?,?,?,?,?,?)",
                contract,company,current.WorkerUid,DbDate(date),DbDate(due),JsonSerializer.Serialize(terms),(int)OfferResponse.Pending,attempts,"Offer under consideration."));
        var result = LatestOffer(c,tx,contract)!;
        tx.Commit();
        return result;
    }

    private static void Debit(OleDbConnection c,OleDbTransaction tx,int company,decimal amount)
    {
        if (amount == 0) return;
        var row = CompanyRow(c,tx,company);
        // Money can be negative; do not apply the contract-amount validation used for wages.
        if (!decimal.TryParse(Text(row,"Money"),NumberStyles.Number,CultureInfo.InvariantCulture,out var balance))
            throw new InvalidDataException("Company Money is not a verified numeric balance; no payment was made.");
        ExpectOne(Execute(c,tx,"UPDATE [tblCompany] SET [Money]=? WHERE [FedUID]=?",balance-amount,company));
    }
    private static void UpdateTerms(OleDbConnection c,OleDbTransaction tx,ActiveContract current,ContractTerms t,DateOnly date)
    {
        ExpectOne(Execute(c,tx,"UPDATE [tblContract] SET [ContractType]=?,[Pay]=?,[Wage]=?,[ExpiresIn]=?,[ContractBegins]=?,"+
            "[Exclusive]=?,[AppearancesLeft]=?,[Downside]=?,[BonusType]=?,[BonusAmount]=?,[MerchandiseCut]=?,[RosterUsage]=?,"+
            "[IntendedRole]=?,[ShowsControl]=?,[IronClad]=?,[CreativeControl]=?,[HiringVeto]=?,[WageMatching]=?,[TravelCover]=?,[Touring]=? "+
            "WHERE [UID]=? AND [Employer]=?",(int)t.Kind,(int)t.Pay,t.Wage,t.Months,DbDate(date),t.Exclusive,t.Appearances??0,
            t.Downside,(int)t.Bonus,t.BonusAmount,t.MerchandiseCut,t.RosterUsage,t.IntendedRole,ContractRules.ToLegacyShows(t.Shows),
            t.IronClad,t.CreativeControl,t.HiringVeto,t.WageMatching,t.TravelCover,t.Touring,current.Uid,current.CompanyUid));
    }

    // Called by the authoritative PM source inside its transaction. No clock advancement or fake daily simulation here.
    // Repeat processing is safe: only Pending rows become responses; signing and its one-time expense are committed together.
    public static IReadOnlyList<ContractOfferState> ProcessDueOffers(OleDbConnection c,OleDbTransaction tx,DateOnly pmDate,
        Func<ActiveContract,DateOnly,decimal> settleEarnedCompensation)
    {
        VerifyOfferSchema(c,tx);
        var pending = Read(c,tx,"SELECT * FROM ["+Offers+"] WHERE [Response]=? AND [DueDate]<=? ORDER BY [UID]",
            (int)OfferResponse.Pending,DbDate(pmDate));
        var responses = new List<ContractOfferState>();
        foreach (DataRow offerRow in pending.Rows)
        {
            var offer = ToOffer(offerRow);
            var row = ContractRow(c,tx,offer.ContractUid,offer.CompanyUid);
            var current = FromRow(row);
            var attrs = Attributes(c,tx,offer.WorkerUid);
            var other = Read(c,tx,"SELECT * FROM [tblContract] WHERE [Employee]=? AND [Employer]<>?",
                offer.WorkerUid,offer.CompanyUid).Rows.Cast<DataRow>().Select(FromRow).ToArray();
            var eligible = ContractRules.CanRenew(current,pmDate) && ContractRules.CanSign(offer.Terms,offer.CompanyUid,pmDate,other);
            var evaluation = ContractNegotiationRules.Evaluate(offer.Terms,Demand(c,tx,offer.WorkerUid,offer.CompanyUid,offer.Terms.Pay,pmDate),
                CurrentInterest(row,attrs,offer.Terms),offer.Attempts,eligible,attrs.Contains(469));
            if (evaluation.Response == OfferResponse.Accepted)
            {
                if (offer.Terms.MerchandiseCut==0)
                {
                    offer = offer with { Terms = offer.Terms with
                        { MerchandiseCut = Merchandise(c,tx,offer.WorkerUid,false) } };
                    ExpectOne(Execute(c,tx,"UPDATE ["+Offers+"] SET [TermsJson]=? WHERE [UID]=?",
                        JsonSerializer.Serialize(offer.Terms),offer.Uid));
                }
                // Starting a replacement retains identity and all non-term fields, including morale.
                var earned = settleEarnedCompensation(current,pmDate);
                if (earned < 0) throw new InvalidOperationException("Invalid accrued contract compensation.");
                Debit(c,tx,offer.CompanyUid,offer.Terms.SigningBonus + earned);
                UpdateTerms(c,tx,current,offer.Terms,pmDate);
                var roster = Read(c,tx,"SELECT * FROM [tblContract] WHERE [Employer]=?",offer.CompanyUid).Rows.Cast<DataRow>().Select(FromRow);
                foreach (var change in ContractRules.WageMatching(roster,pmDate))
                    ExpectOne(Execute(c,tx,"UPDATE [tblContract] SET [Wage]=? WHERE [UID]=? AND [Employer]=?",change.Value,change.Key,offer.CompanyUid));
            }
            ExpectOne(Execute(c,tx,"UPDATE ["+Offers+"] SET [Response]=?,[Feedback]=?,[ResponseDate]=? WHERE [UID]=? AND [Response]=?",
                (int)evaluation.Response,evaluation.Feedback,DbDate(pmDate),offer.Uid,(int)OfferResponse.Pending));
            responses.Add(offer with {Response=evaluation.Response,Feedback=evaluation.Feedback,ResponseDate=pmDate});
        }
        return responses;
    }

    public static ContractReleaseQuote QuoteRelease(string path,int company,int contract)
    {
        using var c = SaveDatabase.Open(path,true);
        var date = DateOnly.FromDateTime(SaveDatabase.RequireGameDate(c));
        return Quote(FromRow(ContractRow(c,null,contract,company)),date);
    }
    private static ContractReleaseQuote Quote(ActiveContract contract,DateOnly date)
    {
        if (!contract.IsActive(date) || contract.OnLoan || contract.Developmental)
            throw new InvalidOperationException("This agreement cannot be released through the ordinary roster action.");
        var month = new DateOnly(date.Year,date.Month,1);
        // Today's departure takes effect immediately. The current partial month is settled up to (not including) today.
        // Downside and unpaid-day settlement require authoritative appearance/absence ledgers; do not guess.
        if (contract.Terms.Downside > 0)
            throw new InvalidOperationException("Release with a downside guarantee requires the monthly payment and appearance ledger.");
        var earned = ContractRules.MonthlySettlement(contract,month,date,0m,[]);
        return new(contract,date,ContractRules.TerminationFee(contract,date),earned);
    }
    private static string Column(DataTable t,params string[] names) => names.FirstOrDefault(t.Columns.Contains)
        ?? throw new InvalidDataException("The save is missing an expected employment history column: "+string.Join("/",names));
    private static void CloseJobHistory(OleDbConnection c,OleDbTransaction tx,ActiveContract contract,DateOnly date)
    {
        var t = Read(c,tx,"SELECT * FROM [tblJobHistory] WHERE 1=0");
        var worker = Column(t,"WorkerUID","Worker"); var company = Column(t,"Employer","Company","FedUID","CompanyUID");
        var id = Column(t,"UID"); var begin = Column(t,"StartDate","EmployedFrom"); var end = Column(t,"EndDate","EmployedUntil");
        var name = Column(t,"RecordName","Record Name","Name"); var employment = Column(t,"EmploymentType");
        var rows = Read(c,tx,$"SELECT * FROM [tblJobHistory] WHERE [{worker}]=? AND [{company}]=? AND [{end}] IS NULL AND [{employment}]=1",
            contract.WorkerUid,contract.CompanyUid);
        var employer = CompanyRow(c,tx,contract.CompanyUid);
        var initials = Text(employer,"Initals");
        if (string.IsNullOrWhiteSpace(initials)) initials = Text(employer,"Initials");
        if (string.IsNullOrWhiteSpace(initials)) throw new InvalidDataException("The employer has no initials for job history.");
        if (rows.Rows.Count > 1) throw new InvalidDataException("Multiple open employment records need reconciliation.");
        if (rows.Rows.Count == 1)
        {
            var r = rows.Rows[0]; var from = Date(r,begin) ?? throw new InvalidDataException("The employment history start date is missing.");
            ExpectOne(Execute(c,tx,$"UPDATE [tblJobHistory] SET [{end}]=?,[{name}]=? WHERE [{id}]=?",
                DbDate(date),$"{initials} ({from.Year} – {date.Year})",Number(r,id)));
        }
        else
        {
            // Starting databases may omit an active history row. Use the known contract start, not an invented earlier date.
            var next = Read(c,tx,$"SELECT MAX([{id}]) AS [MaxUID] FROM [tblJobHistory]").Rows[0];
            var uid = checked(Number(next,"MaxUID")+1);
            var initialsField = new[]{"EmployerIntials","EmployerInitials"}.FirstOrDefault(t.Columns.Contains);
            var fields = new List<string>{id,worker,company,begin,end,name,employment};
            var values = new List<object>{uid,contract.WorkerUid,contract.CompanyUid,DbDate(contract.Begins),DbDate(date),
                $"{initials} ({contract.Begins.Year} – {date.Year})",1};
            if (initialsField is not null) { fields.Add(initialsField); values.Add(initials); }
            ExpectOne(Execute(c,tx,$"INSERT INTO [tblJobHistory] ({string.Join(",",fields.Select(f=>$"[{f}]"))}) VALUES ({string.Join(",",fields.Select(_=>"?"))})",values.ToArray()));
        }
    }

    private static void CheckDepartureDependencies(OleDbConnection c,OleDbTransaction tx,ActiveContract contract)
    {
        var company = CompanyRow(c,tx,contract.CompanyUid);
        if (new[] {"Owner","Booker","HeadBooker","OwnerUID","BookerUID","HeadBookerUID"}.Any(f=>Number(company,f)==contract.WorkerUid))
            throw new InvalidOperationException("Resolve the worker's ownership or booking appointment before releasing them.");
        var power = Read(c,tx,"SELECT * FROM [tblCompanyPower] WHERE [FedUID]=?",contract.CompanyUid);
        var positions = Enumerable.Range(1,5).Select(i=>$"BookingTeam{i}")
            .Concat(Enumerable.Range(1,5).Select(i=>$"LockerRoomLeader{i}"))
            .Concat(Enumerable.Range(1,3).Select(i=>$"ChiefEnforcer{i}"))
            .Concat(new[]{"Owner","HeadBooker","HeadOfTalentRelations","MoraleOfficer","SeniorProducer","SeniorReferee","HeadMensTrainer",
                "HeadWomensTrainer","TravelOrganiser","Stooge","HeadOfTalentDevelopment"});
        if (power.Rows.Cast<DataRow>().Any(r=>positions.Any(f=>Number(r,f)==contract.WorkerUid)))
            throw new InvalidOperationException("Resolve the worker's company appointments before releasing them.");
        // Existing connected sources must handle their own consequences. Never silently orphan championship holders.
        var titles = Read(c,tx,"SELECT * FROM [tblTitleBelt] WHERE [FedUID]=?",contract.CompanyUid);
        if (titles.Rows.Cast<DataRow>().Any(r=>Enumerable.Range(1,3).Any(i=>Number(r,$"Holder{i}")==contract.WorkerUid)))
            throw new InvalidOperationException("Resolve the worker's championship before releasing them.");
    }
    public static void Release(string path,int company,ContractReleaseQuote expected)
    {
        using var c = SaveDatabase.Open(path);
        var date = DateOnly.FromDateTime(SaveDatabase.RequireGameDate(c));
        // Detect existing offers before entering the transaction.
        var hasOffers = TableExists(c,Offers);
        using var tx = c.BeginTransaction();
        var current = FromRow(ContractRow(c,tx,expected.Contract.Uid,company));
        var quote = Quote(current,date);
        if (quote != expected) throw new InvalidOperationException("The contract or game date changed; confirm a fresh release quote.");
        CheckDepartureDependencies(c,tx,current);
        CloseJobHistory(c,tx,current,date);
        Debit(c,tx,company,quote.Total);
        if (hasOffers)
        {
            VerifyOfferSchema(c,tx);
            Execute(c,tx,"UPDATE ["+Offers+"] SET [Response]=?,[Feedback]=?,[ResponseDate]=? WHERE [ContractUID]=? AND [Response]=?",
                (int)OfferResponse.Rejected,"The underlying agreement ended.",DbDate(date),current.Uid,(int)OfferResponse.Pending);
        }
        ExpectOne(Execute(c,tx,"DELETE FROM [tblContract] WHERE [UID]=? AND [Employer]=?",current.Uid,company));
        FigureheadSaveService.ReconcileContractDeparture(c,tx,company,current.WorkerUid,date);
        tx.Commit();
    }
}
