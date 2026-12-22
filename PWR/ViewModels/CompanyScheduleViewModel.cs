using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;

namespace PWR.ViewModels;

public sealed class CompanyScheduleViewModel : ViewModelBase
{
    private readonly CompanyRecordsDatabaseService _database;
    private readonly object _companyUid;
    private readonly Action _back;
    private CompanyRecordData _data;
    private bool _hasScheduleColumn;
    private bool _available;
    private string _status = "";

    public CompanyEditableField Schedule { get; private set; } = null!;

    public string NavigationButtonLabel => "COMPANY SECTIONS";
    public Action<string>? NavigateSection { get; set; }
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }

    public bool Available { get => _available; private set => Set(ref _available, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public bool IsDirty => Schedule is not null && Schedule.IsDirty;

    public ICommand SaveCommand { get; }
    public ICommand BackCommand { get; }

    public CompanyScheduleViewModel(string databasePath, object companyUid, Action back)
    {
        _database = new CompanyRecordsDatabaseService(databasePath);
        _companyUid = companyUid;
        _back = back;

        Navigation = CompanySectionCatalog.Sections
            .Select(s => new WorkerEditorNavigationItem(s.Key, s.Label, new RelayCommand(() => NavigateTo(s.Key))))
            .ToArray();

        SaveCommand = new RelayCommand(Save);
        BackCommand = new RelayCommand(GoBack);

        _data = _database.Read("tblCompany", multipleRecords: false, _companyUid);
        BuildFields();
    }

    private void BuildFields()
    {
        Available = _data.Available;
        _hasScheduleColumn = _data.Columns.Any(c => c.Name.Equals("Schedule", StringComparison.OrdinalIgnoreCase));
        var values = _data.Rows.FirstOrDefault()?.Values
            ?? new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        values.TryGetValue("Schedule", out var raw);
        Schedule = new CompanyEditableField("Schedule", "Schedule", CompanyFieldKind.Text, raw);

        Status = _data.Error ?? $"Editing Schedule for {_data.CompanyDisplayName}.";
    }

    private void Save()
    {
        if (!Available) return;
        try
        {
            if (_hasScheduleColumn)
            {
                var payload = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Schedule"] = Schedule.ToDatabaseValue()
                };
                _database.Save("tblCompany", multipleRecords: false, _companyUid, _companyUid, payload);
                Schedule.MarkClean();
                Status = $"Saved Schedule for {_data.CompanyDisplayName}.";
            }
            else
            {
                Schedule.MarkClean();
                Status = "Schedule updated (add a 'Schedule' column to tblCompany to persist to MDB).";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            MessageBox.Show(Status, "Company Editor", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void NavigateTo(string key)
    {
        if (key.Equals("schedule", StringComparison.OrdinalIgnoreCase)) return;
        if (!ConfirmDiscard()) return;
        NavigateSection?.Invoke(key);
    }

    private void GoBack()
    {
        if (!ConfirmDiscard()) return;
        _back();
    }

    private bool ConfirmDiscard() =>
        !IsDirty || MessageBox.Show("You have unsaved Schedule changes. Leave without saving?",
            "Company Editor", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
}