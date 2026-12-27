using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;

namespace PWR.ViewModels;

public sealed class CompanyProductionViewModel : ViewModelBase
{
    private readonly CompanyRecordsDatabaseService _database;
    private readonly object _companyUid;
    private readonly Action _back;
    private readonly string _tableName;
    private CompanyRecordData _data;
    private IReadOnlyList<CompanyEditableField> _allFields = [];
    private bool _available;
    private string _status = "";

    public CompanyEditableField Merchandising { get; private set; } = null!;
    public CompanyEditableField ProductionValues { get; private set; } = null!;
    public CompanyEditableField LiveEventExperience { get; private set; } = null!;
    public CompanyEditableField BroadcastQuality { get; private set; } = null!;
    public CompanyEditableField Music { get; private set; } = null!;

    public string NavigationButtonLabel => "COMPANY SECTIONS";
    public Action<string>? NavigateSection { get; set; }
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }

    public bool Available { get => _available; private set => Set(ref _available, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public bool IsDirty => _allFields.Any(item => item.IsDirty);

    public ICommand SaveCommand { get; }
    public ICommand BackCommand { get; }

    public CompanyProductionViewModel(string databasePath, object companyUid, Action back)
    {
        _database = new CompanyRecordsDatabaseService(databasePath);
        _companyUid = companyUid;
        _back = back;

        Navigation = CompanySectionCatalog.Sections
            .Select(s => new WorkerEditorNavigationItem(s.Key, s.Label, new RelayCommand(() => NavigateTo(s.Key))))
            .ToArray();

        SaveCommand = new RelayCommand(Save);
        BackCommand = new RelayCommand(GoBack);

        // Read tblCompanyDeptProduction (default in PWRDefault.mdb), falling back to tblDeptProduction if renamed.
        var primary = _database.Read("tblCompanyDeptProduction", multipleRecords: false, _companyUid);
        if (primary.Available)
        {
            _tableName = "tblCompanyDeptProduction";
            _data = primary;
        }
        else
        {
            _tableName = "tblDeptProduction";
            _data = _database.Read("tblDeptProduction", multipleRecords: false, _companyUid);
        }

        BuildFields();
    }

    private void BuildFields()
    {
        Available = _data.Available;
        Status = _data.Error ?? $"Editing Production for {_data.CompanyDisplayName}.";
        var values = _data.Rows.FirstOrDefault()?.Values
            ?? new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        var fields = new List<CompanyEditableField>(5);
        CompanyEditableField Make(string col, string label)
        {
            values.TryGetValue(col, out var raw);
            var item = new CompanyEditableField(col, label, CompanyFieldKind.CodedSelection, raw, DatabaseClassificationCatalog.CompanyRecords.ProductionOptionsFor(col), 1);
            fields.Add(item);
            return item;
        }

        Merchandising = Make("Merchandising", "Merchandising");
        ProductionValues = Make("ProductionValues", "Production Values");
        LiveEventExperience = Make("LiveEventExperience", "Live Event Experience");
        BroadcastQuality = Make("BroadcastQuality", "Broadcast Quality");
        Music = Make("Music", "Music");

        _allFields = fields;
    }

    private void Save()
    {
        if (!Available) return;
        try
        {
            var payload = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in _allFields)
            {
                if (!DatabaseClassificationCatalog.Contains(DatabaseClassificationCatalog.CompanyRecords.ProductionOptionsFor(item.Column), item.SelectedCode))
                    throw new InvalidOperationException($"Choose a valid {item.Label} classification (stored code {item.SelectedCode}) before saving.");
                payload[item.Column] = item.ToDatabaseValue();
            }

            _database.Save(_tableName, multipleRecords: false, _companyUid, _companyUid, payload);
            foreach (var item in _allFields)
                item.MarkClean();

            Status = $"Saved Production for {_data.CompanyDisplayName}.";
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            MessageBox.Show(Status, "Company Editor", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void NavigateTo(string key)
    {
        if (key.Equals("production", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("deptproduction", StringComparison.OrdinalIgnoreCase))
            return;
        if (!ConfirmDiscard()) return;
        NavigateSection?.Invoke(key);
    }

    private void GoBack()
    {
        if (!ConfirmDiscard()) return;
        _back();
    }

    private bool ConfirmDiscard() =>
        !IsDirty || MessageBox.Show("You have unsaved Production changes. Leave without saving?",
            "Company Editor", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
}