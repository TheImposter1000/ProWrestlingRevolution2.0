using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

/// <summary>
/// Solo Database Editor ViewModel for Company End of Year Awards (tblEndOfYearCompanyAwards).
/// Maps all 36 columns of tblEndOfYearCompanyAwards onto EndOfYearAwards_Editor.png.
/// </summary>
public sealed class EndOfYearCompanyAwardsEditorViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly Action _back;

    private int? _originalFedUid;
    private short? _originalAwardsYear;
    private string? _originalRecordName;

    private string _recordName = "";
    private int _selectedCompanyUid;
    private string _awardsYear = DateTime.Today.Year.ToString(CultureInfo.InvariantCulture);

    // Male Awards (9 — no Independent Wrestler on company awards)
    private int _maleOverallWrestler;
    private int _maleYoungWrestler;
    private int _maleVeteranWrestler;
    private int _maleTagTeam1;
    private int _maleTagTeam2;
    private int _maleManager;
    private int _malePlayByPlay;
    private int _maleColourCommentator;
    private int _maleReferee;

    // Female Awards (9 — no Independent Wrestler on company awards)
    private int _femaleOverallWrestler;
    private int _femaleYoungWrestler;
    private int _femaleVeteranWrestler;
    private int _femaleTagTeam1;
    private int _femaleTagTeam2;
    private int _femaleManager;
    private int _femalePlayByPlay;
    private int _femaleColourCommentator;
    private int _femaleReferee;

    // Card of the Year (1)
    private int _cardOfTheYearEvent;

    // Match of the Year (14)
    private int _matchOfTheYearCard;
    private int _matchOfTheYearType;
    private int _matchOfTheYearCompetitor1;
    private int _matchOfTheYearCompetitor2;
    private int _matchOfTheYearCompetitor3;
    private int _matchOfTheYearCompetitor4;
    private int _matchOfTheYearCompetitor5;
    private int _matchOfTheYearCompetitor6;
    private int _matchOfTheYearTeam1;
    private int _matchOfTheYearTeam2;
    private int _matchOfTheYearTeam3;
    private int _matchOfTheYearTeam4;
    private int _matchOfTheYearTeam5;
    private int _matchOfTheYearTeam6;

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> Events { get; }
    public IReadOnlyList<WorkerOption> MatchTypes { get; }
    public IReadOnlyList<WorkerOption> TeamSideOptions => EndOfYearAwardsEditorViewModel.DefaultTeamSideOptions;

    public bool IsExistingRecord => _originalFedUid.HasValue && _originalAwardsYear.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING COMPANY AWARDS — {_originalAwardsYear}" : "NEW COMPANY END OF YEAR AWARDS";

    public string RecordName { get => _recordName; set { if (Set(ref _recordName, value ?? "")) MarkDirty(); } }
    public int SelectedCompanyUid { get => _selectedCompanyUid; set { if (Set(ref _selectedCompanyUid, value)) MarkDirty(); } }
    public string AwardsYear { get => _awardsYear; set { if (Set(ref _awardsYear, value ?? "")) MarkDirty(); } }

    // Male Awards
    public int MaleOverallWrestler { get => _maleOverallWrestler; set { if (Set(ref _maleOverallWrestler, value)) MarkDirty(); } }
    public int MaleYoungWrestler { get => _maleYoungWrestler; set { if (Set(ref _maleYoungWrestler, value)) MarkDirty(); } }
    public int MaleVeteranWrestler { get => _maleVeteranWrestler; set { if (Set(ref _maleVeteranWrestler, value)) MarkDirty(); } }
    public int MaleTagTeam1 { get => _maleTagTeam1; set { if (Set(ref _maleTagTeam1, value)) MarkDirty(); } }
    public int MaleTagTeam2 { get => _maleTagTeam2; set { if (Set(ref _maleTagTeam2, value)) MarkDirty(); } }
    public int MaleManager { get => _maleManager; set { if (Set(ref _maleManager, value)) MarkDirty(); } }
    public int MalePlayByPlay { get => _malePlayByPlay; set { if (Set(ref _malePlayByPlay, value)) MarkDirty(); } }
    public int MaleColourCommentator { get => _maleColourCommentator; set { if (Set(ref _maleColourCommentator, value)) MarkDirty(); } }
    public int MaleReferee { get => _maleReferee; set { if (Set(ref _maleReferee, value)) MarkDirty(); } }

    // Female Awards
    public int FemaleOverallWrestler { get => _femaleOverallWrestler; set { if (Set(ref _femaleOverallWrestler, value)) MarkDirty(); } }
    public int FemaleYoungWrestler { get => _femaleYoungWrestler; set { if (Set(ref _femaleYoungWrestler, value)) MarkDirty(); } }
    public int FemaleVeteranWrestler { get => _femaleVeteranWrestler; set { if (Set(ref _femaleVeteranWrestler, value)) MarkDirty(); } }
    public int FemaleTagTeam1 { get => _femaleTagTeam1; set { if (Set(ref _femaleTagTeam1, value)) MarkDirty(); } }
    public int FemaleTagTeam2 { get => _femaleTagTeam2; set { if (Set(ref _femaleTagTeam2, value)) MarkDirty(); } }
    public int FemaleManager { get => _femaleManager; set { if (Set(ref _femaleManager, value)) MarkDirty(); } }
    public int FemalePlayByPlay { get => _femalePlayByPlay; set { if (Set(ref _femalePlayByPlay, value)) MarkDirty(); } }
    public int FemaleColourCommentator { get => _femaleColourCommentator; set { if (Set(ref _femaleColourCommentator, value)) MarkDirty(); } }
    public int FemaleReferee { get => _femaleReferee; set { if (Set(ref _femaleReferee, value)) MarkDirty(); } }

    // Card of the Year
    public int CardOfTheYearEvent { get => _cardOfTheYearEvent; set { if (Set(ref _cardOfTheYearEvent, value)) MarkDirty(); } }

    // Match of the Year
    public int MatchOfTheYearCard { get => _matchOfTheYearCard; set { if (Set(ref _matchOfTheYearCard, value)) MarkDirty(); } }
    public int MatchOfTheYearType { get => _matchOfTheYearType; set { if (Set(ref _matchOfTheYearType, value)) MarkDirty(); } }
    public int MatchOfTheYearCompetitor1 { get => _matchOfTheYearCompetitor1; set { if (Set(ref _matchOfTheYearCompetitor1, value)) MarkDirty(); } }
    public int MatchOfTheYearCompetitor2 { get => _matchOfTheYearCompetitor2; set { if (Set(ref _matchOfTheYearCompetitor2, value)) MarkDirty(); } }
    public int MatchOfTheYearCompetitor3 { get => _matchOfTheYearCompetitor3; set { if (Set(ref _matchOfTheYearCompetitor3, value)) MarkDirty(); } }
    public int MatchOfTheYearCompetitor4 { get => _matchOfTheYearCompetitor4; set { if (Set(ref _matchOfTheYearCompetitor4, value)) MarkDirty(); } }
    public int MatchOfTheYearCompetitor5 { get => _matchOfTheYearCompetitor5; set { if (Set(ref _matchOfTheYearCompetitor5, value)) MarkDirty(); } }
    public int MatchOfTheYearCompetitor6 { get => _matchOfTheYearCompetitor6; set { if (Set(ref _matchOfTheYearCompetitor6, value)) MarkDirty(); } }
    public int MatchOfTheYearTeam1 { get => _matchOfTheYearTeam1; set { if (Set(ref _matchOfTheYearTeam1, value)) MarkDirty(); } }
    public int MatchOfTheYearTeam2 { get => _matchOfTheYearTeam2; set { if (Set(ref _matchOfTheYearTeam2, value)) MarkDirty(); } }
    public int MatchOfTheYearTeam3 { get => _matchOfTheYearTeam3; set { if (Set(ref _matchOfTheYearTeam3, value)) MarkDirty(); } }
    public int MatchOfTheYearTeam4 { get => _matchOfTheYearTeam4; set { if (Set(ref _matchOfTheYearTeam4, value)) MarkDirty(); } }
    public int MatchOfTheYearTeam5 { get => _matchOfTheYearTeam5; set { if (Set(ref _matchOfTheYearTeam5, value)) MarkDirty(); } }
    public int MatchOfTheYearTeam6 { get => _matchOfTheYearTeam6; set { if (Set(ref _matchOfTheYearTeam6, value)) MarkDirty(); } }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand AutoNameCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public EndOfYearCompanyAwardsEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Companies = LoadLookup("SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]", "(Select Company)", "Company");
        Workers = LoadLookup("SELECT [WorkerUID], [Name] FROM [tblWorker] ORDER BY [Name]", "None", "Worker");
        Events = LoadLookup("SELECT [UID], [Name] FROM [tblEvent] ORDER BY [Name]", "None", "Event");
        MatchTypes = LoadMatchTypesLookup();

        AutoNameCommand = new RelayCommand(GenerateAutoName);
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(RequestBack);

        if (recordKey is string composite && composite.Contains('|'))
        {
            var parts = composite.Split('|', 3);
            if (parts.Length >= 2
                && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var fedUid)
                && short.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var year))
            {
                var recName = parts.Length == 3 ? parts[2] : null;
                LoadRecord(fedUid, year, recName);
            }
            else
            {
                ResetForNewEntry();
            }
        }
        else
        {
            ResetForNewEntry();
        }
    }

    private void MarkDirty()
    {
        if (!_isLoading) _isDirty = true;
    }

    private OleDbConnection OpenConnection(bool readOnly)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = _databasePath
        };
        if (readOnly) builder["Mode"] = "Read";
        var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private IReadOnlyList<WorkerOption> LoadLookup(string sql, string noneLabel, string fallbackPrefix)
    {
        var list = new List<WorkerOption> { new(0, noneLabel) };
        try
        {
            using var connection = OpenConnection(readOnly: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (reader.IsDBNull(0)) continue;
                var id = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
                var label = reader.IsDBNull(1)
                    ? $"{fallbackPrefix} #{id}"
                    : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? $"{fallbackPrefix} #{id}";
                list.Add(new WorkerOption(id, label));
            }
        }
        catch
        {
            // Keep fallback "None" entry if optional lookup table is missing
        }
        return list.ToArray();
    }

    private IReadOnlyList<WorkerOption> LoadMatchTypesLookup()
    {
        var queries = new[]
        {
            "SELECT [UID], [MatchName] FROM [tblMatchType] ORDER BY [MatchName]",
            "SELECT [UID], [RecordName] FROM [tblMatchType] ORDER BY [RecordName]",
            "SELECT [UID], [MatchName] FROM [tblMatch] ORDER BY [MatchName]"
        };

        foreach (var sql in queries)
        {
            var result = LoadLookup(sql, "None", "Match Type");
            if (result.Count > 1) return result;
        }
        return [new(0, "None")];
    }

    private string BuildDefaultRecordName()
    {
        var company = _selectedCompanyUid > 0
            ? Companies.FirstOrDefault(c => c.Code == _selectedCompanyUid)?.Label
            : null;
        var year = (_awardsYear ?? "").Trim();

        if (!string.IsNullOrWhiteSpace(company) && !string.IsNullOrWhiteSpace(year))
            return $"{company} - {year} Awards";
        if (!string.IsNullOrWhiteSpace(company))
            return $"{company} Awards";
        return year;
    }

    private void GenerateAutoName()
    {
        var generated = BuildDefaultRecordName();
        if (string.IsNullOrWhiteSpace(generated))
        {
            PwrMessageBox.ShowWarning("Select a Company and enter an Awards Year first.", "Auto Name");
            return;
        }
        RecordName = generated;
        Status = $"Record name set to '{generated}'.";
    }

    private void LoadRecord(int fedUid, short year, string? recordName)
    {
        _isLoading = true;
        try
        {
            using var connection = OpenConnection(readOnly: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT [RecordName], [FedUID], [AwardsYear],
                       [MaleOverallWrestler], [MaleYoungWrestler], [MaleVeteranWrestler], [MaleTagTeam1], [MaleTagTeam2],
                       [MaleManager], [MalePlayByPlay], [MaleColourCommentator], [MaleReferee],
                       [FemaleOverallWrestler], [FemaleYoungWrestler], [FemaleVeteranWrestler], [FemaleTagTeam1], [FemaleTagTeam2],
                       [FemaleManager], [FemalePlayByPlay], [FemaleColourCommentator], [FemaleReferee],
                       [CardOfTheYearEvent],
                       [MatchOfTheYearCard], [MatchOfTheYearType],
                       [MatchOfTheYearCompetitor1], [MatchOfTheYearCompetitor2], [MatchOfTheYearCompetitor3],
                       [MatchOfTheYearCompetitor4], [MatchOfTheYearCompetitor5], [MatchOfTheYearCompetitor6],
                       [MatchOfTheYearTeam1], [MatchOfTheYearTeam2], [MatchOfTheYearTeam3],
                       [MatchOfTheYearTeam4], [MatchOfTheYearTeam5], [MatchOfTheYearTeam6]
                FROM [tblEndOfYearCompanyAwards]
                WHERE [FedUID] = ? AND [AwardsYear] = ?
                """;
            cmd.Parameters.Add("?", OleDbType.Integer).Value = fedUid;
            cmd.Parameters.Add("?", OleDbType.SmallInt).Value = year;

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                ResetForNewEntry();
                Status = "Selected Company End of Year Awards record was not found. Creating a new record.";
                return;
            }

            static string Str(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? "" : Convert.ToString(rd.GetValue(idx), CultureInfo.InvariantCulture) ?? "";
            static int Int(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture);

            _recordName = Str(r, 0);
            _originalRecordName = string.IsNullOrWhiteSpace(recordName) ? _recordName : recordName;
            _originalFedUid = fedUid;
            _originalAwardsYear = year;
            _selectedCompanyUid = Int(r, 1);
            _awardsYear = Int(r, 2).ToString(CultureInfo.InvariantCulture);

            _maleOverallWrestler = Int(r, 3);
            _maleYoungWrestler = Int(r, 4);
            _maleVeteranWrestler = Int(r, 5);
            _maleTagTeam1 = Int(r, 6);
            _maleTagTeam2 = Int(r, 7);
            _maleManager = Int(r, 8);
            _malePlayByPlay = Int(r, 9);
            _maleColourCommentator = Int(r, 10);
            _maleReferee = Int(r, 11);

            _femaleOverallWrestler = Int(r, 12);
            _femaleYoungWrestler = Int(r, 13);
            _femaleVeteranWrestler = Int(r, 14);
            _femaleTagTeam1 = Int(r, 15);
            _femaleTagTeam2 = Int(r, 16);
            _femaleManager = Int(r, 17);
            _femalePlayByPlay = Int(r, 18);
            _femaleColourCommentator = Int(r, 19);
            _femaleReferee = Int(r, 20);

            _cardOfTheYearEvent = Int(r, 21);

            _matchOfTheYearCard = Int(r, 22);
            _matchOfTheYearType = Int(r, 23);
            _matchOfTheYearCompetitor1 = Int(r, 24);
            _matchOfTheYearCompetitor2 = Int(r, 25);
            _matchOfTheYearCompetitor3 = Int(r, 26);
            _matchOfTheYearCompetitor4 = Int(r, 27);
            _matchOfTheYearCompetitor5 = Int(r, 28);
            _matchOfTheYearCompetitor6 = Int(r, 29);
            _matchOfTheYearTeam1 = Int(r, 30);
            _matchOfTheYearTeam2 = Int(r, 31);
            _matchOfTheYearTeam3 = Int(r, 32);
            _matchOfTheYearTeam4 = Int(r, 33);
            _matchOfTheYearTeam5 = Int(r, 34);
            _matchOfTheYearTeam6 = Int(r, 35);

            _isDirty = false;
            NotifyAll();
            Status = $"Loaded Company End of Year Awards '{_recordName}'.";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void ResetForNewEntry()
    {
        _isLoading = true;
        try
        {
            _originalFedUid = null;
            _originalAwardsYear = null;
            _originalRecordName = null;
            _recordName = "";
            _selectedCompanyUid = 0;
            _awardsYear = DateTime.Today.Year.ToString(CultureInfo.InvariantCulture);

            _maleOverallWrestler = 0;
            _maleYoungWrestler = 0;
            _maleVeteranWrestler = 0;
            _maleTagTeam1 = 0;
            _maleTagTeam2 = 0;
            _maleManager = 0;
            _malePlayByPlay = 0;
            _maleColourCommentator = 0;
            _maleReferee = 0;

            _femaleOverallWrestler = 0;
            _femaleYoungWrestler = 0;
            _femaleVeteranWrestler = 0;
            _femaleTagTeam1 = 0;
            _femaleTagTeam2 = 0;
            _femaleManager = 0;
            _femalePlayByPlay = 0;
            _femaleColourCommentator = 0;
            _femaleReferee = 0;

            _cardOfTheYearEvent = 0;

            _matchOfTheYearCard = 0;
            _matchOfTheYearType = 0;
            _matchOfTheYearCompetitor1 = 0;
            _matchOfTheYearCompetitor2 = 0;
            _matchOfTheYearCompetitor3 = 0;
            _matchOfTheYearCompetitor4 = 0;
            _matchOfTheYearCompetitor5 = 0;
            _matchOfTheYearCompetitor6 = 0;
            _matchOfTheYearTeam1 = 0;
            _matchOfTheYearTeam2 = 0;
            _matchOfTheYearTeam3 = 0;
            _matchOfTheYearTeam4 = 0;
            _matchOfTheYearTeam5 = 0;
            _matchOfTheYearTeam6 = 0;

            _isDirty = false;
            NotifyAll();
            Status = "Ready to create a new Company End of Year Awards record.";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(SelectedCompanyUid));
        OnPropertyChanged(nameof(AwardsYear));

        OnPropertyChanged(nameof(MaleOverallWrestler));
        OnPropertyChanged(nameof(MaleYoungWrestler));
        OnPropertyChanged(nameof(MaleVeteranWrestler));
        OnPropertyChanged(nameof(MaleTagTeam1));
        OnPropertyChanged(nameof(MaleTagTeam2));
        OnPropertyChanged(nameof(MaleManager));
        OnPropertyChanged(nameof(MalePlayByPlay));
        OnPropertyChanged(nameof(MaleColourCommentator));
        OnPropertyChanged(nameof(MaleReferee));

        OnPropertyChanged(nameof(FemaleOverallWrestler));
        OnPropertyChanged(nameof(FemaleYoungWrestler));
        OnPropertyChanged(nameof(FemaleVeteranWrestler));
        OnPropertyChanged(nameof(FemaleTagTeam1));
        OnPropertyChanged(nameof(FemaleTagTeam2));
        OnPropertyChanged(nameof(FemaleManager));
        OnPropertyChanged(nameof(FemalePlayByPlay));
        OnPropertyChanged(nameof(FemaleColourCommentator));
        OnPropertyChanged(nameof(FemaleReferee));

        OnPropertyChanged(nameof(CardOfTheYearEvent));

        OnPropertyChanged(nameof(MatchOfTheYearCard));
        OnPropertyChanged(nameof(MatchOfTheYearType));
        OnPropertyChanged(nameof(MatchOfTheYearCompetitor1));
        OnPropertyChanged(nameof(MatchOfTheYearCompetitor2));
        OnPropertyChanged(nameof(MatchOfTheYearCompetitor3));
        OnPropertyChanged(nameof(MatchOfTheYearCompetitor4));
        OnPropertyChanged(nameof(MatchOfTheYearCompetitor5));
        OnPropertyChanged(nameof(MatchOfTheYearCompetitor6));
        OnPropertyChanged(nameof(MatchOfTheYearTeam1));
        OnPropertyChanged(nameof(MatchOfTheYearTeam2));
        OnPropertyChanged(nameof(MatchOfTheYearTeam3));
        OnPropertyChanged(nameof(MatchOfTheYearTeam4));
        OnPropertyChanged(nameof(MatchOfTheYearTeam5));
        OnPropertyChanged(nameof(MatchOfTheYearTeam6));
    }

    private static byte ClampByte(int value) => (byte)Math.Clamp(value, 0, 255);

    private void AddAwardParameters(OleDbCommand cmd, string recordName, short year)
    {
        cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = recordName;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _selectedCompanyUid;
        cmd.Parameters.Add("?", OleDbType.SmallInt).Value = year;

        cmd.Parameters.Add("?", OleDbType.Integer).Value = _maleOverallWrestler;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _maleYoungWrestler;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _maleVeteranWrestler;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _maleTagTeam1;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _maleTagTeam2;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _maleManager;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _malePlayByPlay;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _maleColourCommentator;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _maleReferee;

        cmd.Parameters.Add("?", OleDbType.Integer).Value = _femaleOverallWrestler;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _femaleYoungWrestler;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _femaleVeteranWrestler;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _femaleTagTeam1;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _femaleTagTeam2;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _femaleManager;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _femalePlayByPlay;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _femaleColourCommentator;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _femaleReferee;

        cmd.Parameters.Add("?", OleDbType.Integer).Value = _cardOfTheYearEvent;

        cmd.Parameters.Add("?", OleDbType.Integer).Value = _matchOfTheYearCard;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _matchOfTheYearType;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _matchOfTheYearCompetitor1;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _matchOfTheYearCompetitor2;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _matchOfTheYearCompetitor3;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _matchOfTheYearCompetitor4;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _matchOfTheYearCompetitor5;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _matchOfTheYearCompetitor6;
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_matchOfTheYearTeam1);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_matchOfTheYearTeam2);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_matchOfTheYearTeam3);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_matchOfTheYearTeam4);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_matchOfTheYearTeam5);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_matchOfTheYearTeam6);
    }

    private void SaveRecord(bool closeAfterSave)
    {
        if (_selectedCompanyUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select a Company before saving.", "Company End of Year Awards");
            return;
        }

        if (!short.TryParse(_awardsYear?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var year) || year < 1900 || year > 2500)
        {
            PwrMessageBox.ShowWarning("Enter a valid Awards Year (for example, 2025).", "Company End of Year Awards");
            return;
        }

        var recordName = (_recordName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(recordName))
        {
            recordName = BuildDefaultRecordName();
            RecordName = recordName;
        }

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (_originalFedUid.HasValue && _originalAwardsYear.HasValue)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblEndOfYearCompanyAwards]
                    SET [RecordName] = ?, [FedUID] = ?, [AwardsYear] = ?,
                        [MaleOverallWrestler] = ?, [MaleYoungWrestler] = ?, [MaleVeteranWrestler] = ?, [MaleTagTeam1] = ?, [MaleTagTeam2] = ?,
                        [MaleManager] = ?, [MalePlayByPlay] = ?, [MaleColourCommentator] = ?, [MaleReferee] = ?,
                        [FemaleOverallWrestler] = ?, [FemaleYoungWrestler] = ?, [FemaleVeteranWrestler] = ?, [FemaleTagTeam1] = ?, [FemaleTagTeam2] = ?,
                        [FemaleManager] = ?, [FemalePlayByPlay] = ?, [FemaleColourCommentator] = ?, [FemaleReferee] = ?,
                        [CardOfTheYearEvent] = ?,
                        [MatchOfTheYearCard] = ?, [MatchOfTheYearType] = ?,
                        [MatchOfTheYearCompetitor1] = ?, [MatchOfTheYearCompetitor2] = ?, [MatchOfTheYearCompetitor3] = ?,
                        [MatchOfTheYearCompetitor4] = ?, [MatchOfTheYearCompetitor5] = ?, [MatchOfTheYearCompetitor6] = ?,
                        [MatchOfTheYearTeam1] = ?, [MatchOfTheYearTeam2] = ?, [MatchOfTheYearTeam3] = ?,
                        [MatchOfTheYearTeam4] = ?, [MatchOfTheYearTeam5] = ?, [MatchOfTheYearTeam6] = ?
                    WHERE [FedUID] = ? AND [AwardsYear] = ?
                    """;
                AddAwardParameters(cmd, recordName, year);
                cmd.Parameters.Add("?", OleDbType.Integer).Value = _originalFedUid.Value;
                cmd.Parameters.Add("?", OleDbType.SmallInt).Value = _originalAwardsYear.Value;
                cmd.ExecuteNonQuery();

                _originalFedUid = _selectedCompanyUid;
                _originalAwardsYear = year;
                _originalRecordName = recordName;
            }
            else
            {
                using (var dupCmd = connection.CreateCommand())
                {
                    dupCmd.CommandText = "SELECT COUNT(*) FROM [tblEndOfYearCompanyAwards] WHERE [FedUID] = ? AND [AwardsYear] = ?";
                    dupCmd.Parameters.Add("?", OleDbType.Integer).Value = _selectedCompanyUid;
                    dupCmd.Parameters.Add("?", OleDbType.SmallInt).Value = year;
                    var existing = Convert.ToInt32(dupCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                    if (existing > 0)
                    {
                        PwrMessageBox.ShowWarning($"Company End of Year Awards for this company in {year} already exists.", "Company End of Year Awards");
                        return;
                    }
                }

                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblEndOfYearCompanyAwards]
                    ([RecordName], [FedUID], [AwardsYear],
                     [MaleOverallWrestler], [MaleYoungWrestler], [MaleVeteranWrestler], [MaleTagTeam1], [MaleTagTeam2],
                     [MaleManager], [MalePlayByPlay], [MaleColourCommentator], [MaleReferee],
                     [FemaleOverallWrestler], [FemaleYoungWrestler], [FemaleVeteranWrestler], [FemaleTagTeam1], [FemaleTagTeam2],
                     [FemaleManager], [FemalePlayByPlay], [FemaleColourCommentator], [FemaleReferee],
                     [CardOfTheYearEvent],
                     [MatchOfTheYearCard], [MatchOfTheYearType],
                     [MatchOfTheYearCompetitor1], [MatchOfTheYearCompetitor2], [MatchOfTheYearCompetitor3],
                     [MatchOfTheYearCompetitor4], [MatchOfTheYearCompetitor5], [MatchOfTheYearCompetitor6],
                     [MatchOfTheYearTeam1], [MatchOfTheYearTeam2], [MatchOfTheYearTeam3],
                     [MatchOfTheYearTeam4], [MatchOfTheYearTeam5], [MatchOfTheYearTeam6])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                AddAwardParameters(cmd, recordName, year);
                cmd.ExecuteNonQuery();

                _originalFedUid = _selectedCompanyUid;
                _originalAwardsYear = year;
                _originalRecordName = recordName;
            }

            _isDirty = false;
            OnPropertyChanged(nameof(IsExistingRecord));
            OnPropertyChanged(nameof(ScreenSubtitle));

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNewEntry();
                Status = $"Saved '{recordName}'. Ready for another entry.";
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Unable to save Company End of Year Awards.\n\n{ex.Message}", "Company End of Year Awards");
        }
    }

    private void DeleteRecord()
    {
        if (!_originalFedUid.HasValue || !_originalAwardsYear.HasValue) return;

        if (!PwrMessageBox.Confirm($"Delete Company End of Year Awards '{_recordName}'?", "Delete Company Awards"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblEndOfYearCompanyAwards] WHERE [FedUID] = ? AND [AwardsYear] = ?";
            cmd.Parameters.Add("?", OleDbType.Integer).Value = _originalFedUid.Value;
            cmd.Parameters.Add("?", OleDbType.SmallInt).Value = _originalAwardsYear.Value;
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Unable to delete Company End of Year Awards.\n\n{ex.Message}", "Company End of Year Awards");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Company End of Year Awards record?", "Unsaved Changes"))
            return;
        _back();
    }
}