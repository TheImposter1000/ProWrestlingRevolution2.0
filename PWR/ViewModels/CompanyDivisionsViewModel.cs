using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;

namespace PWR.ViewModels;

public sealed class CompanyDivisionsViewModel : ViewModelBase
{
    private readonly CompanyRecordsDatabaseService _database;
    private readonly object _companyUid;
    private readonly Action _back;
    private CompanyRecordData _data;
    private IReadOnlyList<CompanyEditableField> _allFields = [];
    private Action<string>? _navigateSection;
    private bool _available;
    private string _status = "";

    public CompanyEditableField Division1 { get; private set; } = null!;
    public CompanyEditableField Division2 { get; private set; } = null!;
    public CompanyEditableField Division3 { get; private set; } = null!;
    public CompanyEditableField Division4 { get; private set; } = null!;
    public CompanyEditableField Division5 { get; private set; } = null!;
    public CompanyEditableField Division6 { get; private set; } = null!;
    public CompanyEditableField Division7 { get; private set; } = null!;
    public CompanyEditableField Division8 { get; private set; } = null!;
    public CompanyEditableField Division9 { get; private set; } = null!;
    public CompanyEditableField Division10 { get; private set; } = null!;

    public string NavigationButtonLabel => "COMPANY SECTIONS";
    public Action<string>? NavigateSection
    {
        get => _navigateSection;
        set
        {
            if (Set(ref _navigateSection, value))
                OnPropertyChanged(nameof(ShowNavigationButton));
        }
    }
    public bool ShowNavigationButton => _navigateSection is not null;
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }

    public bool Available { get => _available; private set => Set(ref _available, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public bool IsDirty => _allFields.Any(item => item.IsDirty);

    public ICommand SaveCommand { get; }
    public ICommand BackCommand { get; }

    public CompanyDivisionsViewModel(string databasePath, object companyUid, Action back)
    {
        _database = new CompanyRecordsDatabaseService(databasePath);
        _companyUid = companyUid;
        _back = back;

        Navigation = CompanySectionCatalog.Sections
            .Select(s => new WorkerEditorNavigationItem(s.Key, s.Label, new RelayCommand(() => NavigateTo(s.Key))))
            .ToArray();

        SaveCommand = new RelayCommand(Save);
        BackCommand = new RelayCommand(GoBack);

        _data = _database.Read("tblCompanyProduct", multipleRecords: false, _companyUid);
        BuildFields();
    }

    private void BuildFields()
    {
        Available = _data.Available;
        Status = _data.Error ?? $"Editing Divisions for {_data.CompanyDisplayName}.";
        var values = _data.Rows.FirstOrDefault()?.Values
            ?? new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        var fields = new List<CompanyEditableField>(10);
        CompanyEditableField Make(string col, string label)
        {
            values.TryGetValue(col, out var raw);
            var item = new CompanyEditableField(col, label, CompanyFieldKind.Text, raw);
            fields.Add(item);
            return item;
        }

        Division1 = Make("Division1", "Division 1");
        Division2 = Make("Division2", "Division 2");
        Division3 = Make("Division3", "Division 3");
        Division4 = Make("Division4", "Division 4");
        Division5 = Make("Division5", "Division 5");
        Division6 = Make("Division6", "Division 6");
        Division7 = Make("Division7", "Division 7");
        Division8 = Make("Division8", "Division 8");
        Division9 = Make("Division9", "Division 9");
        Division10 = Make("Division10", "Division 10");

        _allFields = fields;
    }

    private void Save()
    {
        if (!Available) return;
        try
        {
            var payload = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in _allFields)
                payload[item.Column] = item.ToDatabaseValue();

            _database.Save("tblCompanyProduct", multipleRecords: false, _companyUid, _companyUid, payload);
            foreach (var item in _allFields)
                item.MarkClean();

            Status = $"Saved Divisions for {_data.CompanyDisplayName}.";
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            MessageBox.Show(Status, "Company Editor", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void NavigateTo(string key)
    {
        if (key.Equals("divisions", StringComparison.OrdinalIgnoreCase)) return;
        if (!ConfirmDiscard()) return;
        NavigateSection?.Invoke(key);
    }

    private void GoBack()
    {
        if (!ConfirmDiscard()) return;
        _back();
    }

    private bool ConfirmDiscard() =>
        !IsDirty || MessageBox.Show("You have unsaved Division changes. Leave without saving?",
            "Company Editor", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
}