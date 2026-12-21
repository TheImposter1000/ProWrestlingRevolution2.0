using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using PWR.Editor;
using PWR.Database;
using System.Windows.Media.Imaging;
using PWR.ViewModels;

namespace PWR.Views;

/// <summary>Sample data for the Visual Studio WPF designer. Does not access MDB files.</summary>
public abstract class WorkerDedicatedDesignData
{
    public bool Available => true;
    public string Status => "Designer preview. Ratings are loaded from the selected Access database when editing a worker.";
    public IReadOnlyDictionary<string, WorkerGeneralField> FieldMap { get; protected set; }
        = new Dictionary<string, WorkerGeneralField>();
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; } =
        WorkerSectionCatalog.Sections.Select(section =>
            new WorkerEditorNavigationItem(section.Key, section.Label,
                new RelayCommand(() => { }))).ToArray();
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand RefreshCommand { get; } = new RelayCommand(() => { });
}

public sealed class WorkerSkillsDesignData : WorkerDedicatedDesignData
{
    public WorkerSkillsDesignData()
    {
        var options = WorkerDropdownCatalog.Skills.Values.ToDictionary(
            x => x.Column, StringComparer.OrdinalIgnoreCase);
        FieldMap = WorkerSpecializedLayouts.SkillColumns.ToDictionary(name => name, name =>
        {
            var field = new WorkerGeneralField(name, Format(name));
            if (options.TryGetValue(name, out var dropdown))
                field.Load((byte)dropdown.DefaultCode, typeof(byte), codedOptions:
                    dropdown.Options.Select(o => new WorkerOption(o.Code, o.Label)).ToArray());
            else
                field.Load(65, typeof(int));
            return field;
        }, StringComparer.OrdinalIgnoreCase);
    }

    private static string Format(string name)
    {
        return System.Text.RegularExpressions.Regex.Replace(name, "([a-z])([A-Z])", "$1 $2");
    }
}

public sealed class WorkerPopularityDesignData : WorkerDedicatedDesignData
{
    public WorkerPopularityDesignData()
    {
        FieldMap = WorkerSpecializedLayouts.PopularityColumns
            .Select((name, index) => (name, index))
            .ToDictionary(t => t.name, t =>
            {
                var field = new WorkerGeneralField(t.name, t.name);
                field.Load((t.index % 10) * 8, typeof(int));
                return field;
            }, StringComparer.OrdinalIgnoreCase);
    }
}


public sealed class WorkerBusinessSkillsDesignData : WorkerDedicatedDesignData
{
    public IReadOnlyList<WorkerGeneralField> BusinessOwnerFields { get; }
    public IReadOnlyList<WorkerGeneralField> BusinessBookerFields { get; }

    public WorkerBusinessSkillsDesignData()
    {
        // Designer examples come from the approved PWR business code catalog.
        // At runtime the view model displays the actual selected MDB columns.
        var all = WorkerDropdownCatalog.Business.Values.Select(definition =>
        {
            var editorField = new WorkerGeneralField(definition.Column,
                System.Text.RegularExpressions.Regex.Replace(definition.Column,
                    "([a-z])([A-Z])", "$1 $2"));
            editorField.Load((byte)definition.DefaultCode, typeof(byte),
                codedOptions: definition.Options.Select(option =>
                    new WorkerOption(option.Code, option.Label)).ToArray());
            return editorField;
        }).ToArray();
        BusinessBookerFields = all.Where(entry =>
            entry.Column.Contains("Booker", StringComparison.OrdinalIgnoreCase)
            || entry.Column.Contains("Booking", StringComparison.OrdinalIgnoreCase)
            || entry.Column is "HiringPreference" or "FiringPreference" or "TitleReigns")
            .ToArray();
        BusinessOwnerFields = all.Except(BusinessBookerFields).ToArray();
    }
}

public sealed class WorkerHistoryDesignData : WorkerDedicatedDesignData
{
    public ICommand AddCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public string Header => "JOB HISTORY";
    public IReadOnlyList<WorkerSectionRow> Records { get; } =
    [
        new(1, new Dictionary<string, object?>(), "Designer preview: history record")
    ];
    public WorkerSectionRow? SelectedRecord { get; set; }
    public IReadOnlyList<WorkerGeneralField> Fields { get; }

