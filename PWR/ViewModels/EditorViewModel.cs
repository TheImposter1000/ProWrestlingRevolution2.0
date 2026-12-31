using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PWR.ViewModels;

public sealed record EditorRecord(string Name, object? WorkerUid)
{
    public string Initials { get; init; } = "";
    public bool MatchesSearch(string? query)
    {
        var text = query?.Trim() ?? "";
        return Name.Contains(text, StringComparison.OrdinalIgnoreCase)
            || Initials.Contains(text, StringComparison.OrdinalIgnoreCase);
    }
    public override string ToString() => Name;
}

public sealed record MassEditActionOption(string Key, string Label, bool RequiresValue = false)
{
    public override string ToString() => Label;
}

public sealed record WorkerNameSearchMatch(
    int WorkerUid,
    string WorkerName,
    string PictureFile,
    IReadOnlyList<string> Reasons)
{
    public override string ToString() => WorkerName;
}

public sealed record ExternalDataSetItem(string FileName, string FullPath)
{
    public override string ToString() => FileName;
}

public sealed class EditorViewModel : ViewModelBase
{
    private static readonly HashSet<string> SoloEditableTables = new(StringComparer.OrdinalIgnoreCase)
    {
        "tblTagTeam",
        "tblStable",
        "tblTitleLineage",
        "tblEvent",
        "tblTitleBelt",
        "tblContract",
        "tblTVShow",
        "tblGenerateName",
        "tblGenerateShow",
        "tblGenerateStable",
        "tblGenerateTeam",
        "tblGenerateTitle",
        "tblStartAway",
        "tblStartInjury",
        "tblStartingMorale",
        "tblStartStoryline",
        "tblAlternative",
        "tblTagTeamExperience",
        "tblAlliance",
        "tblAllianceMembership",
        "tblCommercialBrand",
        "tblCompanyRelationship",
        "tblHallOfFame",
        "tblHallOfImmortals",
        "tblEndOfYearAwards",
        "tblEndOfYearCompanyAwards",
        "tblBroadcaster",
        "tblBroadcastingAgreement",
        "tblPodcast",
        "tblNarrative",
        "tblChemistry",
        "tblCommentaryExperience",
        "tblExcursion",
        "tblGraduate",
        "tblScandal",
        "tblPodcastAgreement",
        "tblInjuryHistory",
        "tblMediaGroup",
        "tblCompanySponsorship",
        "tblWorkerRelationship",
        "tblTrainingFacility",
        "tblVenuesAndLocations",
        "tblMatchType",
        "tblFreePics",
        "tblShowHistory",
        "tblPower500",
        "tblOnThisDay",
        "tblTribute",
        "tblWrestlingMove",
        "tblMoveSet",
        "tblInjury",
        "tblMaskHairHistory",
        "tblGimmick"
    };


    private static readonly HashSet<string> HideCopyTables = new(StringComparer.OrdinalIgnoreCase)
    {
        "tblAllianceMembership", "tblBroadcasterChange", "tblBroadcastingAgreement",
        "tblChemistry", "tblCommentaryExperience", "tblCompanyRelationship",
        "tblEndOfYearAwards", "tblEndOfYearCompanyAwards", "tblEra", "tblExcursion",
        "tblFreePics", "tblGraduate", "tblHallOfImmortals", "tblHallOfFame",
        "tblInjuryHistory", "tblMaskHairHistory", "tblPictureChange", "tblPower500",
        "tblScandal", "tblStartAway", "tblStartInjury", "tblStartStoryline",
        "tblTagTeamExperience", "tblTitleLineage", "tblGenerateName", "tblWorkerRelationship"
    };

    private static readonly HashSet<string> HideExternalEditTables = new(StringComparer.OrdinalIgnoreCase)
    {
        "tblMediaGroup", "tblMoveSet"
    };

    private static readonly HashSet<string> HideAdvancedSearchTables = new(StringComparer.OrdinalIgnoreCase)
    {
        "tblAllianceMembership", "tblAlliance", "tblBroadcasterChange",
        "tblBroadcastingAgreement", "tblChemistry", "tblCommentaryExperience",
        "tblCompanyRelationship", "tblEndOfYearAwards", "tblEndOfYearCompanyAwards",
        "tblGraduate", "tblHallOfImmortals", "tblHallOfFame", "tblMediaGroup",
        "tblOnThisDay", "tblStartAway", "tblStartInjury", "tblStartStoryline",
        "tblTrainingFacility", "tblTribute"
    };

    private readonly EditorDatabaseService _databases;
    private readonly AccessDatabaseService _access;
    private readonly DiagnosticLog _log;
    private IReadOnlyList<EditorDatabase> _availableDatabases = Array.Empty<EditorDatabase>();
    private IReadOnlyList<string> _tables = Array.Empty<string>();
    private EditorDatabase? _selectedDatabase;
    private string? _selectedTable;
    private string _creationStatus = "";
    private string _inspectionStatus = "Create or select a database to begin.";

    public IReadOnlyList<EditorDatabase> AvailableDatabases { get => _availableDatabases; private set => Set(ref _availableDatabases, value); }
    public IReadOnlyList<string> Tables { get => _tables; private set => Set(ref _tables, value); }
    public EditorDatabase? SelectedDatabase
    {
        get => _selectedDatabase;
        set
        {
            if (Set(ref _selectedDatabase, value))
            {
                OnPropertyChanged(nameof(CanOpenDatabaseDetails));
                InspectSelectedDatabase();
            }
        }
    }

    private IReadOnlyList<EditorSection> _sections = Array.Empty<EditorSection>();
    private IReadOnlyList<string> _summary = Array.Empty<string>();
    private IReadOnlyList<EditorRecord> _records = Array.Empty<EditorRecord>();
    private EditorRecord[] _allRecords = Array.Empty<EditorRecord>();
    private bool _isWorkerSection;
    private bool _isCompanySection;
    private bool _isEditableSection;
    private string _search = "";
    private string _recordCount = "";

    public IReadOnlyList<EditorSection> Sections { get => _sections; private set => Set(ref _sections, value); }
    public IReadOnlyList<string> Summary { get => _summary; private set => Set(ref _summary, value); }
    public IReadOnlyList<EditorRecord> Records { get => _records; private set => Set(ref _records, value); }
    public bool IsWorkerSection { get => _isWorkerSection; private set => Set(ref _isWorkerSection, value); }
    public bool IsCompanySection { get => _isCompanySection; private set => Set(ref _isCompanySection, value); }
    public bool IsEditableSection { get => _isEditableSection; private set => Set(ref _isEditableSection, value); }
    public string RecordCount { get => _recordCount; private set => Set(ref _recordCount, value); }
    public string Search { get => _search; set { if (Set(ref _search, value)) Filter(); } }

    public string? SelectedTable
    {
        get => _selectedTable;
        set
        {
            if (Set(ref _selectedTable, value))
            {
                IsWorkerSection = string.Equals(value, "tblWorker", StringComparison.OrdinalIgnoreCase);
                IsCompanySection = string.Equals(value, "tblCompany", StringComparison.OrdinalIgnoreCase);
                IsEditableSection = IsWorkerSection || IsCompanySection
                    || (value is not null && SoloEditableTables.Contains(value));
                RefreshSectionCapabilitiesAndMassEdit();
                LoadRecords();
            }
        }
    }

    public void RunRecordSearch() => Filter();

    private void Filter()
    {
        Records = _allRecords.Where(x => x.MatchesSearch(Search)).ToArray();
        RecordCount = $"Displaying {Records.Count} of {_allRecords.Length} Items";
    }

    private void LoadRecords()
    {
        _allRecords = Array.Empty<EditorRecord>();
        try
        {
            if (SelectedDatabase is not null && SelectedTable is not null)
            {
                if (IsWorkerSection)
                    _allRecords = new WorkerGeneralDatabaseService(SelectedDatabase.DefaultDatabasePath)
                        .List().Select(w => new EditorRecord(w.Name, w.Uid)).ToArray();
                else if (IsCompanySection)
                    _allRecords = new CompanyGeneralDatabaseService(SelectedDatabase.DefaultDatabasePath)
                        .List().Select(c => new EditorRecord(c.Name, c.Uid) { Initials = c.Initials }).ToArray();
                else if (SoloEditableTables.Contains(SelectedTable))
                    _allRecords = LoadSoloTableRecords(SelectedDatabase.DefaultDatabasePath, SelectedTable);
                else
                    _allRecords = _access.ReadEditorSection(SelectedDatabase.DefaultDatabasePath, SelectedTable)
                        .Records.Select(name => new EditorRecord(name, null)).ToArray();
            }
        }
        catch (Exception ex) { InspectionStatus = ex.Message; _log.Write("Unable to read editor records", ex); }
        Filter();
    }

    private static EditorRecord[] LoadSoloTableRecords(string databasePath, string tableName)
    {
        var list = new List<EditorRecord>();
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = AccessDatabaseService.ValidateMdbPath(databasePath)
        };
        builder["Mode"] = "Read";

        using var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();

