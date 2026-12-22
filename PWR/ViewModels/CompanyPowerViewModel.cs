using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;

namespace PWR.ViewModels;

public sealed class CompanyPowerField : ViewModelBase
{
    private int _selectedCode;
    private int _initialCode;

    public string Column { get; }
    public string Label { get; }
    public IReadOnlyList<WorkerOption> Options { get; }

    public int SelectedCode
    {
        get => _selectedCode;
        set
        {
            if (Set(ref _selectedCode, value))
                OnPropertyChanged(nameof(IsDirty));
        }
    }

    public bool IsDirty => _selectedCode != _initialCode;

    public CompanyPowerField(string column, string label, IReadOnlyList<WorkerOption> options, int initialCode)
    {
        Column = column;
        Label = label;

        var list = options.ToList();
        if (list.All(o => o.Code != initialCode))
            list.Add(new WorkerOption(initialCode, "Existing value (" + initialCode.ToString(CultureInfo.InvariantCulture) + ")"));

        Options = list;
        _selectedCode = initialCode;
        _initialCode = initialCode;
    }

    public void MarkClean()
    {
        _initialCode = _selectedCode;
        OnPropertyChanged(nameof(IsDirty));
    }
}

public sealed record CompanyPowerPanel(string Title, IReadOnlyList<CompanyPowerField> Fields);

/// <summary>
/// ViewModel for the Company Power Structure screen (tblCompanyPower).
/// Maps all 29 editable columns across five themed panels.
/// </summary>
public sealed class CompanyPowerViewModel : ViewModelBase
{
    private readonly CompanyPowerDatabaseService _database;
    private readonly object _companyUid;
    private readonly Action _back;
    private CompanyPowerData _data;
    private IReadOnlyList<CompanyPowerField> _allFields = [];
    private IReadOnlyList<CompanyPowerPanel> _panels = [];
    private string _status = "";
    private bool _available;

    // Approved PWR ownership & founder classifications (016A. Company Ownership and Founders).
    public static IReadOnlyList<WorkerOption> OwnerTypeOptions { get; } =
    [
        new(0, "None"),
        new(1, "Lifetime"),
        new(2, "Purchased"),
        new(3, "CEO"),
        new(4, "Partnership")
    ];

    public static IReadOnlyList<WorkerOption> FoundersAreOptions { get; } =
    [
        new(0, "None"),
        new(1, "Preferred"),
        new(2, "Mandatory")
    ];