    public WorkerHistoryDesignData()
    {
        var employment = new WorkerGeneralField("EmploymentType", "Employment Type");
        employment.Load((byte)1, typeof(byte),
            codedOptions: WorkerDropdownCatalog.JobHistory.Options.Select(option =>
                new WorkerOption(option.Code, option.Label)).ToArray());
        Fields =
        [
            PreviewText("RecordName", "Record Name"),
            PreviewText("Company", "Company"),
            employment,
            PreviewDate("StartDate", "Start Date"),
            PreviewDate("EndDate", "End Date")
        ];
    }

    private static WorkerGeneralField PreviewText(string column, string label)
    {
        var entry = new WorkerGeneralField(column, label);
        entry.Load(null, typeof(string));
        return entry;
    }

    private static WorkerGeneralField PreviewDate(string column, string label)
    {
        var entry = new WorkerGeneralField(column, label);
        entry.Load(null, typeof(DateTime));
        return entry;
    }
}

public sealed class WorkerAlterEgosDesignData : WorkerDedicatedDesignData
{
    public IReadOnlyList<WorkerSectionRow> Records { get; } =
    [
        new(1, new Dictionary<string, object?>(), "Designer preview: alter ego")
    ];
    public WorkerSectionRow? SelectedRecord { get; set; }
    public BitmapSource? AlterEgoPortrait => null;
    public ICommand AddCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand SelectPortraitCommand { get; } = new RelayCommand(() => { });
    public ICommand AlterEgoOpenCommand { get; } = new RelayCommand(() => { });
    public ICommand AlterEgoNewCommand { get; } = new RelayCommand(() => { });
    public ICommand AlterEgoSelectionCommand { get; } = new RelayCommand(() => { });
    public bool CanDelete => true;
    public IReadOnlyList<WorkerGeneralField> AlterEgoIdentityFields { get; }
    public IReadOnlyList<WorkerGeneralField> AlterEgoSettingsFields { get; }
    public WorkerGeneralField AlterEgoCompanyField => FieldMap["Company"];

    public WorkerAlterEgosDesignData()
    {
        // Real fields bind to the selected MDB at runtime. These placeholders
        // only let the WPF designer display every installed FieldPack control.
        AlterEgoIdentityFields =
        [
            PreviewText("RecordName", "Record Name"),
            PreviewText("Name", "Name"),
            PreviewText("ShortName", "Short Name"),
            PreviewText("Picture", "Picture")
        ];
        AlterEgoSettingsFields =
        [
            PreviewCoded("CompanyRestriction", "Company Restriction",
                [new WorkerOption(1, "In"), new WorkerOption(2, "All But In")]),
            PreviewNullableCoded("Company", "Company",
                [new WorkerOption(null, "No Restrictions")]),
            PreviewNumber("Usage", "Usage"),
            PreviewNullableCoded("Moveset", "Move Set", []),
            PreviewText("Gimmick", "Gimmick"),
            PreviewCoded("GimmickBasis", "Gimmick Basis", WorkerEditorLookups.GimmickBasis),
            PreviewCoded("Mask", "Mask", WorkerEditorLookups.Mask),
            PreviewNumber("MinAgeToUse", "Min Age To Use"),
            PreviewNumber("MaxAgeToUse", "Max Age To Use"),
            PreviewText("Biography", "Biography")
        ];
        FieldMap = AlterEgoIdentityFields.Concat(AlterEgoSettingsFields)
            .ToDictionary(field => field.Column, StringComparer.OrdinalIgnoreCase);
    }

    // Design-time company and moveset controls are real dropdowns, but company
    // records must only be retrieved from the selected MDB at runtime.
    private static WorkerGeneralField PreviewNullableCoded(
        string column, string label, IReadOnlyList<WorkerOption> options)
    {
        var entry = new WorkerGeneralField(column, label);
        entry.Load(null, typeof(int), codedOptions: options);
        return entry;
    }

    private static WorkerGeneralField PreviewText(string column, string label)
    {
        var entry = new WorkerGeneralField(column, label);
        entry.Load(null, typeof(string));
        return entry;
    }

    private static WorkerGeneralField PreviewNumber(string column, string label)
    {
        var entry = new WorkerGeneralField(column, label);
        entry.Load(null, typeof(int));
        return entry;
    }

    private static WorkerGeneralField PreviewCoded(string column, string label,
        IReadOnlyList<WorkerOption> options)
    {
        var entry = new WorkerGeneralField(column, label);
        entry.Load((byte)1, typeof(byte), codedOptions: options);
        return entry;
    }
}