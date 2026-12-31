using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using PWR.Database;
using PWR.Editor;
using PWR.ViewModels;
using PWR.Services;

namespace PWR.Views;

/// <summary>
/// Designer preview uses all 49 user-editable fields in the actual 51-column
/// tblContract structure (UID and Employee are managed foreign/key fields).
/// Nothing in this preview is written to Access.
/// </summary>
public sealed class WorkerContractsDesignData
{
    public bool Available => true;
    public string Status => "Contract details are loaded from tblContract.";
    public string ContractCompanyName => "Dynamic National Alliance";
    public BitmapSource? ContractCompanyLogo => SkinAssets.Placeholder;
    public BitmapSource? ContractWorkerPortrait => SkinAssets.Placeholder;
    public bool CanPickContractPicture => true;
    public string NavigationButtonLabel => "WORKER SECTIONS";
    public string ContractSelectionColumnHeader => "COMPANY";
    public IReadOnlyList<WorkerOption> EmployeeOptions { get; } =
        [new WorkerOption(1, "Paxton Grey"), new WorkerOption(2, "Dorian Vale")];
    public int? SelectedEmployeeUid { get; set; } = 1;
    public bool CanChangeEmployee => true;
    public bool CanChangeEmployer => true;
    public bool HasUnmappedContractFields => false;
    public IReadOnlyList<WorkerGeneralField> ContractUnmappedFields => [];
    public IReadOnlyList<WorkerContractListItem> ContractOptions { get; }
    public WorkerContractListItem? SelectedContract { get; set; }
    public IReadOnlyList<WorkerContractPanel> ContractPanels { get; } = MakePanels();
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; } =
        WorkerSectionCatalog.Sections.Select(section =>
            new WorkerEditorNavigationItem(section.Key, section.Label,
                new RelayCommand(() => { }))).ToArray();

    public ICommand ContractOpenCommand { get; } = new RelayCommand(() => { });
    public ICommand ContractNewCommand { get; } = new RelayCommand(() => { });
    public ICommand ContractSelectionCommand { get; } = new RelayCommand(() => { });
    public ICommand ContractDeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });

    public WorkerContractsDesignData()
    {
        var previews = new[]
        {
            new WorkerSectionRow(1,
                new Dictionary<string, object?>
                {
                    ["Employee"] = 1,
                    ["Employer"] = 7,
                    ["ContractType"] = (byte)1,
                    ["ContractBegins"] = new DateTime(2010, 1, 1),
                    ["ExpiresIn"] = 24
                }, "Contract 1"),
            new WorkerSectionRow(2, new Dictionary<string, object?>
            {
                ["Employee"] = 1, ["Employer"] = 8,
                ["ContractType"] = (byte)2, ["ContractBegins"] = new DateTime(2009, 6, 1),
                ["ExpiresIn"] = 12
            }, "Contract 2")
        };
        ContractOptions = WorkerContractPresentation.Selection(previews,
            [new WorkerOption(7, "Dynamic National Alliance"), new WorkerOption(8, "Crownline Pro Wrestling")]);
        SelectedContract = ContractOptions[0];
    }

    private static IReadOnlyList<WorkerContractPanel> MakePanels()
    {
        var fields = WorkerContractPresentation.Layout
            .SelectMany(section => section.Columns)
            .Select(CreateField)
            .ToArray();
        return WorkerContractPresentation.Panels(fields);
    }

    private static WorkerGeneralField CreateField(string column)
    {
        var label = WorkerContractPresentation.Labels.TryGetValue(column, out var known)
            ? known : column;
        var field = new WorkerGeneralField(column, label);
        var flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Exclusive", "Touring", "OnLoan", "Developmental", "IronClad",
            "CreativeControl", "HiringVeto", "WageMatching", "TravelCover",
            "Wrestler", "PartTime", "RoleManager", "Personality", "PlayByPlay",
            "ColourCommentator", "Referee", "Producer"
        };
        if (flags.Contains(column))
        {
            field.Load(column is "Exclusive" or "Wrestler" or "Personality",
                typeof(bool));
            return field;
        }
        if (column == "ContractBegins")
        {
            field.Load(new DateTime(2010, 1, 1), typeof(DateTime));
            return field;
        }
        var text = column switch
        {
            "Name" => "Paxton Grey",
            "ShortName" => "Grey",
            "Picture" => "Paxton_Grey.png",
            "Gimmick" => "The Visionary",
            "Biography" => "Contract biography and additional worker information.",
            _ => null
        };
        if (text is not null)
        {
            field.Load(text, typeof(string));
            return field;
        }
        if (column is "Employer" or "Manager" or "Moveset" or "Brand" or "Division")
        {
            IReadOnlyList<WorkerOption> choices = column switch
            {
                "Employer" => [new WorkerOption(7, "Dynamic National Alliance"), new WorkerOption(8, "Crownline Pro Wrestling")],
                "Manager" => [new WorkerOption(0, "None"), new WorkerOption(1, "Sample Manager")],
                "Moveset" => [new WorkerOption(0, "None"), new WorkerOption(1, "Standard Moveset")],
                "Brand" => [new WorkerOption(0, "None"), new WorkerOption(1, "Elite")],
                _ => [new WorkerOption(0, "None"), new WorkerOption(1, "Men's Division")]
            };
            field.Load(column == "Employer" ? 7 : 1, typeof(int), codedOptions: choices);
            return field;
        }
        if (WorkerContractPresentation.CodedOptions.TryGetValue(column, out var options))
        {
            int? code = column switch
            {
                "ExpiresIn" => 24, "AppearancesLeft" => 10,
                "GimmickRating" => 4, "GimmickStatus" => 2,
                "Mask" => 0, "Pay" => 2, "Momentum" => 6,
                _ => 1
            };
            if (!options.Any(option => option.Code == code))
                code = options.FirstOrDefault()?.Code;
            field.Load(code, typeof(int), codedOptions: options);
            return field;
        }
        var amount = column switch
        {
            "Wage" => 2500m,
            "Downside" => 500m,
            "BonusAmount" => 100m,
            "AppearancesLeft" => 12m,
            "ExpiresIn" => 24m,
            _ => 1m
        };
        field.Load(amount, typeof(decimal));
        return field;
    }
}
