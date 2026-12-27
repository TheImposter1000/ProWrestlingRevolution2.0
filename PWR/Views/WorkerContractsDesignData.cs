using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using PWR.Database;
using PWR.Editor;
using PWR.ViewModels;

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
    public BitmapSource? ContractCompanyLogo => null;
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
                }, "Contract 1")
        };
        ContractOptions = WorkerContractPresentation.Selection(previews,
            [new WorkerOption(7, "Dynamic National Alliance")]);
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
        if (column == "Employer")
        {
            field.Load(7, typeof(int),
                codedOptions: [new WorkerOption(7, "Dynamic National Alliance")]);
            return field;
        }
        if (column == "GimmickBasis")
        {
            field.Load((byte)1, typeof(byte),
                codedOptions: DatabaseClassificationCatalog.WorkerProfile.GimmickBasis);
            return field;
        }
        if (column == "GimmickRating")
        {
            field.Load((byte)4, typeof(byte), codedOptions:
                [new WorkerOption(4, "Very Good")]);
            return field;
        }
        if (column == "GimmickStatus")
        {
            field.Load((byte)2, typeof(byte), codedOptions:
                [new WorkerOption(2, "Established")]);
            return field;
        }
        if (column == "Mask")
        {
            field.Load((byte)0, typeof(byte),
                codedOptions: DatabaseClassificationCatalog.WorkerProfile.Mask);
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