    public Action<string>? NavigateSection { get; set; }
    public string NavigationButtonLabel => "COMPANY SECTIONS";
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }

    public bool Available
    {
        get => _available;
        private set => Set(ref _available, value);
    }

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public IReadOnlyList<CompanyPowerPanel> Panels
    {
        get => _panels;
        private set => Set(ref _panels, value);
    }

    public bool IsDirty => _allFields.Any(item => item.IsDirty);

    public ICommand SaveCommand { get; }
    public ICommand BackCommand { get; }

    public CompanyPowerViewModel(string databasePath, object companyUid, Action back)
    {
        _database = new CompanyPowerDatabaseService(databasePath);
        _companyUid = companyUid;
        _back = back;
        _data = _database.Read(_companyUid);

        Navigation = CompanySectionCatalog.Sections
            .Select(section => new WorkerEditorNavigationItem(
                section.Key,
                section.Label,
                new RelayCommand(() => NavigateTo(section.Key))))
            .ToArray();

        SaveCommand = new RelayCommand(Save);
        BackCommand = new RelayCommand(GoBack);

        BuildFields();
    }

    private void BuildFields()
    {
        Available = _data.Available;
        Status = _data.Error ?? "";

        var workers = _data.WorkerOptions;
        var fields = new List<CompanyPowerField>();

        CompanyPowerField Make(string column, string label, IReadOnlyList<WorkerOption> options)
        {
            var initial = ReadInt(_data.Values, column);
            var item = new CompanyPowerField(column, label, options, initial);
            fields.Add(item);
            return item;
        }

        // Panel 0: Ownership & Founders (6 fields)
        var ownershipPanel = new CompanyPowerPanel("OWNERSHIP & FOUNDERS",
        [
            Make("OwnerType", "Owner Type", OwnerTypeOptions),
            Make("FoundersAre", "Founders Are", FoundersAreOptions),
            Make("Founder1", "Founder 1", workers),
            Make("Founder2", "Founder 2", workers),
            Make("Founder3", "Founder 3", workers),
            Make("Owner", "Owner", workers)
        ]);

        // Panel 1: Creative & Booking Team (6 fields)
        var creativePanel = new CompanyPowerPanel("CREATIVE & BOOKING TEAM",
        [
            Make("HeadBooker", "Head Booker", workers),
            Make("BookingTeam1", "Booking Team 1", workers),
            Make("BookingTeam2", "Booking Team 2", workers),
            Make("BookingTeam3", "Booking Team 3", workers),
            Make("BookingTeam4", "Booking Team 4", workers),
            Make("BookingTeam5", "Booking Team 5", workers)
        ]);

        // Panel 2: Locker Room Leaders (5 fields)
        var leadersPanel = new CompanyPowerPanel("LOCKER ROOM LEADERS",
        [
            Make("LockerRoomLeader1", "Locker Room Leader 1", workers),
            Make("LockerRoomLeader2", "Locker Room Leader 2", workers),
            Make("LockerRoomLeader3", "Locker Room Leader 3", workers),
            Make("LockerRoomLeader4", "Locker Room Leader 4", workers),
            Make("LockerRoomLeader5", "Locker Room Leader 5", workers)
        ]);

        // Panel 3: Chief Enforcers (3 fields)
        var enforcersPanel = new CompanyPowerPanel("CHIEF ENFORCERS",
        [
            Make("ChiefEnforcer1", "Chief Enforcer 1", workers),
            Make("ChiefEnforcer2", "Chief Enforcer 2", workers),
            Make("ChiefEnforcer3", "Chief Enforcer 3", workers)
        ]);

        // Panel 4: Department Heads & Backstage Staff (9 fields)
        var staffPanel = new CompanyPowerPanel("DEPARTMENT HEADS & BACKSTAGE STAFF",
        [
            Make("HeadOfTalentRelations", "Head of Talent Relations", workers),
            Make("MoraleOfficer", "Morale Officer", workers),
            Make("SeniorProducer", "Senior Producer", workers),
            Make("SeniorReferee", "Senior Referee", workers),
            Make("HeadMensTrainer", "Head Men's Trainer", workers),
            Make("HeadWomensTrainer", "Head Women's Trainer", workers),
            Make("TravelOrganiser", "Travel Organiser", workers),
            Make("Stooge", "Stooge", workers),
            Make("HeadOfTalentDevelopment", "Head of Talent Development", workers)
        ]);

        _allFields = fields;
        Panels = [ownershipPanel, creativePanel, leadersPanel, enforcersPanel, staffPanel];
    }

    private static int ReadInt(IReadOnlyDictionary<string, object?> values, string column)
    {
        if (!values.TryGetValue(column, out var raw) || raw is null || raw == DBNull.Value)
            return 0;
        try
        {
            return Convert.ToInt32(raw, CultureInfo.InvariantCulture);
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private void Save()
    {
        if (!Available) return;
        try
        {
            var payload = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in _allFields)
                payload[item.Column] = item.SelectedCode;

            _database.Save(_companyUid, payload);
            foreach (var item in _allFields)
                item.MarkClean();

            Status = $"Saved Power Structure for {_data.CompanyDisplayName}.";
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            MessageBox.Show(Status, "Company Editor", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void NavigateTo(string sectionKey)
    {
        if (string.Equals(sectionKey, "power", StringComparison.OrdinalIgnoreCase))
            return;
        if (!ConfirmDiscard()) return;
        NavigateSection?.Invoke(sectionKey);
    }

    private void GoBack()
    {
        if (!ConfirmDiscard()) return;
        _back();
    }

    private bool ConfirmDiscard()
    {
        if (!IsDirty) return true;
        var result = MessageBox.Show(
            "You have unsaved Power Structure changes. Leave without saving?",
            "Company Editor",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        return result == MessageBoxResult.Yes;
    }
}