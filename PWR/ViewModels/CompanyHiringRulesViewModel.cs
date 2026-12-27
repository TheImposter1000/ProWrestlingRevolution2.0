using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;

namespace PWR.ViewModels;

public sealed record CompanyHiringRuleItem(
    string RuleName,
    int RuleType,
    int RuleValue,
    int GenderApplicability)
{
    public string DisplayName => string.IsNullOrWhiteSpace(RuleName)
        ? DatabaseClassificationCatalog.CompanyRecords.LabelFor(DatabaseClassificationCatalog.CompanyRecords.HiringRuleType, RuleType)
        : RuleName;

    public string Subtitle =>
        $"{DatabaseClassificationCatalog.CompanyRecords.LabelFor(DatabaseClassificationCatalog.CompanyRecords.HiringRuleType, RuleType)}: {RuleValue} • {DatabaseClassificationCatalog.CompanyRecords.LabelFor(DatabaseClassificationCatalog.CompanyRecords.HiringGenderApplicability, GenderApplicability)}";
}

public sealed class CompanyHiringRulesViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly object _companyUid;
    private readonly Action _back;
    private IReadOnlyList<CompanyHiringRuleItem> _rules = [];
    private CompanyHiringRuleItem? _selectedRule;
    private IReadOnlyList<CompanyEditableField> _allFields = [];
    private string? _originalRuleName;
    private bool _suppressSelection;
    private bool _available = true;
    private string _status = "";

    public CompanyEditableField RuleName { get; private set; } = null!;
    public CompanyEditableField RuleType { get; private set; } = null!;
    public CompanyEditableField RuleValue { get; private set; } = null!;
    public CompanyEditableField GenderApplicability { get; private set; } = null!;

    public string NavigationButtonLabel => "COMPANY SECTIONS";
    public Action<string>? NavigateSection { get; set; }
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }

    public bool Available { get => _available; private set => Set(ref _available, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public IReadOnlyList<CompanyHiringRuleItem> Rules { get => _rules; private set => Set(ref _rules, value); }

    public CompanyHiringRuleItem? SelectedRule
    {
        get => _selectedRule;
        set
        {
            if (Equals(_selectedRule, value)) return;
            if (!_suppressSelection && IsDirty && !ConfirmDiscard())
            {
                OnPropertyChanged(nameof(SelectedRule));
                return;
            }
            _selectedRule = value;
            OnPropertyChanged(nameof(SelectedRule));
            OnPropertyChanged(nameof(HasSelection));
            if (!_suppressSelection)
                LoadSelectedOrNew();
        }
    }

    public bool HasSelection => _selectedRule is not null;
    public bool CanDelete => _originalRuleName is not null;
    public bool IsDirty => _allFields.Any(item => item.IsDirty);

    public ICommand AddCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public CompanyHiringRulesViewModel(string databasePath, object companyUid, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _companyUid = companyUid;
        _back = back;

        Navigation = CompanySectionCatalog.Sections
            .Select(s => new WorkerEditorNavigationItem(s.Key, s.Label, new RelayCommand(() => NavigateTo(s.Key))))
            .ToArray();

        AddCommand = new RelayCommand(AddNew);
        SaveCommand = new RelayCommand(Save);
        DeleteCommand = new RelayCommand(DeleteCurrent);
        BackCommand = new RelayCommand(GoBack);

        Reload(selectRuleName: null);
    }

    private OleDbConnection Open(bool writable = false)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = _databasePath
        };
        if (!writable) builder["Mode"] = "Read";
        var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private void Reload(string? selectRuleName)
    {
        _suppressSelection = true;
        try
        {
            var items = new List<CompanyHiringRuleItem>();
            using (var connection = Open())
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT [RuleName], [RuleType], [RuleValue], [GenderApplicability] FROM [tblHiringRules] WHERE [FedUID] = ?";
                cmd.Parameters.AddWithValue("@p1", Convert.ToInt32(_companyUid, CultureInfo.InvariantCulture));
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var name = reader.IsDBNull(0) ? "" : Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture) ?? "";
                    var type = reader.IsDBNull(1) ? 1 : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture);
                    var val = reader.IsDBNull(2) ? 0 : Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
                    var gender = reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture);
                    items.Add(new CompanyHiringRuleItem(name, type, val, gender));
                }
            }

            Available = true;
            Rules = items.OrderBy(r => r.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToArray();
            Status = $"{Rules.Count} hiring rule(s) loaded.";

            _selectedRule = selectRuleName is not null
                ? Rules.FirstOrDefault(r => string.Equals(r.RuleName, selectRuleName, StringComparison.OrdinalIgnoreCase)) ?? Rules.FirstOrDefault()
                : Rules.FirstOrDefault();

            OnPropertyChanged(nameof(SelectedRule));
            OnPropertyChanged(nameof(HasSelection));
        }
        catch (Exception ex)
        {
            Available = false;
            Rules = [];
            _selectedRule = null;
            Status = $"Unable to load tblHiringRules: {ex.Message}";
        }
        finally
        {
            _suppressSelection = false;
        }

        LoadSelectedOrNew();
    }

    private void LoadSelectedOrNew()
    {
        if (_selectedRule is not null)
        {
            _originalRuleName = _selectedRule.RuleName;
            BuildFields(_selectedRule.RuleName, _selectedRule.RuleType, _selectedRule.RuleValue, _selectedRule.GenderApplicability);
        }
        else
        {
            _originalRuleName = null;
            BuildFields("", 1, 0, 0);
        }
    }

    private void AddNew()
    {
        if (!Available) return;
        if (IsDirty && !ConfirmDiscard()) return;

        _suppressSelection = true;
        try
        {
            _selectedRule = null;
            OnPropertyChanged(nameof(SelectedRule));
            OnPropertyChanged(nameof(HasSelection));
        }
        finally
        {
            _suppressSelection = false;
        }

        _originalRuleName = null;
        BuildFields("", 1, 0, 0);
        Status = "Adding new Hiring Rule.";
    }

    private void BuildFields(string name, int type, int value, int gender)
    {
        RuleName = new CompanyEditableField("RuleName", "Rule Name", CompanyFieldKind.Text, name);
        RuleType = new CompanyEditableField("RuleType", "Rule Type", CompanyFieldKind.CodedSelection, type, DatabaseClassificationCatalog.CompanyRecords.HiringRuleType, 1);
        RuleValue = new CompanyEditableField("RuleValue", "Rule Value", CompanyFieldKind.Number, value);
        GenderApplicability = new CompanyEditableField("GenderApplicability", "Gender Applicability", CompanyFieldKind.CodedSelection, gender, DatabaseClassificationCatalog.CompanyRecords.HiringGenderApplicability, 0);

        _allFields = [RuleName, RuleType, RuleValue, GenderApplicability];

        OnPropertyChanged(nameof(RuleName));
        OnPropertyChanged(nameof(RuleType));
        OnPropertyChanged(nameof(RuleValue));
        OnPropertyChanged(nameof(GenderApplicability));
        OnPropertyChanged(nameof(CanDelete));
    }

    private void Save()
    {
        if (!Available) return;
        var name = RuleName.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show("Enter a Rule Name before saving.", "Hiring Rules", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var fedId = Convert.ToInt32(_companyUid, CultureInfo.InvariantCulture);
            var typeVal = RuleType.SelectedCode;
            var numVal = CompanyEditableField.ParseInt(RuleValue.Text, 0);
            var genderVal = GenderApplicability.SelectedCode;

            using var connection = Open(writable: true);
            if (_originalRuleName is not null)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "UPDATE [tblHiringRules] SET [RuleName] = ?, [RuleType] = ?, [RuleValue] = ?, [GenderApplicability] = ? WHERE [FedUID] = ? AND [RuleName] = ?";
                cmd.Parameters.AddWithValue("@p1", name);
                cmd.Parameters.AddWithValue("@p2", typeVal);
                cmd.Parameters.AddWithValue("@p3", numVal);
                cmd.Parameters.AddWithValue("@p4", genderVal);
                cmd.Parameters.AddWithValue("@p5", fedId);
                cmd.Parameters.AddWithValue("@p6", _originalRuleName);
                cmd.ExecuteNonQuery();
            }
            else
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "INSERT INTO [tblHiringRules] ([FedUID], [RuleName], [RuleType], [RuleValue], [GenderApplicability]) VALUES (?, ?, ?, ?, ?)";
                cmd.Parameters.AddWithValue("@p1", fedId);
                cmd.Parameters.AddWithValue("@p2", name);
                cmd.Parameters.AddWithValue("@p3", typeVal);
                cmd.Parameters.AddWithValue("@p4", numVal);
                cmd.Parameters.AddWithValue("@p5", genderVal);
                cmd.ExecuteNonQuery();
            }

            foreach (var item in _allFields) item.MarkClean();
            Reload(selectRuleName: name);
            Status = $"Saved hiring rule '{name}'.";
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            MessageBox.Show(Status, "Hiring Rules", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteCurrent()
    {
        if (_originalRuleName is null) return;
        if (MessageBox.Show($"Delete hiring rule '{_originalRuleName}'?", "Hiring Rules",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        try
        {
            using var connection = Open(writable: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblHiringRules] WHERE [FedUID] = ? AND [RuleName] = ?";
            cmd.Parameters.AddWithValue("@p1", Convert.ToInt32(_companyUid, CultureInfo.InvariantCulture));
            cmd.Parameters.AddWithValue("@p2", _originalRuleName);
            cmd.ExecuteNonQuery();

            _originalRuleName = null;
            Reload(selectRuleName: null);
            Status = "Deleted hiring rule.";
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            MessageBox.Show(Status, "Hiring Rules", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void NavigateTo(string key)
    {
        if (key.Equals("hiring", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("hiringrules", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("hiring_rules", StringComparison.OrdinalIgnoreCase))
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
        !IsDirty || MessageBox.Show("You have unsaved Hiring Rule changes. Leave without saving?",
            "Hiring Rules", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
}