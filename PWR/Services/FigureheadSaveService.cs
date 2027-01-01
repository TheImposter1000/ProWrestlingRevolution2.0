using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using PWR.Editor;
using PWR.ViewModels;
using PWR.Gameplay.Contracts;
using PWR.Gameplay.Management;
using PWR.Gameplay.Ratings;

namespace PWR.Services;

// Shared active-save evidence adapter for the existing Office screen and the contract
// demand path. No writes on read and no synthetic worker skills or popularity.
internal sealed record FigureheadSaveEvidence(FigureheadState State, IReadOnlyList<FigureheadWorker> Workers, bool RosterComplete)
{
    public FigureheadAssessment? Assess(int uid)
    {
        var worker=Workers.SingleOrDefault(w=>w.WorkerUid==uid);
        if (worker is null) return null;
        var assessment=FigureheadRules.Assess(worker,Workers);
        return assessment with {Complete=assessment.Complete && RosterComplete};
    }
}
internal static class FigureheadSaveService
{
    private static DataTable Read(OleDbConnection connection, OleDbTransaction? tx, string sql, params object[] parameters)
    {
        using var command=new OleDbCommand(sql,connection,tx);
        foreach(var p in parameters) command.Parameters.AddWithValue("?",p);
        using var reader=command.ExecuteReader();
        var data=new DataTable(); data.Load(reader); return data;
    }
    private static DataRow One(DataTable rows,string label) => rows.Rows.Count==1 ? rows.Rows[0] :
        throw new InvalidDataException($"Expected one {label} row in this save.");
    private static object? Value(DataRow? row,string field) =>
        row is not null && row.Table.Columns.Contains(field) && row[field]!=DBNull.Value?row[field]:null;
    private static int? Number(DataRow? row,string field)
    {
        if(Value(row,field) is not object value) return null;
        return int.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),NumberStyles.Integer,CultureInfo.InvariantCulture,out int n)?n:null;
    }
    private static decimal? Score(DataRow? row,string field) =>
        Number(row,field) is int n && n is >=0 and <=100 ? n : null;
    private static bool Flag(DataRow? row,string field) =>
        Value(row,field) is bool b && b;
    private static string Text(DataRow? row,string field) => Convert.ToString(Value(row,field),CultureInfo.InvariantCulture)??"";
    private static int? Uid(DataRow row,string field) => Number(row,field) is int id && id>0 ? id : null;
    internal static FigureheadState State(DataRow company)
    {
        foreach(string field in new[]{"FedUID","TheFace","TheFaceLength","Heir","HeirLength"})
            if(!company.Table.Columns.Contains(field))throw new InvalidDataException($"Missing {field}; appointment storage requires reconciliation.");
        var face=Uid(company,"TheFace");var heir=Uid(company,"Heir");
        return FigureheadRules.Validate(new(Number(company,"FedUID")??0,face,face.HasValue?Number(company,"TheFaceLength")??0:0,
            heir,heir.HasValue?Number(company,"HeirLength")??0:0));
    }
    private static Dictionary<int,DataRow> UniqueRows(DataTable data,string uid) =>
        data.Rows.Cast<DataRow>().Where(r=>Number(r,uid)>0).GroupBy(r=>Number(r,uid)!.Value)
            .Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single());
    private static ContractPush? ResolvePush(DataRow contract, DataRow? popularity, DataRow? companyPopularity, string? column)
    {
        var code=Number(contract,"Push");
        if(code is null || code is <0 or >7 || !Enum.IsDefined((ContractPush)code.Value)) return null;
        if(code!=0) return (ContractPush)code.Value;
        if(column is null || Score(popularity,column) is not decimal worker || Score(companyPopularity,column) is not decimal company)
            return null;
        // Exactly the existing approved home-region Automatic Push rule, not the former worldwide-average UI heuristic.
        return (ContractPush)StartingContractRules.AutomaticPush(worker,company);
    }

    internal static FigureheadSaveEvidence ReadEvidence(OleDbConnection connection,OleDbTransaction? tx,int companyUid,DateOnly date)
    {
        var company=One(Read(connection,tx,"SELECT * FROM [tblCompany] WHERE [FedUID]=?",companyUid),"company");
        var state=State(company);
        var contractRows=Read(connection,tx,"SELECT * FROM [tblContract] WHERE [Employer]=?",companyUid).Rows.Cast<DataRow>().ToArray();
        var workerRows=UniqueRows(Read(connection,tx,"SELECT * FROM [tblWorker]"),"WorkerUID");
        var skills=UniqueRows(Read(connection,tx,"SELECT [WorkerUID],[StarQuality],[Charisma] FROM [tblWorkerSkills]"),"WorkerUID");
        var popularity=UniqueRows(Read(connection,tx,"SELECT * FROM [tblWorkerPopularity]"),"WorkerUID");
        var companyPopRows=Read(connection,tx,"SELECT * FROM [tblCompanyPopularity] WHERE [FedUID]=?",companyUid);
        var companyPop=companyPopRows.Rows.Count==1?companyPopRows.Rows[0]:null;
        var label=DatabaseClassificationCatalog.CompanyGeneral.Location.FirstOrDefault(o=>o.Code==Number(company,"Based_In"))?.Label;
        var column=WorkerSpecializedLayouts.PopularityRegions.FirstOrDefault(r=>r.Region==label).Column;
        var attributes=Read(connection,tx,"SELECT [WorkerUID],[Attribute],[Permanent] FROM [tblAttribute]").Rows.Cast<DataRow>()
            .Where(r=>Flag(r,"Permanent") && Number(r,"WorkerUID")>0 && Number(r,"Attribute")>0)
            .GroupBy(r=>Number(r,"WorkerUID")!.Value).ToDictionary(g=>g.Key,g=>g.Select(r=>Number(r,"Attribute")!.Value).ToHashSet());
        var members=new List<FigureheadWorker>();
        bool complete=true;
        var uids=contractRows.Select(r=>Number(r,"Employee")??0).Where(uid=>uid>0)
            .Concat(new[]{state.FigureheadUid??0,state.HeirUid??0}.Where(uid=>uid>0)).Distinct().ToArray();
        foreach(int uid in uids)
        {
            if(!workerRows.TryGetValue(uid,out var worker)) { complete=false;continue; }
            var workerIsWrestler=Flag(worker,"Active") && (Flag(worker,"Wrestler") || Flag(worker,"Part_Time")) && !Flag(worker,"NonWrestler") &&
                !Flag(worker,"Retired") && !Flag(worker,"Deceased") && !Flag(worker,"LeftTheBusiness");
            var active=new List<DataRow>();
            foreach(var contract in contractRows.Where(r=>Number(r,"Employee")==uid))
            {
                // Non-wrestling contracts do not affect the rival list. Preserve the
                // current holder for inspection even when their wrestling contract is gone.
                if(!Flag(contract,"Wrestler") && !Flag(contract,"PartTime"))continue;
                try
                {
                    if(ContractSaveService.FromRow(contract).IsActive(date))active.Add(contract);
                }
                catch(Exception ex) when(ex is ArgumentException or InvalidDataException or InvalidOperationException or FormatException or OverflowException)
                { if(workerIsWrestler) complete=false; }
            }
            // Do not choose an arbitrary contract when two current records conflict.
            if(active.Count>1) { complete=false;continue; }
            var c=active.SingleOrDefault();
            var current=uid==state.FigureheadUid || uid==state.HeirUid;
            if(c is null&&!current)continue;
            skills.TryGetValue(uid,out var s);popularity.TryGetValue(uid,out var pop);
            var alignment=Number(c,"Alignment");
            if(c is not null && alignment is not (0 or 1 or 2 or 3))complete=false;
            string name=Text(c,"Name");
            if(string.IsNullOrWhiteSpace(name))name=Text(worker,"Name");
            // Alignment catalogue: 0 Neutral, 1 Face, 2 Heel, 3 Tweener.
            members.Add(new(companyUid,uid,name,c is not null,workerIsWrestler && c is not null,alignment==1,alignment==2,
                c is not null?ResolvePush(c,pop,companyPop,column):null,Score(s,"StarQuality"),Score(s,"Charisma"),
                FigureheadRules.WorldwidePopularity(Enumerable.Range(1,72).Select(i=>Score(pop,$"Over{i}"))),
                attributes.TryGetValue(uid,out var ids)?ids:new HashSet<int>(),c is not null));
        }
        return new(state,Array.AsReadOnly(members.ToArray()),complete);
    }

    internal static decimal WageDemand(OleDbConnection connection,OleDbTransaction? tx,DateOnly date,int companyUid,int workerUid,decimal existing)
    {
        var company=One(Read(connection,tx,"SELECT * FROM [tblCompany] WHERE [FedUID]=?",companyUid),"company");
        // Do not impose a second expensive evaluation on ordinary contract negotiations.
        if(Number(company,"TheFace")!=workerUid || Number(company,"TheFaceLength") is not >= FigureheadRules.EstablishedDays) return existing;
        var state=State(company);
        var evidence=ReadEvidence(connection,tx,companyUid,date);
        var worker=evidence.Workers.SingleOrDefault(w=>w.WorkerUid==workerUid);
        return FigureheadRules.WageDemand(existing,evidence.State,evidence.Assess(workerUid),companyUid,workerUid,true,worker?.Contracted==true);
    }

    // Ordinary roster release already owns the save transaction. A departure does
    // not require manually removing the Figurehead/Heir first, nor incur a removal penalty.
    // Other still-active agreements with the same employer retain an appointment.
    internal static void ReconcileContractDeparture(OleDbConnection connection,OleDbTransaction tx,int companyUid,int workerUid,DateOnly date)
    {
        var row=One(Read(connection,tx,"SELECT * FROM [tblCompany] WHERE [FedUID]=?",companyUid),"company");
        if(Number(row,"TheFace")!=workerUid && Number(row,"Heir")!=workerUid)return;
        var state=State(row);
        var remaining=Read(connection,tx,"SELECT * FROM [tblContract] WHERE [Employer]=? AND [Employee]=?",companyUid,workerUid);
        if(remaining.Rows.Cast<DataRow>().Any(r=>ContractSaveService.FromRow(r).IsActive(date)))return;
        var next=FigureheadRules.ReconcileLifecycle(state,[new(workerUid,true,false,false)]);
        if(next==state)return;
        using var command=new OleDbCommand("UPDATE [tblCompany] SET [TheFace]=?,[TheFaceLength]=?,[Heir]=?,[HeirLength]=? WHERE [FedUID]=?",connection,tx);
        foreach(var value in new[]{next.FigureheadUid??0,next.FigureheadDays,next.HeirUid??0,next.HeirDays,companyUid})
            command.Parameters.AddWithValue("?",value);
        if(command.ExecuteNonQuery()!=1)throw new InvalidOperationException("The departing worker's appointments could not be reconciled.");
    }

    // Existing columns are sufficient for vacancy/zero-day manual appointment and short
    // Heir transfers. Never truncate or silently overflow an old Byte counter.
    // Full long-running tenure storage and the owning morale transaction remain pending.
    internal static bool ChangeAppointment(string path,int companyUid,int? workerUid,FigureheadRole role)
    {
        using var connection=SaveDatabase.Open(path);
        var date=DateOnly.FromDateTime(SaveDatabase.RequireGameDate(connection));
        using var tx=connection.BeginTransaction();
        var evidence=ReadEvidence(connection,tx,companyUid,date);
        FigureheadChange change;
        if(workerUid is int uid)
        {
            var worker=evidence.Workers.SingleOrDefault(w=>w.WorkerUid==uid);
            if(worker is null || !FigureheadRules.Eligible(evidence.State,role,worker)) return false;
            change=FigureheadRules.Appoint(evidence.State,role,worker);
        }
        else change=FigureheadRules.Remove(evidence.State,role,true);
        if(change.State==evidence.State)return true;
        var row=One(Read(connection,tx,"SELECT * FROM [tblCompany] WHERE [FedUID]=?",companyUid),"company");
        foreach(var (column,value) in new[]{("TheFaceLength",change.State.FigureheadDays),("HeirLength",change.State.HeirDays)})
        {
            var type=row.Table.Columns[column]!.DataType;
            if(type==typeof(byte)&&value>byte.MaxValue || type==typeof(short)&&value>short.MaxValue)
                return false;
            if(type!=typeof(byte)&&type!=typeof(short)&&type!=typeof(int))
                throw new InvalidDataException("Figurehead tenure requires a verified integral column.");
        }
        using var command=new OleDbCommand("UPDATE [tblCompany] SET [TheFace]=?,[TheFaceLength]=?,[Heir]=?,[HeirLength]=? WHERE [FedUID]=?",connection,tx);
        foreach(var value in new[]{change.State.FigureheadUid??0,change.State.FigureheadDays,change.State.HeirUid??0,change.State.HeirDays,companyUid})
            command.Parameters.AddWithValue("?",value);
        if(command.ExecuteNonQuery()!=1)return false;
        tx.Commit();
        return true;
    }
}
