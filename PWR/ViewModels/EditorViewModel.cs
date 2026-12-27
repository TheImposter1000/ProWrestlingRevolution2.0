using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using PWR.Database;
using PWR.Services;

namespace PWR.ViewModels;

public sealed record EditorRecord(string Name, object? WorkerUid)
{
    public override string ToString() => Name;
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
            if (Set(ref _selectedDatabase, value)) InspectSelectedDatabase();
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
                LoadRecords();
            }
        }
    }

    private void Filter()
    {
        Records = _allRecords.Where(x => x.Name.Contains(Search, StringComparison.OrdinalIgnoreCase)).ToArray();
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
                        .List().Select(c => new EditorRecord(c.Name, c.Uid)).ToArray();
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

    public Action<object?>? OpenWorker { get; set; }
    public Action<object?>? OpenCompany { get; set; }
    public Action<string, object?>? OpenSectionRecord { get; set; }
    public void SetWorkerError(string message) => InspectionStatus = message;

    public string CreationStatus { get => _creationStatus; private set => Set(ref _creationStatus, value); }
    public string InspectionStatus { get => _inspectionStatus; private set => Set(ref _inspectionStatus, value); }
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
            InspectionStatus = "Select a section to browse records.";
            SelectedTable = Sections.FirstOrDefault()?.Table;
        }
        catch (Exception ex)
        {
            InspectionStatus = "Unable to inspect database: " + ex.Message;
            _log.Write("Unable to inspect editor database", ex);
        }
    }
}