        if (tableName.Equals("tblTitleLineage", StringComparison.OrdinalIgnoreCase))
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT [RecordName], [Belt] FROM [tblTitleLineage] ORDER BY [RecordName]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var name = r.IsDBNull(0) ? "(Unnamed Reign)" : Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture) ?? "(Unnamed Reign)";
                var belt = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                list.Add(new EditorRecord(name, $"{belt}|{name}"));
            }
            return list.ToArray();
        }

        if (tableName.Equals("tblContract", StringComparison.OrdinalIgnoreCase))
        {
            var workerNames = new Dictionary<int, string>();
            using (var wCmd = connection.CreateCommand())
            {
                wCmd.CommandText = "SELECT [WorkerUID], [Name] FROM [tblWorker]";
                using var wr = wCmd.ExecuteReader();
                while (wr.Read())
                {
                    if (!wr.IsDBNull(0) && !wr.IsDBNull(1))
                        workerNames[Convert.ToInt32(wr.GetValue(0), CultureInfo.InvariantCulture)] =
                            Convert.ToString(wr.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                }
            }

            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT [UID], [Name], [Employee] FROM [tblContract] ORDER BY [Name]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var uid = r.IsDBNull(0) ? null : r.GetValue(0);
                var name = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                if (string.IsNullOrWhiteSpace(name) && !r.IsDBNull(2))
                {
                    var empUid = Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                    if (workerNames.TryGetValue(empUid, out var wn) && !string.IsNullOrWhiteSpace(wn))
                        name = wn;
                }
                if (string.IsNullOrWhiteSpace(name)) name = $"Contract #{uid}";
                list.Add(new EditorRecord(name, uid));
            }
            return list.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        if (tableName.Equals("tblGenerateName", StringComparison.OrdinalIgnoreCase))
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT [UID], [RecordName], [Name] FROM [tblGenerateName] ORDER BY [RecordName], [Name]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var uid = r.IsDBNull(0) ? null : r.GetValue(0);
                var recName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                var valName = r.IsDBNull(2) ? "" : Convert.ToString(r.GetValue(2), CultureInfo.InvariantCulture) ?? "";
                var display = !string.IsNullOrWhiteSpace(recName) ? recName
                    : !string.IsNullOrWhiteSpace(valName) ? valName
                    : $"(Unnamed #{uid})";
                list.Add(new EditorRecord(display, uid));
            }
            return list.ToArray();
        }

        if (tableName.Equals("tblGenerateShow", StringComparison.OrdinalIgnoreCase)
            || tableName.Equals("tblGenerateStable", StringComparison.OrdinalIgnoreCase)
            || tableName.Equals("tblGenerateTeam", StringComparison.OrdinalIgnoreCase))
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT [Name] FROM [{tableName}] ORDER BY [Name]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var name = r.IsDBNull(0) ? "" : Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture) ?? "";
                if (!string.IsNullOrWhiteSpace(name))
                    list.Add(new EditorRecord(name, name));
            }
            return list.ToArray();
        }

        if (tableName.Equals("tblFreePics", StringComparison.OrdinalIgnoreCase))
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT [Picture] FROM [tblFreePics] ORDER BY [Picture]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var pic = r.IsDBNull(0) ? "" : Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture) ?? "";
                if (!string.IsNullOrWhiteSpace(pic))
                    list.Add(new EditorRecord(pic, pic));
            }
            return list.ToArray();
        }

        if (tableName.Equals("tblGenerateTitle", StringComparison.OrdinalIgnoreCase))
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT [TitleName] FROM [tblGenerateTitle] ORDER BY [TitleName]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var name = r.IsDBNull(0) ? "" : Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture) ?? "";
                if (!string.IsNullOrWhiteSpace(name))
                    list.Add(new EditorRecord(name, name));
            }
            return list.ToArray();
        }

        if (tableName.Equals("tblStartAway", StringComparison.OrdinalIgnoreCase)
            || tableName.Equals("tblStartInjury", StringComparison.OrdinalIgnoreCase)
            || tableName.Equals("tblChemistry", StringComparison.OrdinalIgnoreCase)
            || tableName.Equals("tblCommentaryExperience", StringComparison.OrdinalIgnoreCase))
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT [Record Name] FROM [{tableName}] ORDER BY [Record Name]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var name = r.IsDBNull(0) ? "" : Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture) ?? "";
                if (!string.IsNullOrWhiteSpace(name))
                    list.Add(new EditorRecord(name, name));
            }
            return list.ToArray();
        }

        if (tableName.Equals("tblAlternative", StringComparison.OrdinalIgnoreCase))
        {
            var colNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var schemaCmd = connection.CreateCommand())
            {
                schemaCmd.CommandText = "SELECT TOP 1 * FROM [tblAlternative]";
                using var sr = schemaCmd.ExecuteReader(System.Data.CommandBehavior.SchemaOnly);
                for (int i = 0; i < sr.FieldCount; i++)
                    colNames.Add(sr.GetName(i));
            }

            var altKeyCol = colNames.Contains("UID") ? "UID" : "WorkerUID";
            var hasRecordName = colNames.Contains("RecordName");
            var altNameCol = colNames.Contains("Name") ? "Name" : colNames.Contains("AltName") ? "AltName" : altKeyCol;

            using var cmd = connection.CreateCommand();
            cmd.CommandText = hasRecordName
                ? $"SELECT [{altKeyCol}], [RecordName], [{altNameCol}] FROM [tblAlternative] ORDER BY [RecordName], [{altNameCol}]"
                : $"SELECT [{altKeyCol}], [{altNameCol}] FROM [tblAlternative] ORDER BY [{altNameCol}]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var keyVal = r.IsDBNull(0) ? null : r.GetValue(0);
                var recName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                var altName = hasRecordName && !r.IsDBNull(2)
                    ? Convert.ToString(r.GetValue(2), CultureInfo.InvariantCulture) ?? ""
                    : "";
                var display = !string.IsNullOrWhiteSpace(recName) ? recName
                    : !string.IsNullOrWhiteSpace(altName) ? altName
                    : $"Alter Ego #{keyVal}";
                list.Add(new EditorRecord(display, keyVal));
            }
            return list.ToArray();
        }

        if (tableName.Equals("tblTagTeamExperience", StringComparison.OrdinalIgnoreCase))
        {
            var workerNames = new Dictionary<int, string>();
            using (var wCmd = connection.CreateCommand())
            {
                wCmd.CommandText = "SELECT [WorkerUID], [Name] FROM [tblWorker]";
                using var wr = wCmd.ExecuteReader();
                while (wr.Read())
                {
                    if (!wr.IsDBNull(0) && !wr.IsDBNull(1))
                        workerNames[Convert.ToInt32(wr.GetValue(0), CultureInfo.InvariantCulture)] =
                            Convert.ToString(wr.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                }
            }

            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT [Worker1], [Worker2], [Experience] FROM [tblTagTeamExperience]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0) || r.IsDBNull(1)) continue;
                var w1 = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var w2 = Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                var exp = r.IsDBNull(2) ? 0 : (int)Math.Round(Convert.ToDecimal(r.GetValue(2), CultureInfo.InvariantCulture));
                var n1 = workerNames.TryGetValue(w1, out var s1) && !string.IsNullOrWhiteSpace(s1) ? s1 : $"Worker #{w1}";
                var n2 = workerNames.TryGetValue(w2, out var s2) && !string.IsNullOrWhiteSpace(s2) ? s2 : $"Worker #{w2}";
                list.Add(new EditorRecord($"{n1} & {n2} ({exp}%)", $"{w1}|{w2}"));
            }
            return list.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        if (tableName.Equals("tblAllianceMembership", StringComparison.OrdinalIgnoreCase))
        {
            var allianceNames = new Dictionary<int, string>();
            using (var aCmd = connection.CreateCommand())
            {
                aCmd.CommandText = "SELECT [UID], [Name] FROM [tblAlliance]";
                using var ar = aCmd.ExecuteReader();
                while (ar.Read())
                {
                    if (!ar.IsDBNull(0) && !ar.IsDBNull(1))
                        allianceNames[Convert.ToInt32(ar.GetValue(0), CultureInfo.InvariantCulture)] =
                            Convert.ToString(ar.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                }
            }

            var companyNames = new Dictionary<int, string>();
            using (var cCmd = connection.CreateCommand())
            {
                cCmd.CommandText = "SELECT [FedUID], [Name] FROM [tblCompany]";
                using var cr = cCmd.ExecuteReader();
                while (cr.Read())
                {
                    if (!cr.IsDBNull(0) && !cr.IsDBNull(1))
                        companyNames[Convert.ToInt32(cr.GetValue(0), CultureInfo.InvariantCulture)] =
                            Convert.ToString(cr.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                }
            }

            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT [UID], [RecordName], [AllianceUID], [FedUID] FROM [tblAllianceMembership] ORDER BY [RecordName]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var uid = r.IsDBNull(0) ? null : r.GetValue(0);
                var recName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                if (string.IsNullOrWhiteSpace(recName))
                {
                    var aUid = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                    var cUid = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3), CultureInfo.InvariantCulture);
                    var aName = allianceNames.TryGetValue(aUid, out var an) && !string.IsNullOrWhiteSpace(an) ? an : $"Alliance #{aUid}";
                    var cName = companyNames.TryGetValue(cUid, out var cn) && !string.IsNullOrWhiteSpace(cn) ? cn : $"Company #{cUid}";
                    recName = $"{aName} - {cName}";
                }
                list.Add(new EditorRecord(recName, uid));
            }
            return list.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        if (tableName.Equals("tblCompanyRelationship", StringComparison.OrdinalIgnoreCase))
        {
            var companyNames = new Dictionary<int, string>();
            using (var cCmd = connection.CreateCommand())
            {
                cCmd.CommandText = "SELECT [FedUID], [Name] FROM [tblCompany]";
                using var cr = cCmd.ExecuteReader();
                while (cr.Read())
                {
                    if (!cr.IsDBNull(0) && !cr.IsDBNull(1))
                        companyNames[Convert.ToInt32(cr.GetValue(0), CultureInfo.InvariantCulture)] =
                            Convert.ToString(cr.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                }
            }

            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT [UID], [RecordName], [FedUID1], [FedUID2] FROM [tblCompanyRelationship] ORDER BY [RecordName]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var uid = r.IsDBNull(0) ? null : r.GetValue(0);
                var recName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                if (string.IsNullOrWhiteSpace(recName))
                {
                    var f1 = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                    var f2 = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3), CultureInfo.InvariantCulture);
                    var n1 = companyNames.TryGetValue(f1, out var s1) && !string.IsNullOrWhiteSpace(s1) ? s1 : $"Company #{f1}";
                    var n2 = companyNames.TryGetValue(f2, out var s2) && !string.IsNullOrWhiteSpace(s2) ? s2 : $"Company #{f2}";
                    recName = $"{n1} & {n2}";
                }
                list.Add(new EditorRecord(recName, uid));
            }
            return list.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        if (tableName.Equals("tblEndOfYearAwards", StringComparison.OrdinalIgnoreCase))
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT [AwardsYear] FROM [tblEndOfYearAwards] ORDER BY [AwardsYear] DESC";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var year = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                list.Add(new EditorRecord($"Global End of Year Awards — {year}", year));
            }
            return list.ToArray();
        }

        if (tableName.Equals("tblPower500", StringComparison.OrdinalIgnoreCase))
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT [RankingYear], COUNT(*) FROM [tblPower500] GROUP BY [RankingYear] ORDER BY [RankingYear] DESC";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var year = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var count = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                list.Add(new EditorRecord($"Power 500 — {year} ({count} ranked)", year));
            }
            return list.ToArray();
        }

        if (tableName.Equals("tblEndOfYearCompanyAwards", StringComparison.OrdinalIgnoreCase))
        {
            var companyNames = new Dictionary<int, string>();
            using (var cCmd = connection.CreateCommand())
            {
                cCmd.CommandText = "SELECT [FedUID], [Name] FROM [tblCompany]";
                using var cr = cCmd.ExecuteReader();
                while (cr.Read())
                {
                    if (!cr.IsDBNull(0) && !cr.IsDBNull(1))
                        companyNames[Convert.ToInt32(cr.GetValue(0), CultureInfo.InvariantCulture)] =
                            Convert.ToString(cr.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                }
            }

            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT [RecordName], [FedUID], [AwardsYear] FROM [tblEndOfYearCompanyAwards] ORDER BY [AwardsYear] DESC, [RecordName]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var recName = r.IsDBNull(0) ? "" : Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture) ?? "";
                var fedUid = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                var year = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                var comp = companyNames.TryGetValue(fedUid, out var cn) && !string.IsNullOrWhiteSpace(cn) ? cn : $"Company #{fedUid}";
                var display = !string.IsNullOrWhiteSpace(recName) ? recName : $"{comp} — {year} Awards";
                list.Add(new EditorRecord(display, $"{fedUid}|{year}|{recName}"));
            }
            return list.ToArray();
        }

        if (tableName.Equals("tblStartingMorale", StringComparison.OrdinalIgnoreCase))
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT [UID], [Record Name] FROM [tblStartingMorale] ORDER BY [Record Name]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var uid = r.IsDBNull(0) ? null : r.GetValue(0);
                var name = r.IsDBNull(1) ? $"(Morale #{uid})" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"(Morale #{uid})";
                list.Add(new EditorRecord(name, uid));
            }
            return list.ToArray();
        }

        if (tableName.Equals("tblStartStoryline", StringComparison.OrdinalIgnoreCase))
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT [UID], [StorylineName] FROM [tblStartStoryline] ORDER BY [StorylineName]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var uid = r.IsDBNull(0) ? null : r.GetValue(0);
                var name = r.IsDBNull(1) ? $"(Storyline #{uid})" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"(Storyline #{uid})";
                list.Add(new EditorRecord(name, uid));
            }
            return list.ToArray();
        }

        var (keyCol, nameCol) = tableName.ToLowerInvariant() switch
        {
            "tbltitlebelt" => ("UID", "TitleName"),
            "tblevent" => ("UID", "Name"),
            "tbltvshow" => ("UID", "Name"),
            "tbltagteam" => ("UID", "Name"),
            "tblstable" => ("UID", "Name"),
            "tblalliance" => ("UID", "Name"),
            "tblcommercialbrand" => ("UID", "Name"),
            "tblhalloffame" => ("UID", "RecordName"),
            "tblhallofimmortals" => ("UID", "RecordName"),
            "tblbroadcaster" => ("UID", "Name"),
            "tblbroadcastingagreement" => ("UID", "RecordName"),
            "tblpodcast" => ("UID", "Name"),
            "tblnarrative" => ("UID", "NarrativeName"),
            "tblexcursion" => ("UID", "Record Name"),
            "tblgraduate" => ("UID", "Record Name"),
            "tblinjuryhistory" => ("UID", "Record Name"),
            "tblmediagroup" => ("UID", "Name"),
            "tbltrainingfacility" => ("UID", "Name"),
            "tblvenuesandlocations" => ("UID", "RecordName"),
            "tblmatchtype" => ("UID", "RecordName"),
            "tblshowhistory" => ("UID", "RecordName"),
            "tblonthisday" => ("UID", "RecordName"),
            "tbltribute" => ("UID", "Name"),
            "tblwrestlingmove" => ("UID", "MoveName"),
            _ => ("UID", "Name")
        };

        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = $"SELECT [{keyCol}], [{nameCol}] FROM [{tableName}] ORDER BY [{nameCol}]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var uid = r.IsDBNull(0) ? null : r.GetValue(0);
                var name = r.IsDBNull(1) ? $"(Unnamed #{uid})" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"(Unnamed #{uid})";
                list.Add(new EditorRecord(name, uid));
            }
        }

        return list.ToArray();
    }

    public void RefreshWorkerRecords()
    {
        if (!IsWorkerSection || SelectedDatabase is null) return;
        LoadRecords();
        Summary = Sections.Select(s => $"{s.Name}: {_access.CountEditorSection(SelectedDatabase.DefaultDatabasePath, s.Table):N0} Items").ToArray();
    }

    public void RefreshCompanyRecords()
    {
        if (!IsCompanySection || SelectedDatabase is null) return;
        LoadRecords();
        Summary = Sections.Select(s => $"{s.Name}: {_access.CountEditorSection(SelectedDatabase.DefaultDatabasePath, s.Table):N0} Items").ToArray();
    }

    public void RefreshCurrentSectionRecords()
    {
        if (SelectedDatabase is null) return;
        LoadRecords();
        Summary = Sections.Select(s => $"{s.Name}: {_access.CountEditorSection(SelectedDatabase.DefaultDatabasePath, s.Table):N0} Items").ToArray();
    }

    public bool CanOpenDatabaseDetails => SelectedDatabase is not null;
    public Action? OpenDatabaseDetails { get; set; }
    public Action<object?>? OpenWorker { get; set; }
    public Action<object?>? OpenCompany { get; set; }
    public Action<string, object?>? OpenSectionRecord { get; set; }
    public void SetWorkerError(string message) => InspectionStatus = message;

    public string CreationStatus { get => _creationStatus; private set => Set(ref _creationStatus, value); }
    public string InspectionStatus { get => _inspectionStatus; private set => Set(ref _inspectionStatus, value); }
    public ICommand DatabaseDetailsCommand { get; }
    public ICommand CreateDatabaseCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand DiagnosticsCommand { get; }

    public EditorViewModel(Func<EditorDatabase?> createDatabase, ICommand back, ICommand diagnostics,
        EditorDatabaseService databases, AccessDatabaseService access, DiagnosticLog log)
    {
        _databases = databases;
        _access = access;
        _log = log;
        BackCommand = back;
        DiagnosticsCommand = diagnostics;
        RefreshCommand = new RelayCommand(() => RefreshDatabases());
        DatabaseDetailsCommand = new RelayCommand(() => OpenDatabaseDetails?.Invoke());
        CreateDatabaseCommand = new RelayCommand(() =>
        {
            var created = createDatabase();
            if (created is null) return;
            CreationStatus = $"Database created: {created.Name}";
            RefreshDatabases(created.FolderPath);
        });
    }

    public void RefreshDatabases(string? preferredPath = null)
    {
        preferredPath ??= SelectedDatabase?.FolderPath;
        try
        {
            AvailableDatabases = _databases.ListDatabases();
            var selected = AvailableDatabases.FirstOrDefault(d =>
                string.Equals(d.FolderPath, preferredPath, StringComparison.OrdinalIgnoreCase))
                ?? AvailableDatabases.FirstOrDefault();
            if (Equals(SelectedDatabase, selected)) InspectSelectedDatabase();
            else SelectedDatabase = selected;
        }
        catch (Exception ex)
        {
            AvailableDatabases = Array.Empty<EditorDatabase>();
            SelectedDatabase = null;
            InspectionStatus = "Could not list installed databases: " + ex.Message;
            _log.Write("Unable to list editor databases", ex);
        }
    }

    private void InspectSelectedDatabase()
    {
        SelectedTable = null;
        Tables = Array.Empty<string>();
        Sections = Array.Empty<EditorSection>();
        Summary = Array.Empty<string>();
        if (SelectedDatabase is not EditorDatabase database)
        {
            InspectionStatus = "Create or select a database to begin.";
            return;
        }

        try
        {
            var inspection = _access.Inspect(database.DefaultDatabasePath);
            Tables = inspection.Tables;
            Sections = EditorSectionCatalog.ForTables(Tables);
            Summary = Sections.Select(s => $"{s.Name}: {_access.CountEditorSection(database.DefaultDatabasePath, s.Table):N0} Items").ToArray();
            LoadWhiteboardNotes();
            InspectionStatus = "Select a section to browse records.";
            SelectedTable = EditorSectionCatalog.DefaultTable(Sections);
        }
        catch (Exception ex)
        {
            InspectionStatus = "Unable to inspect database: " + ex.Message;
            _log.Write("Unable to inspect editor database", ex);
        }
    }

    // ==================== WHITEBOARD NOTES (PER DATABASE) ====================
    private string _whiteboardNotes = "";
    private string _whiteboardStatus = "";

    public string WhiteboardNotes
    {
        get => _whiteboardNotes;
        set
        {
            if (Set(ref _whiteboardNotes, value ?? ""))
                WhiteboardStatus = "Unsaved changes";
        }
    }

    public string WhiteboardStatus
    {
        get => _whiteboardStatus;
        private set => Set(ref _whiteboardStatus, value);
    }

    private string? GetWhiteboardPath() =>
        SelectedDatabase is null || string.IsNullOrWhiteSpace(SelectedDatabase.FolderPath)
            ? null
            : Path.Combine(SelectedDatabase.FolderPath, "whiteboard.txt");

    public void LoadWhiteboardNotes()
    {
        var path = GetWhiteboardPath();
        if (path is null || !File.Exists(path))
        {
            _whiteboardNotes = "";
            OnPropertyChanged(nameof(WhiteboardNotes));
            WhiteboardStatus = SelectedDatabase is null ? "" : "Ready";
            return;
        }
        try
        {
            _whiteboardNotes = File.ReadAllText(path);
            OnPropertyChanged(nameof(WhiteboardNotes));
            WhiteboardStatus = "Loaded";
        }
        catch (Exception ex)
        {
            WhiteboardStatus = "Load failed: " + ex.Message;
        }
    }

    public void SaveWhiteboardNotes()
    {
        var path = GetWhiteboardPath();
        if (path is null) return;
        try
        {
            File.WriteAllText(path, _whiteboardNotes ?? "");
            WhiteboardStatus = $"Saved ({DateTime.Now:HH:mm:ss})";
        }
        catch (Exception ex)
        {
            WhiteboardStatus = "Save failed: " + ex.Message;
        }
    }

    public void SelectSectionBySummaryIndex(int index)
    {
        if (index >= 0 && index < Sections.Count)
            SelectedTable = Sections[index].Table;
    }

    // ==================== BULK DELETE & COPY ====================
    public bool DeleteSelectedRecords(IReadOnlyList<EditorRecord> selected)
    {
        if (SelectedDatabase is null || string.IsNullOrWhiteSpace(SelectedTable) || selected.Count == 0)
            return false;

        var table = SelectedTable;
        var sectionName = Sections.FirstOrDefault(s => string.Equals(s.Table, table, StringComparison.OrdinalIgnoreCase))?.Name ?? table;
        if (!PwrMessageBox.Confirm($"Delete {selected.Count} selected item{(selected.Count == 1 ? "" : "s")} from {sectionName} permanently?", "Delete Item(s)"))
            return false;

        try
        {
            using var conn = OpenEditorConnection(SelectedDatabase.DefaultDatabasePath, readOnly: false);
            var keyCol = ResolveTableKeyColumn(conn, table);
            var deleted = 0;

            foreach (var rec in selected)
            {
                if (rec.WorkerUid is null) continue;
                if (string.Equals(table, "tblTagTeamExperience", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = Convert.ToString(rec.WorkerUid, CultureInfo.InvariantCulture)?.Split('|');
                    if (parts is { Length: 2 }
                        && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var w1)
                        && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var w2))
                    {
                        using var cmd = conn.CreateCommand();
                        cmd.CommandText = "DELETE FROM [tblTagTeamExperience] WHERE [Worker1] = ? AND [Worker2] = ?";
                        cmd.Parameters.Add("@p1", OleDbType.Integer).Value = w1;
                        cmd.Parameters.Add("@p2", OleDbType.Integer).Value = w2;
                        deleted += cmd.ExecuteNonQuery();
                    }
                    continue;
                }

                DeleteChildRowsIfNeeded(conn, table, rec.WorkerUid);

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = $"DELETE FROM [{table}] WHERE [{keyCol}] = ?";
                    AddKeyParameter(cmd, rec.WorkerUid);
                    deleted += cmd.ExecuteNonQuery();
                }
            }

            RefreshCurrentSectionRecords();
            InspectionStatus = $"Deleted {deleted} item{(deleted == 1 ? "" : "s")} from {sectionName}.";
            return true;
        }
        catch (Exception ex)
        {
            InspectionStatus = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete selected item(s).\n\n" + ex.Message, "Delete Item(s)");
            return false;
        }
    }

    public bool CopySelectedRecords(IReadOnlyList<EditorRecord> selected)
    {
        if (SelectedDatabase is null || string.IsNullOrWhiteSpace(SelectedTable) || selected.Count == 0)
            return false;

        var table = SelectedTable;
        if (string.Equals(table, "tblScandal", StringComparison.OrdinalIgnoreCase))
            return false;

        if (string.Equals(table, "tblTagTeamExperience", StringComparison.OrdinalIgnoreCase))
        {
            PwrMessageBox.ShowWarning("Tag Team Experience pairs must be unique and cannot be duplicated.", "Copy Items");
            return false;
        }

        var sectionName = Sections.FirstOrDefault(s => string.Equals(s.Table, table, StringComparison.OrdinalIgnoreCase))?.Name ?? table;

        try
        {
            using var conn = OpenEditorConnection(SelectedDatabase.DefaultDatabasePath, readOnly: false);

            if (string.Equals(table, "tblPower500", StringComparison.OrdinalIgnoreCase))
            {
                var copiedYears = 0;
                foreach (var rec in selected)
                {
                    if (rec.WorkerUid is null || !int.TryParse(Convert.ToString(rec.WorkerUid, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var srcYear))
                        continue;
                    var nextYear = NextIntKey(conn, "tblPower500", "RankingYear");
                    if (nextYear < 1900) nextYear = srcYear + 1;
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = "INSERT INTO [tblPower500] ([RankingYear], [RankingPosition], [WorkerUID]) SELECT ?, [RankingPosition], [WorkerUID] FROM [tblPower500] WHERE [RankingYear] = ?";
                    cmd.Parameters.Add("@p1", OleDbType.Integer).Value = nextYear;
                    cmd.Parameters.Add("@p2", OleDbType.Integer).Value = srcYear;
                    cmd.ExecuteNonQuery();
                    copiedYears++;
                }
                RefreshCurrentSectionRecords();
                InspectionStatus = $"Copied {copiedYears} Power 500 year{(copiedYears == 1 ? "" : "s")}.";
                return copiedYears > 0;
            }

            var keyCol = ResolveTableKeyColumn(conn, table);
            var schemaCols = ReadTableSchema(conn, table);
            var copied = 0;

            foreach (var rec in selected)
            {
                if (rec.WorkerUid is null) continue;
                var rowValues = ReadSingleRow(conn, table, keyCol, rec.WorkerUid);
                if (rowValues is null) continue;

                var newKeyObj = ComputeCopiedKey(conn, table, keyCol, schemaCols, rec.WorkerUid);
                var nameCol = ResolveDisplayNameColumn(schemaCols, keyCol);

                var insertCols = new List<string>();
                var insertVals = new List<object>();

                foreach (var col in schemaCols)
                {
                    if (col.IsAutoIncrement) continue;
                    object val = rowValues.TryGetValue(col.Name, out var existing) ? existing : DBNull.Value;

                    if (string.Equals(col.Name, keyCol, StringComparison.OrdinalIgnoreCase))
                    {
                        val = newKeyObj;
                    }
                    else if (nameCol is not null && string.Equals(col.Name, nameCol, StringComparison.OrdinalIgnoreCase) && val is string strVal)
                    {
                        val = MakeCopyLabel(strVal, col.MaxLength);
                    }

                    insertCols.Add(col.Name);
                    insertVals.Add(val ?? DBNull.Value);
                }

                var colSql = string.Join(", ", insertCols.Select(c => $"[{c}]"));
                var paramSql = string.Join(", ", Enumerable.Repeat("?", insertCols.Count));
                using (var ins = conn.CreateCommand())
                {
                    ins.CommandText = $"INSERT INTO [{table}] ({colSql}) VALUES ({paramSql})";
                    for (var i = 0; i < insertVals.Count; i++)
                    {
                        var v = insertVals[i];
                        var p = ins.Parameters.Add($"@p{i}", InferOleDbType(v));
                        p.Value = v is DateTime dt ? dt : (v ?? DBNull.Value);
                    }
                    ins.ExecuteNonQuery();
                }

                if (string.Equals(table, "tblMoveSet", StringComparison.OrdinalIgnoreCase)
                    && rec.WorkerUid is int srcSetId && newKeyObj is int dstSetId)
                {
                    CopyMoveSetArsenal(conn, srcSetId, dstSetId);
                }

                copied++;
            }

            RefreshCurrentSectionRecords();
            InspectionStatus = $"Copied {copied} item{(copied == 1 ? "" : "s")} in {sectionName}.";
            return copied > 0;
        }
        catch (Exception ex)
        {
            InspectionStatus = "Copy failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to copy selected item(s).\n\n" + ex.Message, "Copy Items");
            return false;
        }
    }

    private sealed record ColumnMeta(string Name, Type DataType, int MaxLength, bool IsAutoIncrement, bool IsKey);

    private static List<ColumnMeta> ReadTableSchema(OleDbConnection conn, string table)
    {
        var list = new List<ColumnMeta>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT TOP 1 * FROM [{table}]";
        using var r = cmd.ExecuteReader(CommandBehavior.SchemaOnly | CommandBehavior.KeyInfo);
        var dt = r.GetSchemaTable();
        if (dt is null) return list;
        foreach (DataRow row in dt.Rows)
        {
            var name = Convert.ToString(row["ColumnName"], CultureInfo.InvariantCulture) ?? "";
            var type = row["DataType"] as Type ?? typeof(object);
            var size = row["ColumnSize"] is int sz ? sz : 255;
            var autoInc = row.Table.Columns.Contains("IsAutoIncrement") && row["IsAutoIncrement"] is bool b1 && b1;
            var isKey = row.Table.Columns.Contains("IsKey") && row["IsKey"] is bool b2 && b2;
            list.Add(new ColumnMeta(name, type, size, autoInc, isKey));
        }
        return list;
    }

    private static string ResolveTableKeyColumn(OleDbConnection conn, string table)
    {
        if (string.Equals(table, "tblWorker", StringComparison.OrdinalIgnoreCase)) return "WorkerUID";
        if (string.Equals(table, "tblCompany", StringComparison.OrdinalIgnoreCase)) return "FedUID";
        if (string.Equals(table, "tblPower500", StringComparison.OrdinalIgnoreCase)) return "RankingYear";
        if (string.Equals(table, "tblEndOfYearAwards", StringComparison.OrdinalIgnoreCase)) return "AwardsYear";
        if (string.Equals(table, "tblEndOfYearCompanyAwards", StringComparison.OrdinalIgnoreCase)) return "RecordName";
        if (string.Equals(table, "tblTitleLineage", StringComparison.OrdinalIgnoreCase)) return "RecordName";
        if (string.Equals(table, "tblGenerateTitle", StringComparison.OrdinalIgnoreCase)) return "TitleName";
        if (string.Equals(table, "tblFreePics", StringComparison.OrdinalIgnoreCase)) return "Picture";
        if (string.Equals(table, "tblStartAway", StringComparison.OrdinalIgnoreCase)
            || string.Equals(table, "tblStartInjury", StringComparison.OrdinalIgnoreCase)) return "Record Name";
        if (string.Equals(table, "tblGenerateShow", StringComparison.OrdinalIgnoreCase)
            || string.Equals(table, "tblGenerateStable", StringComparison.OrdinalIgnoreCase)
            || string.Equals(table, "tblGenerateTeam", StringComparison.OrdinalIgnoreCase)) return "Name";

        var cols = ReadTableSchema(conn, table);
        foreach (var preferred in new[] { "UID", "WorkerUID", "FedUID", "RecordName", "Record Name", "Name" })
        {
            var match = cols.FirstOrDefault(c => string.Equals(c.Name, preferred, StringComparison.OrdinalIgnoreCase));
            if (match is not null) return match.Name;
        }
        return cols.FirstOrDefault(c => c.IsKey)?.Name ?? cols.FirstOrDefault()?.Name ?? "UID";
    }

    private static string? ResolveDisplayNameColumn(List<ColumnMeta> cols, string keyCol)
    {
        foreach (var preferred in new[] { "Record Name", "RecordName", "Name", "MoveName", "InjuryName", "StorylineName", "TitleName", "ShowName", "TributeName", "EventName", "Picture" })
        {
            var m = cols.FirstOrDefault(c => string.Equals(c.Name, preferred, StringComparison.OrdinalIgnoreCase) && c.DataType == typeof(string));
            if (m is not null) return m.Name;
        }
        return cols.FirstOrDefault(c => c.DataType == typeof(string) && !string.Equals(c.Name, keyCol, StringComparison.OrdinalIgnoreCase))?.Name;
    }

    private static Dictionary<string, object>? ReadSingleRow(OleDbConnection conn, string table, string keyCol, object keyVal)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT * FROM [{table}] WHERE [{keyCol}] = ?";
        AddKeyParameter(cmd, keyVal);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        var dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < r.FieldCount; i++)
            dict[r.GetName(i)] = r.IsDBNull(i) ? DBNull.Value : r.GetValue(i);
        return dict;
    }

    private static object ComputeCopiedKey(OleDbConnection conn, string table, string keyCol, List<ColumnMeta> cols, object srcKey)
    {
        var keyMeta = cols.FirstOrDefault(c => string.Equals(c.Name, keyCol, StringComparison.OrdinalIgnoreCase));
        if (keyMeta is not null && keyMeta.DataType == typeof(string))
        {
            var baseStr = Convert.ToString(srcKey, CultureInfo.InvariantCulture) ?? "Item";
            var candidate = MakeCopyLabel(baseStr, keyMeta.MaxLength);
            var suffix = 2;
            while (KeyExists(conn, table, keyCol, candidate))
                candidate = MakeCopyLabel($"{baseStr} ({suffix++})", keyMeta.MaxLength, appendCopyWord: false);
            return candidate;
        }
        return NextIntKey(conn, table, keyCol);
    }

    private static bool KeyExists(OleDbConnection conn, string table, string keyCol, object keyVal)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM [{table}] WHERE [{keyCol}] = ?";
        AddKeyParameter(cmd, keyVal);
        var v = cmd.ExecuteScalar();
        return v is not null && v != DBNull.Value && Convert.ToInt32(v, CultureInfo.InvariantCulture) > 0;
    }

    private static int NextIntKey(OleDbConnection conn, string table, string keyCol)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT MAX([{keyCol}]) FROM [{table}]";
        var v = cmd.ExecuteScalar();
        return v is null || v == DBNull.Value ? 1 : Convert.ToInt32(v, CultureInfo.InvariantCulture) + 1;
    }

    private static string MakeCopyLabel(string original, int maxLength, bool appendCopyWord = true)
    {
        var suffix = appendCopyWord ? " (Copy)" : "";
        var trimmed = (original ?? "").Trim();
        var combined = trimmed + suffix;
        if (maxLength > 0 && maxLength < 4000 && combined.Length > maxLength)
        {
            var keep = Math.Max(1, maxLength - suffix.Length);
            combined = trimmed[..Math.Min(trimmed.Length, keep)] + suffix;
        }
        return combined;
    }

    private static void DeleteChildRowsIfNeeded(OleDbConnection conn, string table, object keyVal)
    {
        void TryDelete(string childTable, string fkCol)
        {
            try
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = $"DELETE FROM [{childTable}] WHERE [{fkCol}] = ?";
                AddKeyParameter(cmd, keyVal);
                cmd.ExecuteNonQuery();
            }
            catch { }
        }

        if (string.Equals(table, "tblMoveSet", StringComparison.OrdinalIgnoreCase))
            TryDelete("tblMoveSetArsenal", "MoveSetID");
        else if (string.Equals(table, "tblShowHistory", StringComparison.OrdinalIgnoreCase))
        {
            TryDelete("tblMatchHistory", "ShowUID");
            TryDelete("tblAngleHistory", "ShowUID");
            TryDelete("tblBroadcastHistory", "ShowUID");
        }
        else if (string.Equals(table, "tblWorker", StringComparison.OrdinalIgnoreCase))
        {
            TryDelete("tblWorkerSkills", "WorkerUID");
            TryDelete("tblWorkerPopularity", "WorkerUID");
            TryDelete("tblWorkerPersonality", "WorkerUID");
        }
    }

    private static void CopyMoveSetArsenal(OleDbConnection conn, int srcSetId, int dstSetId)
    {
        var rows = new List<(int MoveId, byte FinisherType)>();
        using (var rCmd = conn.CreateCommand())
        {
            rCmd.CommandText = "SELECT [WrestlingMoveID], [FinisherType] FROM [tblMoveSetArsenal] WHERE [MoveSetID] = ?";
            rCmd.Parameters.Add("@p1", OleDbType.Integer).Value = srcSetId;
            using var r = rCmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var mId = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var fType = r.IsDBNull(1) ? (byte)0 : Convert.ToByte(r.GetValue(1), CultureInfo.InvariantCulture);
                rows.Add((mId, fType));
            }
        }
        var nextUid = NextIntKey(conn, "tblMoveSetArsenal", "UID");
        foreach (var (moveId, finType) in rows)
        {
            using var iCmd = conn.CreateCommand();
            iCmd.CommandText = "INSERT INTO [tblMoveSetArsenal] ([UID], [MoveSetID], [WrestlingMoveID], [FinisherType]) VALUES (?, ?, ?, ?)";
            iCmd.Parameters.Add("@p1", OleDbType.Integer).Value = nextUid++;
            iCmd.Parameters.Add("@p2", OleDbType.Integer).Value = dstSetId;
            iCmd.Parameters.Add("@p3", OleDbType.Integer).Value = moveId;
            iCmd.Parameters.Add("@p4", OleDbType.UnsignedTinyInt).Value = finType;
            iCmd.ExecuteNonQuery();
        }
    }

    private static void AddKeyParameter(OleDbCommand cmd, object keyVal)
    {
        if (keyVal is int i) cmd.Parameters.Add("@k", OleDbType.Integer).Value = i;
        else if (keyVal is long l) cmd.Parameters.Add("@k", OleDbType.Integer).Value = (int)l;
        else if (keyVal is short s) cmd.Parameters.Add("@k", OleDbType.SmallInt).Value = s;
        else cmd.Parameters.Add("@k", OleDbType.VarWChar).Value = Convert.ToString(keyVal, CultureInfo.InvariantCulture) ?? "";
    }

    private static OleDbType InferOleDbType(object? value) => value switch
    {
        null or DBNull => OleDbType.VarWChar,
        bool => OleDbType.Boolean,
        byte => OleDbType.UnsignedTinyInt,
        short => OleDbType.SmallInt,
        int => OleDbType.Integer,
        long => OleDbType.BigInt,
        float => OleDbType.Single,
        double => OleDbType.Double,
        decimal => OleDbType.Currency,
        DateTime => OleDbType.Date,
        string s when s.Length > 255 => OleDbType.LongVarWChar,
        _ => OleDbType.VarWChar
    };

    private static OleDbConnection OpenEditorConnection(string dbPath, bool readOnly)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = dbPath
        };
        if (readOnly) builder["Mode"] = "Read";
        var conn = new OleDbConnection(builder.ConnectionString);
        conn.Open();
        return conn;
    }


    // ==================== PER-SECTION BUTTON VISIBILITY & MASS EDIT ====================
    private bool _canCopyInSection;
    private bool _canExternalEditInSection;
    private bool _canAdvancedSearchInSection;
    private IReadOnlyList<MassEditActionOption> _massEditActions = Array.Empty<MassEditActionOption>();
    private MassEditActionOption? _selectedMassEditAction;
    private IReadOnlyList<WorkerOption> _massEditValues = Array.Empty<WorkerOption>();
    private int _selectedMassEditValue;

    public bool CanCopyInSection { get => _canCopyInSection; private set => Set(ref _canCopyInSection, value); }
    public bool CanExternalEditInSection { get => _canExternalEditInSection; private set => Set(ref _canExternalEditInSection, value); }
    public bool CanAdvancedSearchInSection { get => _canAdvancedSearchInSection; private set => Set(ref _canAdvancedSearchInSection, value); }
    public bool CanMassEditInSection => _massEditActions.Count > 0;
    public bool ShowMassEditValueDropdown => _selectedMassEditAction is { RequiresValue: true } && _massEditValues.Count > 0;

    public IReadOnlyList<MassEditActionOption> MassEditActions
    {
        get => _massEditActions;
        private set
        {
            if (Set(ref _massEditActions, value))
                OnPropertyChanged(nameof(CanMassEditInSection));
        }
    }

    public MassEditActionOption? SelectedMassEditAction
    {
        get => _selectedMassEditAction;
        set
        {
            if (Set(ref _selectedMassEditAction, value))
            {
                LoadMassEditValuesForAction(value);
                OnPropertyChanged(nameof(ShowMassEditValueDropdown));
            }
        }
    }

    public IReadOnlyList<WorkerOption> MassEditValues
    {
        get => _massEditValues;
        private set
        {
            if (Set(ref _massEditValues, value))
                OnPropertyChanged(nameof(ShowMassEditValueDropdown));
        }
    }

    public int SelectedMassEditValue
    {
        get => _selectedMassEditValue;
        set => Set(ref _selectedMassEditValue, value);
    }

    private void RefreshSectionCapabilitiesAndMassEdit()
    {
        var table = _selectedTable ?? "";
        CanCopyInSection = IsEditableSection && !HideCopyTables.Contains(table);
        CanExternalEditInSection = IsEditableSection && !HideExternalEditTables.Contains(table);
        CanAdvancedSearchInSection = IsEditableSection && !HideAdvancedSearchTables.Contains(table);

        var actions = BuildMassEditActionsForTable(table);
        MassEditActions = actions;
        SelectedMassEditAction = actions.FirstOrDefault();
    }

    private static IReadOnlyList<MassEditActionOption> BuildMassEditActionsForTable(string table) => table.ToLowerInvariant() switch
    {
        "tblalliancemembership" => [new("set_alliance", "Set Alliance To...", true)],
        "tblalliance" => [new("logo_name_jpg", "Logo Becomes 'Its Name.jpg'")],
        "tblalternative" => [new("pic_name_jpg", "Picture Becomes 'Their Name.jpg'")],
        "tblbroadcaster" => [new("logo_name_jpg", "Logo Becomes 'Its Name.jpg'")],
        "tblbroadcastingagreement" => [new("auto_name", "Apply Auto Naming")],
        "tblchemistry" => [new("auto_name", "Apply Auto Naming")],
        "tblcommentaryexperience" => [new("set_comm_exp", "Set Experience To...", true)],
        "tblcompany" => [new("vacate_titles", "Vacate All Titles"), new("logo_name_jpg", "Logo Becomes 'Its Name.jpg'")],
        "tblcompanyrelationship" => [new("auto_name", "Apply Auto Naming")],
        "tblevent" => [new("set_company", "Set Company To...", true), new("logo_name_jpg", "Logo Becomes 'Its Name.jpg'")],
        "tblexcursion" => [new("set_excursion_area", "Set Host Area To...", true)],
        "tblfreepics" => [new("pic_jpg_ext", "Picture Becomes '.jpg' Format")],
        "tblgimmick" => [new("gimmick_both", "Set Face & Heel"), new("gimmick_face", "Set Face Only"), new("gimmick_heel", "Set Heel Only")],
        "tblgraduate" => [new("set_facility", "Set Facility To...", true)],
        "tblhallofimmortals" => [new("hoi_inducted", "Set Status To Inducted")],
        "tblhalloffame" => [new("set_company", "Set Company To...", true)],
        "tblinjury" => [new("set_inj_category", "Set Injury Category To...", true), new("set_inj_severity", "Set Severity To...", true)],
        "tblmatchtype" => [new("set_match_cat", "Set Category To...", true)],
        "tblmoveset" => [new("delete_unassigned_moveset", "Delete If Unassigned")],
        "tblscandal" => [new("set_scandal_sev", "Set Scandal Severity To...", true)],
        "tblgenerateshow" or "tblgeneratestable" or "tblgenerateteam" or "tblgeneratetitle" => [new("set_gen_gender", "Set Gender To...", true)],
        "tblstable" => [new("set_company", "Set Company To...", true), new("set_active_true", "Set Active"), new("set_active_false", "Set Inactive")],
        "tblstartaway" => [new("set_away_reason", "Set Reason To...", true)],
        "tblstartinjury" => [new("set_start_injury", "Set Injury To...", true)],
        "tblstartstoryline" => [new("set_company", "Set Company To...", true)],
        "tbltagteam" => [new("set_company", "Set Company To...", true), new("set_active_true", "Set Active"), new("set_active_false", "Set Inactive")],
        "tbltitlelineage" => [new("set_title_belt", "Set Title Belt To...", true)],
        "tbltitlebelt" => [new("set_company", "Set Company To...", true), new("logo_name_jpg", "Logo Becomes 'Its Name.jpg'")],
        "tbltrainingfacility" => [new("logo_name_jpg", "Logo Becomes 'Its Name.jpg'")],
        "tbltribute" => [new("logo_name_jpg", "Logo Becomes 'Its Name.jpg'")],
        "tbltvshow" => [new("set_company", "Set Company To...", true), new("logo_name_jpg", "Logo Becomes 'Its Name.jpg'")],
        "tblvenuesandlocations" => [new("set_venue_area", "Set Game Area To...", true)],
        "tblgeneratename" => [new("set_gen_gender", "Set Gender To...", true)],
        "tblworkerrelationship" => [new("auto_name", "Apply Auto Naming")],
        "tblworker" =>
        [
            new("pic_name_jpg", "Picture Becomes 'Their Name.jpg'"),
            new("worker_active_true", "Set Active"),
            new("worker_retired_true", "Set Retired"),
            new("worker_gender", "Set Gender To...", true),
            new("worker_based_in", "Set Based In To...", true),
            new("worker_clear_moveset", "Clear Move Set")
        ],
        _ => Array.Empty<MassEditActionOption>()
    };

    private void LoadMassEditValuesForAction(MassEditActionOption? action)
    {
        if (action is null || !action.RequiresValue || SelectedDatabase is null)
        {
            MassEditValues = Array.Empty<WorkerOption>();
            SelectedMassEditValue = 0;
            return;
        }

        IReadOnlyList<WorkerOption> list = action.Key switch
        {
            "set_alliance" => LoadLookupOptions("tblAlliance", "UID", "Name"),
            "set_company" => LoadLookupOptions("tblCompany", "FedUID", "Name"),
            "set_facility" => LoadLookupOptions("tblTrainingFacility", "UID", "Name"),
            "set_start_injury" => LoadLookupOptions("tblInjury", "UID", "InjuryName"),
            "set_title_belt" => LoadLookupOptions("tblTitleBelt", "UID", "Name"),
            "set_comm_exp" =>
            [
                new(0, "Very Low"), new(1, "Low"), new(2, "Average"), new(3, "High"), new(4, "Very High")
            ],
            "set_inj_category" => InjuryEditorViewModel.DefaultCategoryOptions,
            "set_inj_severity" => InjuryEditorViewModel.DefaultSeverityOptions,
            "set_match_cat" =>
            [
                new(0, "1 vs 1"), new(1, "2 vs 2"), new(2, "3 vs 3"), new(3, "Triangle / 3-Way"), new(4, "4-Way"), new(5, "Battle Royal / Multi")
            ],
            "set_scandal_sev" =>
            [
                new(0, "Minor"), new(1, "Medium"), new(2, "Major"), new(3, "Nuclear")
            ],
            "set_away_reason" =>
            [
                new(0, "Personal Reasons"), new(1, "Filming Movie"), new(2, "Suspended"), new(3, "Politics / Other Sport"), new(4, "Maternity / Paternity")
            ],
            "set_gen_gender" or "worker_gender" =>
            [
                new(0, "Male"), new(1, "Female"), new(2, "Any / Non-Binary")
            ],
            "set_excursion_area" or "set_venue_area" or "worker_based_in" =>
            [
                new(0, "USA"), new(1, "Canada"), new(2, "Mexico"), new(3, "British Isles"), new(4, "Europe"),
                new(5, "Japan"), new(6, "India"), new(7, "Oceania"), new(8, "South America"), new(9, "Africa"), new(10, "Continental Asia")
            ],
            _ => Array.Empty<WorkerOption>()
        };

        MassEditValues = list;
        SelectedMassEditValue = list.FirstOrDefault()?.Code ?? 0;
    }

    private IReadOnlyList<WorkerOption> LoadLookupOptions(string table, string idCol, string nameCol)
    {
        var list = new List<WorkerOption>();
        if (SelectedDatabase is null) return list;
        try
        {
            using var conn = OpenEditorConnection(SelectedDatabase.DefaultDatabasePath, readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT [{idCol}], [{nameCol}] FROM [{table}] ORDER BY [{nameCol}]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var id = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var name = r.IsDBNull(1) ? $"#{id}" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"#{id}";
                list.Add(new WorkerOption(id, name));
            }
        }
        catch { }
        return list;
    }

    public bool ApplyMassEdit(IReadOnlyList<EditorRecord> selected)
    {
        if (SelectedDatabase is null || string.IsNullOrWhiteSpace(SelectedTable) || _selectedMassEditAction is null)
            return false;

        var action = _selectedMassEditAction;
        var table = SelectedTable;

        if (action.Key != "delete_unassigned_moveset" && selected.Count == 0)
        {
            PwrMessageBox.ShowWarning("Right-click to highlight one or more items in the list before running Mass Edit.", "Mass Edit");
            return false;
        }

        var valueLabel = action.RequiresValue
            ? $" → '{MassEditValues.FirstOrDefault(v => v.Code == _selectedMassEditValue)?.Label ?? _selectedMassEditValue.ToString(CultureInfo.InvariantCulture)}'"
            : "";

        var targetDesc = action.Key == "delete_unassigned_moveset"
            ? "all unassigned Move Sets"
            : $"{selected.Count} highlighted item{(selected.Count == 1 ? "" : "s")}";

        if (!PwrMessageBox.Confirm($"Apply '{action.Label}'{valueLabel} to {targetDesc}?", "Mass Edit"))
            return false;

        try
        {
            using var conn = OpenEditorConnection(SelectedDatabase.DefaultDatabasePath, readOnly: false);

            if (action.Key == "delete_unassigned_moveset")
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM [tblMoveSet] WHERE [UID] NOT IN (SELECT DISTINCT [Moveset] FROM [tblWorker] WHERE [Moveset] IS NOT NULL)";
                var removed = cmd.ExecuteNonQuery();
                RefreshCurrentSectionRecords();
                InspectionStatus = $"Deleted {removed} unassigned Move Set{(removed == 1 ? "" : "s")}.";
                return true;
            }

            var keyCol = ResolveTableKeyColumn(conn, table);
            var schema = ReadTableSchema(conn, table);
            bool HasCol(string col) => schema.Any(c => string.Equals(c.Name, col, StringComparison.OrdinalIgnoreCase));
            string? FirstCol(params string[] candidates) => candidates.FirstOrDefault(HasCol);

            var updated = 0;
            foreach (var rec in selected)
            {
                if (rec.WorkerUid is null) continue;

                switch (action.Key)
                {
                    case "logo_name_jpg":
                    case "pic_name_jpg":
                        {
                            var imgCol = FirstCol("Picture", "Logo", "Banner", "Image");
                            if (imgCol is null) break;
                            var safeFile = MakeSafeImageFileName(rec.Name);
                            updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, imgCol, safeFile, OleDbType.VarWChar);
                            break;
                        }
                    case "pic_jpg_ext":
                        {
                            var imgCol = FirstCol("Picture", "FileName");
                            if (imgCol is null) break;
                            var current = Path.GetFileNameWithoutExtension(rec.Name) + ".jpg";
                            updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, imgCol, current, OleDbType.VarWChar);
                            break;
                        }
                    case "vacate_titles":
                        {
                            using var cmd = conn.CreateCommand();
                            cmd.CommandText = "UPDATE [tblTitleBelt] SET [Holder1] = 0, [Holder2] = 0, [Holder3] = 0 WHERE [FedUID] = ?";
                            AddKeyParameter(cmd, rec.WorkerUid);
                            updated += cmd.ExecuteNonQuery();
                            break;
                        }
                    case "set_alliance":
                        {
                            var col = FirstCol("AllianceUID", "Alliance");
                            if (col is not null)
                                updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, col, _selectedMassEditValue, OleDbType.Integer);
                            break;
                        }
                    case "set_company":
                        {
                            var col = FirstCol("FedUID", "CompanyUID", "Company", "Employer");
                            if (col is not null)
                                updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, col, _selectedMassEditValue, OleDbType.Integer);
                            break;
                        }
                    case "set_facility":
                        {
                            var col = FirstCol("FacilityUID", "TrainingFacility", "Facility");
                            if (col is not null)
                                updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, col, _selectedMassEditValue, OleDbType.Integer);
                            break;
                        }
                    case "set_title_belt":
                        {
                            var col = FirstCol("Belt", "TitleUID", "Title");
                            if (col is not null)
                                updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, col, _selectedMassEditValue, OleDbType.Integer);
                            break;
                        }
                    case "set_comm_exp":
                        {
                            var col = FirstCol("Experience", "Level");
                            if (col is not null)
                                updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, col, (byte)Math.Clamp(_selectedMassEditValue, 0, 255), OleDbType.UnsignedTinyInt);
                            break;
                        }
                    case "set_inj_category":
                        updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, "InjuryCategory", (byte)Math.Clamp(_selectedMassEditValue, 0, 255), OleDbType.UnsignedTinyInt);
                        break;
                    case "set_inj_severity":
                        updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, "InjurySeverity", (byte)Math.Clamp(_selectedMassEditValue, 0, 255), OleDbType.UnsignedTinyInt);
                        break;
                    case "set_start_injury":
                        {
                            var col = FirstCol("InjuryUID", "Injury");
                            if (col is not null)
                                updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, col, _selectedMassEditValue, OleDbType.Integer);
                            break;
                        }
                    case "set_away_reason":
                        {
                            var col = FirstCol("Reason", "AwayReason");
                            if (col is not null)
                                updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, col, (byte)Math.Clamp(_selectedMassEditValue, 0, 255), OleDbType.UnsignedTinyInt);
                            break;
                        }
                    case "gimmick_both":
                    case "gimmick_face":
                    case "gimmick_heel":
                        {
                            using var cmd = conn.CreateCommand();
                            cmd.CommandText = "UPDATE [tblGimmick] SET [FaceGimmick] = ?, [HeelGimmick] = ? WHERE [UID] = ?";
                            cmd.Parameters.Add("@p1", OleDbType.Boolean).Value = action.Key != "gimmick_heel";
                            cmd.Parameters.Add("@p2", OleDbType.Boolean).Value = action.Key != "gimmick_face";
                            AddKeyParameter(cmd, rec.WorkerUid);
                            updated += cmd.ExecuteNonQuery();
                            break;
                        }
                    case "set_active_true":
                    case "set_active_false":
                    case "worker_active_true":
                        {
                            var col = FirstCol("Active");
                            if (col is not null)
                                updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, col, action.Key != "set_active_false", OleDbType.Boolean);
                            break;
                        }
                    case "worker_retired_true":
                        if (HasCol("Retired"))
                            updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, "Retired", true, OleDbType.Boolean);
                        break;
                    case "worker_gender":
                    case "set_gen_gender":
                        {
                            var col = FirstCol("Gender");
                            if (col is not null)
                                updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, col, (byte)Math.Clamp(_selectedMassEditValue, 0, 255), OleDbType.UnsignedTinyInt);
                            break;
                        }
                    case "worker_based_in":
                    case "set_excursion_area":
                    case "set_venue_area":
                        {
                            var col = FirstCol("BasedIn", "GameArea", "Area", "HostArea");
                            if (col is not null)
                                updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, col, (byte)Math.Clamp(_selectedMassEditValue, 0, 255), OleDbType.UnsignedTinyInt);
                            break;
                        }
                    case "worker_clear_moveset":
                        if (HasCol("Moveset"))
                            updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, "Moveset", (byte)0, OleDbType.UnsignedTinyInt);
                        break;
                    case "set_match_cat":
                    case "set_scandal_sev":
                        {
                            var col = FirstCol("Category", "MatchCategory", "Severity", "ScandalSeverity");
                            if (col is not null)
                                updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, col, (byte)Math.Clamp(_selectedMassEditValue, 0, 255), OleDbType.UnsignedTinyInt);
                            break;
                        }
                    case "hoi_inducted":
                        {
                            var col = FirstCol("Inducted", "Status");
                            if (col is not null)
                                updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, col, true, OleDbType.Boolean);
                            break;
                        }
                    case "auto_name":
                        {
                            var nameCol = FirstCol("RecordName", "Record Name", "Name");
                            if (nameCol is not null && !string.IsNullOrWhiteSpace(rec.Name))
                                updated += ExecuteSingleFieldUpdate(conn, table, keyCol, rec.WorkerUid, nameCol, rec.Name.Trim(), OleDbType.VarWChar);
                            break;
                        }
                }
            }

            RefreshCurrentSectionRecords();
            InspectionStatus = $"Mass Edit applied to {updated} record{(updated == 1 ? "" : "s")}.";
            return true;
        }
        catch (Exception ex)
        {
            InspectionStatus = "Mass Edit failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to apply Mass Edit.\n\n" + ex.Message, "Mass Edit");
            return false;
        }
    }

    private static int ExecuteSingleFieldUpdate(OleDbConnection conn, string table, string keyCol, object keyVal, string targetCol, object value, OleDbType valueType)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"UPDATE [{table}] SET [{targetCol}] = ? WHERE [{keyCol}] = ?";
        cmd.Parameters.Add("@v", valueType).Value = value;
        AddKeyParameter(cmd, keyVal);
        return cmd.ExecuteNonQuery();
    }

    private static string MakeSafeImageFileName(string displayName)
    {
        var clean = (displayName ?? "").Trim();
        foreach (var ch in Path.GetInvalidFileNameChars())
            clean = clean.Replace(ch.ToString(), "");
        return string.IsNullOrWhiteSpace(clean) ? "Default.jpg" : $"{clean}.jpg";
    }


    // ==================== WORKER NAME SEARCH POPUP (STEP 2) ====================
    private bool _isWorkerNameSearchOpen;
    private string _workerNameSearchQuery = "";
    private IReadOnlyList<WorkerNameSearchMatch> _workerNameSearchResults = Array.Empty<WorkerNameSearchMatch>();
    private WorkerNameSearchMatch? _selectedWorkerNameSearchResult;
    private ImageSource? _selectedWorkerSearchPortrait;
    private string _workerNameSearchStatus = "Enter a full or partial name and click Search.";

    public bool IsWorkerNameSearchOpen { get => _isWorkerNameSearchOpen; private set => Set(ref _isWorkerNameSearchOpen, value); }
    public string WorkerNameSearchQuery { get => _workerNameSearchQuery; set => Set(ref _workerNameSearchQuery, value ?? ""); }
    public IReadOnlyList<WorkerNameSearchMatch> WorkerNameSearchResults { get => _workerNameSearchResults; private set => Set(ref _workerNameSearchResults, value); }
    public ImageSource? SelectedWorkerSearchPortrait { get => _selectedWorkerSearchPortrait; private set => Set(ref _selectedWorkerSearchPortrait, value); }
    public string WorkerNameSearchStatus { get => _workerNameSearchStatus; private set => Set(ref _workerNameSearchStatus, value); }

    public WorkerNameSearchMatch? SelectedWorkerNameSearchResult
    {
        get => _selectedWorkerNameSearchResult;
        set
        {
            if (Set(ref _selectedWorkerNameSearchResult, value))
                SelectedWorkerSearchPortrait = LoadWorkerSearchPortrait(value?.PictureFile);
        }
    }

    public void OpenWorkerNameSearch()
    {
        IsWorkerNameSearchOpen = true;
    }

    public void CloseWorkerNameSearch()
    {
        IsWorkerNameSearchOpen = false;
    }

    public void RunWorkerNameSearch()
    {
        if (SelectedDatabase is null)
        {
            WorkerNameSearchStatus = "Select a database first.";
            return;
        }

        var query = _workerNameSearchQuery.Trim();
        if (string.IsNullOrWhiteSpace(query))
        {
            WorkerNameSearchResults = Array.Empty<WorkerNameSearchMatch>();
            SelectedWorkerNameSearchResult = null;
            WorkerNameSearchStatus = "Enter a name or partial name to search.";
            return;
        }

        try
        {
            using var conn = OpenEditorConnection(SelectedDatabase.DefaultDatabasePath, readOnly: true);

            // 1. Load all workers for lookup + primary/short name matching
            var workerInfo = new Dictionary<int, (string Name, string Picture)>();
            var reasonsByWorker = new Dictionary<int, List<string>>();

            void AddReason(int workerUid, string reason)
            {
                if (workerUid <= 0) return;
                if (!reasonsByWorker.TryGetValue(workerUid, out var list))
                {
                    list = new List<string>();
                    reasonsByWorker[workerUid] = list;
                }
                if (!list.Any(existing => string.Equals(existing, reason, StringComparison.OrdinalIgnoreCase)))
                    list.Add(reason);
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT [WorkerUID], [Name], [Short Name], [Picture] FROM [tblWorker]";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    if (r.IsDBNull(0)) continue;
                    var uid = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                    var name = r.IsDBNull(1) ? $"Worker #{uid}" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"Worker #{uid}";
                    var shortName = r.IsDBNull(2) ? "" : Convert.ToString(r.GetValue(2), CultureInfo.InvariantCulture) ?? "";
                    var pic = r.IsDBNull(3) ? "" : Convert.ToString(r.GetValue(3), CultureInfo.InvariantCulture) ?? "";
                    workerInfo[uid] = (name, pic);

                    if (name.Contains(query, StringComparison.OrdinalIgnoreCase))
                        AddReason(uid, $"Primary name is '{name}'");
                    if (!string.IsNullOrWhiteSpace(shortName) && shortName.Contains(query, StringComparison.OrdinalIgnoreCase))
                        AddReason(uid, $"Short name is '{shortName}'");
                }
            }

            // 2. Worker Biographies (tblWorkerBio or Biography column on tblWorker)
            foreach (var bioSql in new[]
            {
                "SELECT [WorkerUID], [Biography] FROM [tblWorkerBio]",
                "SELECT [WorkerUID], [Biography] FROM [tblWorker]"
            })
            {
                try
                {
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = bioSql;
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                    {
                        if (r.IsDBNull(0) || r.IsDBNull(1)) continue;
                        var uid = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                        var bio = Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                        if (bio.Contains(query, StringComparison.OrdinalIgnoreCase))
                        {
                            var wName = workerInfo.TryGetValue(uid, out var info) ? info.Name : $"Worker #{uid}";
                            AddReason(uid, $"Mentioned in biography of '{wName}'");
                        }
                    }
                    break;
                }
                catch { }
            }

            // 3. Alter Egos (tblAlternative)
            try
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT [Worker], [RecordName], [Name], [ShortName], [Biography] FROM [tblAlternative]";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    if (r.IsDBNull(0)) continue;
                    var uid = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                    var recName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                    var altName = r.IsDBNull(2) ? "" : Convert.ToString(r.GetValue(2), CultureInfo.InvariantCulture) ?? "";
                    var altShort = r.IsDBNull(3) ? "" : Convert.ToString(r.GetValue(3), CultureInfo.InvariantCulture) ?? "";
                    var altBio = r.IsDBNull(4) ? "" : Convert.ToString(r.GetValue(4), CultureInfo.InvariantCulture) ?? "";
                    var label = !string.IsNullOrWhiteSpace(altName) ? altName : recName;

                    if (altName.Contains(query, StringComparison.OrdinalIgnoreCase)
                        || recName.Contains(query, StringComparison.OrdinalIgnoreCase)
                        || altShort.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        AddReason(uid, $"Alter ego name is '{label}'");
                    }
                    if (altBio.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        AddReason(uid, $"Mentioned in alter ego biography of '{label}'");
                    }
                }
            }
            catch { }

            // 4. Contracts (tblContract)
            try
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT [Employee], [Name], [ShortName], [Biography] FROM [tblContract]";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    if (r.IsDBNull(0)) continue;
                    var uid = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                    var cName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                    var cShort = r.IsDBNull(2) ? "" : Convert.ToString(r.GetValue(2), CultureInfo.InvariantCulture) ?? "";
                    var cBio = r.IsDBNull(3) ? "" : Convert.ToString(r.GetValue(3), CultureInfo.InvariantCulture) ?? "";
                    var label = !string.IsNullOrWhiteSpace(cName) ? cName : (workerInfo.TryGetValue(uid, out var info) ? info.Name : $"Worker #{uid}");

                    if (cName.Contains(query, StringComparison.OrdinalIgnoreCase)
                        || cShort.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        AddReason(uid, $"Contract name is '{label}'");
                    }
                    if (cBio.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        AddReason(uid, $"Mentioned in a contract biography of '{label}'");
                    }
                }
            }
            catch { }

            // 5. Title Lineages (tblTitleLineage)
            try
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT [RecordName], [Holder1], [Holder1Name], [Holder2], [Holder2Name], [Holder3], [Holder3Name] FROM [tblTitleLineage]";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var titleRec = r.IsDBNull(0) ? "Title Lineage" : Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture) ?? "Title Lineage";
                    for (var slot = 0; slot < 3; slot++)
                    {
                        var idCol = 1 + slot * 2;
                        var nameCol = 2 + slot * 2;
                        if (r.IsDBNull(idCol)) continue;
                        var uid = Convert.ToInt32(r.GetValue(idCol), CultureInfo.InvariantCulture);
                        var hName = r.IsDBNull(nameCol) ? "" : Convert.ToString(r.GetValue(nameCol), CultureInfo.InvariantCulture) ?? "";
                        if (hName.Contains(query, StringComparison.OrdinalIgnoreCase))
                            AddReason(uid, $"Listed as '{hName}' in title history '{titleRec}'");
                    }
                }
            }
            catch { }

            var results = reasonsByWorker
                .Select(kvp =>
                {
                    var (wName, pic) = workerInfo.TryGetValue(kvp.Key, out var info) ? info : ($"Worker #{kvp.Key}", "");
                    return new WorkerNameSearchMatch(kvp.Key, wName, pic, kvp.Value);
                })
                .OrderBy(x => x.WorkerName, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            WorkerNameSearchResults = results;
            SelectedWorkerNameSearchResult = results.FirstOrDefault();
            WorkerNameSearchStatus = results.Length == 0
                ? $"No workers matched '{query}'."
                : $"Found {results.Length} worker{(results.Length == 1 ? "" : "s")} matching '{query}'.";
        }
        catch (Exception ex)
        {
            WorkerNameSearchStatus = "Search failed: " + ex.Message;
        }
    }

    private ImageSource? LoadWorkerSearchPortrait(string? pictureFile)
    {
        if (string.IsNullOrWhiteSpace(pictureFile)) return null;
        try
        {
            var path = SelectedDatabase is null ? "" : PicturePack.ForDatabase(SelectedDatabase.DefaultDatabasePath).Resolve(pictureFile, "People");
            if (!File.Exists(path)) return null;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }


    // ==================== IMPORT ITEMS & EXTERNAL EDITING (STEP 3) ====================
    private bool _isImportItemsOpen;
    private IReadOnlyList<EditorDatabase> _importSourceDatabases = Array.Empty<EditorDatabase>();
    private EditorDatabase? _selectedImportDatabase;
    private EditorRecord[] _allImportRecords = Array.Empty<EditorRecord>();
    private IReadOnlyList<EditorRecord> _importSourceRecords = Array.Empty<EditorRecord>();
    private string _importSearchText = "";
    private string _importStatus = "Choose a source database to browse items for import.";

    public bool IsImportItemsOpen { get => _isImportItemsOpen; private set => Set(ref _isImportItemsOpen, value); }
    public IReadOnlyList<EditorDatabase> ImportSourceDatabases { get => _importSourceDatabases; private set => Set(ref _importSourceDatabases, value); }
    public IReadOnlyList<EditorRecord> ImportSourceRecords { get => _importSourceRecords; private set => Set(ref _importSourceRecords, value); }
    public string ImportStatus { get => _importStatus; private set => Set(ref _importStatus, value); }

    public string ImportSectionTitle =>
        Sections.FirstOrDefault(s => string.Equals(s.Table, SelectedTable, StringComparison.OrdinalIgnoreCase))?.Name
        ?? SelectedTable ?? "Section";

    public EditorDatabase? SelectedImportDatabase
    {
        get => _selectedImportDatabase;
        set
        {
            if (Set(ref _selectedImportDatabase, value))
                LoadImportSourceRecords();
        }
    }

    public string ImportSearchText
    {
        get => _importSearchText;
        set
        {
            if (Set(ref _importSearchText, value ?? ""))
                FilterImportRecords();
        }
    }

    public void OpenImportItems()
    {
        if (SelectedDatabase is null || string.IsNullOrWhiteSpace(SelectedTable))
            return;

        OnPropertyChanged(nameof(ImportSectionTitle));
        var others = AvailableDatabases
            .Where(d => !string.Equals(d.FolderPath, SelectedDatabase.FolderPath, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        ImportSourceDatabases = others.Length > 0 ? others : AvailableDatabases;
        _importSearchText = "";
        OnPropertyChanged(nameof(ImportSearchText));
        SelectedImportDatabase = ImportSourceDatabases.FirstOrDefault();
        if (SelectedImportDatabase is null)
            ImportStatus = "No other databases found in Databases folder.";
        IsImportItemsOpen = true;
    }

    public void CloseImportItems() => IsImportItemsOpen = false;

    private void LoadImportSourceRecords()
    {
        _allImportRecords = Array.Empty<EditorRecord>();
        if (_selectedImportDatabase is null || string.IsNullOrWhiteSpace(SelectedTable))
        {
            FilterImportRecords();
            return;
        }

        try
        {
            var srcPath = _selectedImportDatabase.DefaultDatabasePath;
            if (IsWorkerSection)
                _allImportRecords = new WorkerGeneralDatabaseService(srcPath).List().Select(w => new EditorRecord(w.Name, w.Uid)).ToArray();
            else if (IsCompanySection)
                _allImportRecords = new CompanyGeneralDatabaseService(srcPath).List().Select(c => new EditorRecord(c.Name, c.Uid) { Initials = c.Initials }).ToArray();
            else if (SoloEditableTables.Contains(SelectedTable))
                _allImportRecords = LoadSoloTableRecords(srcPath, SelectedTable);
            else
                _allImportRecords = _access.ReadEditorSection(srcPath, SelectedTable).Records.Select(n => new EditorRecord(n, null)).ToArray();

            ImportStatus = $"Loaded {_allImportRecords.Length:N0} {ImportSectionTitle} item{(_allImportRecords.Length == 1 ? "" : "s")} from '{_selectedImportDatabase.Name}'.";
        }
        catch (Exception ex)
        {
            ImportStatus = "Could not load source items: " + ex.Message;
        }
        FilterImportRecords();
    }

    private void FilterImportRecords()
    {
        var q = _importSearchText.Trim();
        ImportSourceRecords = string.IsNullOrEmpty(q)
            ? _allImportRecords
            : _allImportRecords.Where(r => r.MatchesSearch(q)).ToArray();
    }

    public bool ImportSelectedItems(IReadOnlyList<EditorRecord> selected)
    {
        if (SelectedDatabase is null || _selectedImportDatabase is null || string.IsNullOrWhiteSpace(SelectedTable))
            return false;

        if (selected.Count == 0)
        {
            PwrMessageBox.ShowWarning("Select one or more items from the list to import.", "Import Items");
            return false;
        }

        var table = SelectedTable;
        try
        {
            using var srcConn = OpenEditorConnection(_selectedImportDatabase.DefaultDatabasePath, readOnly: true);
            using var dstConn = OpenEditorConnection(SelectedDatabase.DefaultDatabasePath, readOnly: false);

            if (string.Equals(table, "tblPower500", StringComparison.OrdinalIgnoreCase))
            {
                var importedYears = 0;
                foreach (var rec in selected)
                {
                    if (rec.WorkerUid is null || !int.TryParse(Convert.ToString(rec.WorkerUid, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var yr))
                        continue;
                    var rows = new List<(int Pos, int WorkerUid)>();
                    using (var rCmd = srcConn.CreateCommand())
                    {
                        rCmd.CommandText = "SELECT [RankingPosition], [WorkerUID] FROM [tblPower500] WHERE [RankingYear] = ?";
                        rCmd.Parameters.Add("@p1", OleDbType.Integer).Value = yr;
                        using var r = rCmd.ExecuteReader();
                        while (r.Read())
                        {
                            if (r.IsDBNull(0) || r.IsDBNull(1)) continue;
                            rows.Add((Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture), Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture)));
                        }
                    }
                    var targetYear = KeyExists(dstConn, "tblPower500", "RankingYear", yr) ? NextIntKey(dstConn, "tblPower500", "RankingYear") : yr;
                    foreach (var (pos, wUid) in rows)
                    {
                        using var iCmd = dstConn.CreateCommand();
                        iCmd.CommandText = "INSERT INTO [tblPower500] ([RankingYear], [RankingPosition], [WorkerUID]) VALUES (?, ?, ?)";
                        iCmd.Parameters.Add("@p1", OleDbType.Integer).Value = targetYear;
                        iCmd.Parameters.Add("@p2", OleDbType.Integer).Value = pos;
                        iCmd.Parameters.Add("@p3", OleDbType.Integer).Value = wUid;
                        iCmd.ExecuteNonQuery();
                    }
                    importedYears++;
                }
                RefreshCurrentSectionRecords();
                ImportStatus = $"Imported {importedYears} Power 500 year{(importedYears == 1 ? "" : "s")}.";
                InspectionStatus = ImportStatus;
                return importedYears > 0;
            }

            var keyCol = ResolveTableKeyColumn(dstConn, table);
            var dstSchema = ReadTableSchema(dstConn, table);
            var imported = 0;

            foreach (var rec in selected)
            {
                if (rec.WorkerUid is null) continue;
                var rowValues = ReadSingleRow(srcConn, table, keyCol, rec.WorkerUid);
                if (rowValues is null) continue;

                var newKeyObj = ComputeImportedKey(dstConn, table, keyCol, dstSchema, rec.WorkerUid);
                InsertRowFromMap(dstConn, table, keyCol, dstSchema, rowValues, newKeyObj);

                if (string.Equals(table, "tblMoveSet", StringComparison.OrdinalIgnoreCase)
                    && rec.WorkerUid is int srcSetId && newKeyObj is int dstSetId)
                {
                    CopyMoveSetArsenalBetween(srcConn, dstConn, srcSetId, dstSetId);
                }
                else if (string.Equals(table, "tblWorker", StringComparison.OrdinalIgnoreCase)
                    && rec.WorkerUid is int srcWorkerId && newKeyObj is int dstWorkerId)
                {
                    CopyWorkerChildTable(srcConn, dstConn, "tblWorkerSkills", srcWorkerId, dstWorkerId);
                    CopyWorkerChildTable(srcConn, dstConn, "tblWorkerPopularity", srcWorkerId, dstWorkerId);
                    CopyWorkerChildTable(srcConn, dstConn, "tblWorkerPersonality", srcWorkerId, dstWorkerId);
                }

                imported++;
            }

            RefreshCurrentSectionRecords();
            ImportStatus = $"Imported {imported} {ImportSectionTitle} item{(imported == 1 ? "" : "s")} into '{SelectedDatabase.Name}'.";
            InspectionStatus = ImportStatus;
            return imported > 0;
        }
        catch (Exception ex)
        {
            ImportStatus = "Import failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to import selected items.\n\n" + ex.Message, "Import Items");
            return false;
        }
    }

    private static object ComputeImportedKey(OleDbConnection dstConn, string table, string keyCol, List<ColumnMeta> cols, object srcKey)
    {
        var keyMeta = cols.FirstOrDefault(c => string.Equals(c.Name, keyCol, StringComparison.OrdinalIgnoreCase));
        if (keyMeta is not null && keyMeta.DataType == typeof(string))
        {
            var baseStr = Convert.ToString(srcKey, CultureInfo.InvariantCulture) ?? "Imported";
            var candidate = baseStr;
            var suffix = 2;
            while (KeyExists(dstConn, table, keyCol, candidate))
                candidate = MakeCopyLabel($"{baseStr} ({suffix++})", keyMeta.MaxLength, appendCopyWord: false);
            return candidate;
        }
        return NextIntKey(dstConn, table, keyCol);
    }

    private static void InsertRowFromMap(OleDbConnection conn, string table, string keyCol, List<ColumnMeta> schema, Dictionary<string, object> rowValues, object newKeyObj)
    {
        var insertCols = new List<string>();
        var insertVals = new List<object>();

        foreach (var col in schema)
        {
            if (col.IsAutoIncrement) continue;
            if (!rowValues.TryGetValue(col.Name, out var val)) continue;
            if (string.Equals(col.Name, keyCol, StringComparison.OrdinalIgnoreCase))
                val = newKeyObj;
            insertCols.Add(col.Name);
            insertVals.Add(val ?? DBNull.Value);
        }

        var colSql = string.Join(", ", insertCols.Select(c => $"[{c}]"));
        var paramSql = string.Join(", ", Enumerable.Repeat("?", insertCols.Count));
        using var ins = conn.CreateCommand();
        ins.CommandText = $"INSERT INTO [{table}] ({colSql}) VALUES ({paramSql})";
        for (var i = 0; i < insertVals.Count; i++)
        {
            var v = insertVals[i];
            var p = ins.Parameters.Add($"@p{i}", InferOleDbType(v));
            p.Value = v is DateTime dt ? dt : (v ?? DBNull.Value);
        }
        ins.ExecuteNonQuery();
    }

    private static void CopyMoveSetArsenalBetween(OleDbConnection srcConn, OleDbConnection dstConn, int srcSetId, int dstSetId)
    {
        var rows = new List<(int MoveId, byte FinisherType)>();
        using (var rCmd = srcConn.CreateCommand())
        {
            rCmd.CommandText = "SELECT [WrestlingMoveID], [FinisherType] FROM [tblMoveSetArsenal] WHERE [MoveSetID] = ?";
            rCmd.Parameters.Add("@p1", OleDbType.Integer).Value = srcSetId;
            using var r = rCmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var mId = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var fType = r.IsDBNull(1) ? (byte)0 : Convert.ToByte(r.GetValue(1), CultureInfo.InvariantCulture);
                rows.Add((mId, fType));
            }
        }
        var nextUid = NextIntKey(dstConn, "tblMoveSetArsenal", "UID");
        foreach (var (moveId, finType) in rows)
        {
            using var iCmd = dstConn.CreateCommand();
            iCmd.CommandText = "INSERT INTO [tblMoveSetArsenal] ([UID], [MoveSetID], [WrestlingMoveID], [FinisherType]) VALUES (?, ?, ?, ?)";
            iCmd.Parameters.Add("@p1", OleDbType.Integer).Value = nextUid++;
            iCmd.Parameters.Add("@p2", OleDbType.Integer).Value = dstSetId;
            iCmd.Parameters.Add("@p3", OleDbType.Integer).Value = moveId;
            iCmd.Parameters.Add("@p4", OleDbType.UnsignedTinyInt).Value = finType;
            iCmd.ExecuteNonQuery();
        }
    }

    private static void CopyWorkerChildTable(OleDbConnection srcConn, OleDbConnection dstConn, string childTable, int srcWorkerId, int dstWorkerId)
    {
        try
        {
            var row = ReadSingleRow(srcConn, childTable, "WorkerUID", srcWorkerId);
            if (row is null) return;
            var schema = ReadTableSchema(dstConn, childTable);
            using (var del = dstConn.CreateCommand())
            {
                del.CommandText = $"DELETE FROM [{childTable}] WHERE [WorkerUID] = ?";
                del.Parameters.Add("@p1", OleDbType.Integer).Value = dstWorkerId;
                del.ExecuteNonQuery();
            }
            InsertRowFromMap(dstConn, childTable, "WorkerUID", schema, row, dstWorkerId);
        }
        catch { }
    }

    // ==================== EXTERNAL EDITING POPUP ====================
    private bool _isExternalEditingOpen;
    private IReadOnlyList<ExternalDataSetItem> _externalDataSetFiles = Array.Empty<ExternalDataSetItem>();
    private ExternalDataSetItem? _selectedWorkerDataSet;
    private ExternalDataSetItem? _selectedFullDataSet;
    private string _externalExportFileName = "";
    private string _externalEditingStatus = "";

    public bool IsExternalEditingOpen { get => _isExternalEditingOpen; private set => Set(ref _isExternalEditingOpen, value); }
    public IReadOnlyList<ExternalDataSetItem> ExternalDataSetFiles { get => _externalDataSetFiles; private set => Set(ref _externalDataSetFiles, value); }
    public ExternalDataSetItem? SelectedWorkerDataSet { get => _selectedWorkerDataSet; set => Set(ref _selectedWorkerDataSet, value); }
    public ExternalDataSetItem? SelectedFullDataSet { get => _selectedFullDataSet; set => Set(ref _selectedFullDataSet, value); }
    public string ExternalExportFileName { get => _externalExportFileName; set => Set(ref _externalExportFileName, value ?? ""); }
    public string ExternalEditingStatus { get => _externalEditingStatus; private set => Set(ref _externalEditingStatus, value); }

    public string ExternalEditingFolderPath =>
        SelectedDatabase is null ? "" : SelectedDatabase.FolderPath;

    public void OpenExternalEditing()
    {
        if (SelectedDatabase is null) return;
        ExternalExportFileName = MakeSafeFileSegment(SelectedDatabase.Name);
        OnPropertyChanged(nameof(ExternalEditingFolderPath));
        RefreshExternalDataSets();
        IsExternalEditingOpen = true;
    }

    public void CloseExternalEditing() => IsExternalEditingOpen = false;

    public void RefreshExternalDataSets()
    {
        var dir = ExternalEditingFolderPath;
        if (SelectedDatabase is null || string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
        {
            ExternalDataSetFiles = Array.Empty<ExternalDataSetItem>();
            SelectedWorkerDataSet = null;
            SelectedFullDataSet = null;
            ExternalEditingStatus = "No .mdb data sets found in this database folder yet. Enter a name and click Create.";
            return;
        }

        var activeDbFullPath = Path.GetFullPath(SelectedDatabase.DefaultDatabasePath);
        var files = Directory.GetFiles(dir, "*.mdb", SearchOption.TopDirectoryOnly)
            .Where(f =>
            {
                var full = Path.GetFullPath(f);
                if (string.Equals(full, activeDbFullPath, StringComparison.OrdinalIgnoreCase))
                    return false;
                var fileName = Path.GetFileName(f);
                if (fileName.StartsWith("PWRDefault_Backup_", StringComparison.OrdinalIgnoreCase))
                    return false;
                return true;
            })
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .Select(f => new ExternalDataSetItem(Path.GetFileName(f), f))
            .ToArray();

        ExternalDataSetFiles = files;
        SelectedWorkerDataSet = files.FirstOrDefault();
        SelectedFullDataSet = files.FirstOrDefault();
        ExternalEditingStatus = files.Length == 0
            ? "No .mdb data sets found in this database folder."
            : $"Found {files.Length} .mdb data set{(files.Length == 1 ? "" : "s")} in database folder.";
    }

    public void CreateExternalDataSet()
    {
        if (SelectedDatabase is null) return;
        try
        {
            var rawName = (_externalExportFileName ?? "").Trim();
            if (string.IsNullOrWhiteSpace(rawName))
            {
                PwrMessageBox.ShowWarning("Enter a file name for the .mdb data set first.", "External Editing");
                return;
            }

            if (rawName.EndsWith(".mdb", StringComparison.OrdinalIgnoreCase))
                rawName = rawName[..^4].Trim();

            var safeName = MakeSafeFileSegment(rawName);
            var fileName = safeName + ".mdb";
            var dir = ExternalEditingFolderPath;
            Directory.CreateDirectory(dir);
            var destPath = Path.Combine(dir, fileName);

            if (string.Equals(Path.GetFullPath(destPath), Path.GetFullPath(SelectedDatabase.DefaultDatabasePath), StringComparison.OrdinalIgnoreCase))
            {
                PwrMessageBox.ShowWarning("Choose a different file name—you cannot overwrite the active database file directly.", "External Editing");
                return;
            }

            if (File.Exists(destPath) &&
                !PwrMessageBox.Confirm($"'{fileName}' already exists in this database folder. Overwrite it?", "External Editing"))
                return;

            File.Copy(SelectedDatabase.DefaultDatabasePath, destPath, overwrite: true);
            File.SetLastWriteTimeUtc(destPath, DateTime.UtcNow);
            RefreshExternalDataSets();
            ExternalEditingStatus = $"Created '{fileName}' in database folder.";
            PwrMessageBox.ShowMessage($"External database created:\n{destPath}\n\nEdit it externally in Microsoft Access, save it, then import it back here.", "External Editing");
        }
        catch (Exception ex)
        {
            ExternalEditingStatus = "Create failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to create .mdb data set.\n\n" + ex.Message, "External Editing");
        }
    }

    public void OpenExternalEditingFolder()
    {
        var dir = ExternalEditingFolderPath;
        if (string.IsNullOrWhiteSpace(dir)) return;
        try
        {
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ExternalEditingStatus = "Unable to open folder: " + ex.Message;
        }
    }

    public void ImportWorkersFromDataSet()
    {
        if (SelectedDatabase is null || _selectedWorkerDataSet is null)
        {
            PwrMessageBox.ShowWarning("Select an .mdb data set file first.", "Import Workers");
            return;
        }

        if (!PwrMessageBox.Confirm($"Import Workers (and skills/popularity/personality) from '{_selectedWorkerDataSet.FileName}' into '{SelectedDatabase.Name}'?\n\nMatching worker names will be updated; new workers will be added.", "Import Workers"))
            return;

        try
        {
            using var srcConn = OpenEditorConnection(_selectedWorkerDataSet.FullPath, readOnly: true);
            using var dstConn = OpenEditorConnection(SelectedDatabase.DefaultDatabasePath, readOnly: false);

            var dstWorkersByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = dstConn.CreateCommand())
            {
                cmd.CommandText = "SELECT [WorkerUID], [Name] FROM [tblWorker]";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    if (r.IsDBNull(0) || r.IsDBNull(1)) continue;
                    var uid = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                    var nm = Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                    if (!string.IsNullOrWhiteSpace(nm)) dstWorkersByName[nm] = uid;
                }
            }

            var dstSchema = ReadTableSchema(dstConn, "tblWorker");
            var added = 0;
            var updated = 0;

            using (var srcCmd = srcConn.CreateCommand())
            {
                srcCmd.CommandText = "SELECT * FROM [tblWorker]";
                using var r = srcCmd.ExecuteReader();
                while (r.Read())
                {
                    var rowValues = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                    for (var i = 0; i < r.FieldCount; i++)
                        rowValues[r.GetName(i)] = r.IsDBNull(i) ? DBNull.Value : r.GetValue(i);

                    if (!rowValues.TryGetValue("WorkerUID", out var idObj) || idObj == DBNull.Value) continue;
                    var srcUid = Convert.ToInt32(idObj, CultureInfo.InvariantCulture);
                    var name = rowValues.TryGetValue("Name", out var nmObj) && nmObj != DBNull.Value
                        ? Convert.ToString(nmObj, CultureInfo.InvariantCulture) ?? ""
                        : "";
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    if (dstWorkersByName.TryGetValue(name, out var existingUid))
                    {
                        UpdateRowFromMap(dstConn, "tblWorker", "WorkerUID", dstSchema, rowValues, existingUid);
                        CopyWorkerChildTable(srcConn, dstConn, "tblWorkerSkills", srcUid, existingUid);
                        CopyWorkerChildTable(srcConn, dstConn, "tblWorkerPopularity", srcUid, existingUid);
                        CopyWorkerChildTable(srcConn, dstConn, "tblWorkerPersonality", srcUid, existingUid);
                        updated++;
                    }
                    else
                    {
                        var newUid = NextIntKey(dstConn, "tblWorker", "WorkerUID");
                        InsertRowFromMap(dstConn, "tblWorker", "WorkerUID", dstSchema, rowValues, newUid);
                        CopyWorkerChildTable(srcConn, dstConn, "tblWorkerSkills", srcUid, newUid);
                        CopyWorkerChildTable(srcConn, dstConn, "tblWorkerPopularity", srcUid, newUid);
                        CopyWorkerChildTable(srcConn, dstConn, "tblWorkerPersonality", srcUid, newUid);
                        dstWorkersByName[name] = newUid;
                        added++;
                    }
                }
            }

            RefreshCurrentSectionRecords();
            ExternalEditingStatus = $"Workers import complete: {updated} updated, {added} added.";
            PwrMessageBox.ShowMessage(ExternalEditingStatus, "Import Workers");
        }
        catch (Exception ex)
        {
            ExternalEditingStatus = "Worker import failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to import workers.\n\n" + ex.Message, "Import Workers");
        }
    }

    public void ImportEverythingFromDataSet()
    {
        if (SelectedDatabase is null || _selectedFullDataSet is null)
        {
            PwrMessageBox.ShowWarning("Select an .mdb data set file first.", "Import Everything");
            return;
        }

        if (!PwrMessageBox.Confirm($"Replace '{SelectedDatabase.Name}' with '{_selectedFullDataSet.FileName}'?\n\nAn automatic safety backup of PWRDefault.mdb will be saved in this database folder first.", "Import Everything"))
            return;

        try
        {
            var backupPath = Path.Combine(ExternalEditingFolderPath, $"PWRDefault_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.mdb");
            OleDbConnection.ReleaseObjectPool();
            File.Copy(SelectedDatabase.DefaultDatabasePath, backupPath, overwrite: true);
            File.Copy(_selectedFullDataSet.FullPath, SelectedDatabase.DefaultDatabasePath, overwrite: true);

            InspectSelectedDatabase();
            RefreshExternalDataSets();
            ExternalEditingStatus = $"Imported full database from '{_selectedFullDataSet.FileName}' (backup saved).";
            PwrMessageBox.ShowMessage($"Full database import complete.\n\nSafety backup saved to:\n{backupPath}", "Import Everything");
        }
        catch (Exception ex)
        {
            ExternalEditingStatus = "Full import failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to import full data set.\n\n" + ex.Message, "Import Everything");
        }
    }

    private static void UpdateRowFromMap(OleDbConnection conn, string table, string keyCol, List<ColumnMeta> schema, Dictionary<string, object> rowValues, object keyVal)
    {
        var setCols = new List<string>();
        var setVals = new List<object>();

        foreach (var col in schema)
        {
            if (col.IsAutoIncrement || string.Equals(col.Name, keyCol, StringComparison.OrdinalIgnoreCase)) continue;
            if (!rowValues.TryGetValue(col.Name, out var val)) continue;
            setCols.Add(col.Name);
            setVals.Add(val ?? DBNull.Value);
        }

        if (setCols.Count == 0) return;
        var setSql = string.Join(", ", setCols.Select(c => $"[{c}] = ?"));
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"UPDATE [{table}] SET {setSql} WHERE [{keyCol}] = ?";
        for (var i = 0; i < setVals.Count; i++)
        {
            var v = setVals[i];
            var p = cmd.Parameters.Add($"@p{i}", InferOleDbType(v));
            p.Value = v is DateTime dt ? dt : (v ?? DBNull.Value);
        }
        AddKeyParameter(cmd, keyVal);
        cmd.ExecuteNonQuery();
    }

    private static string MakeSafeFileSegment(string name)
    {
        var clean = (name ?? "Database").Trim();
        foreach (var ch in Path.GetInvalidFileNameChars())
            clean = clean.Replace(ch.ToString(), "");
        return string.IsNullOrWhiteSpace(clean) ? "Database" : clean.Replace(" ", "_");
    }

}