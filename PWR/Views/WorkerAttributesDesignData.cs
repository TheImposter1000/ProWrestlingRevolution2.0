using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;
using PWR.Gameplay.Attributes;
using PWR.ViewModels;

namespace PWR.Views;

/// <summary>Actual attribute names and descriptions with editable in-memory flags.</summary>
public sealed class WorkerAttributesDesignData : WorkerDedicatedDesignData
{
    public bool MultipleRecords => true;
    public bool CanDelete => SelectedRecord is not null;
    public IReadOnlyList<WorkerSectionRow> Records { get; }
    public WorkerSectionRow? SelectedRecord { get; set; }
    public IReadOnlyList<WorkerOption> AvailableAttributes { get; }
    public int? AvailableAttributeCode { get; set; }
    public bool NewAttributeHidden { get; set; }
    public bool NewAttributePermanent { get; set; } = true;
    public string AvailableAttributeDescription =>
        AvailableAttributeCode is int code && WorkerAttributeRegistry.Definitions.TryGetValue(code, out var definition)
            ? definition.Description : "";
    public string CurrentAttributeDescription =>
        SelectedRecord?.Values.TryGetValue("Attribute", out var raw) == true && raw is int code
        && WorkerAttributeRegistry.Definitions.TryGetValue(code, out var definition) ? definition.Description : "";
    public ICommand AttributePerformanceCommand { get; } = new RelayCommand(() => { });
    public ICommand AttributePersonalityCommand { get; } = new RelayCommand(() => { });
    public ICommand AttributeAddictionsCommand { get; } = new RelayCommand(() => { });
    public ICommand AttributeMiscCommand { get; } = new RelayCommand(() => { });
    public ICommand AddCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });

    public WorkerAttributesDesignData()
    {
        var available = WorkerAttributeRegistry.Search(AttributeCategory.Performance)
            .OrderBy(definition => definition.AttributeUID).ToArray();
        AvailableAttributes = available.Select(definition => new WorkerOption(definition.AttributeUID, definition.Name)).ToArray();
        AvailableAttributeCode = AvailableAttributes.FirstOrDefault()?.Code;
        Records = available.Take(3).Select((definition, index) =>
            new WorkerSectionRow(index + 1, new Dictionary<string, object?>
            {
                ["Attribute"] = definition.AttributeUID, ["Hidden"] = index == 1, ["Permanent"] = index == 0
            }, definition.Name)).ToArray();
        SelectedRecord = Records.FirstOrDefault();
        var hidden = new WorkerGeneralField("Hidden", "Hidden", true);
        hidden.Load(false, typeof(bool));
        var permanent = new WorkerGeneralField("Permanent", "Permanent", true);
        permanent.Load(true, typeof(bool));
        FieldMap = new Dictionary<string, WorkerGeneralField>(StringComparer.OrdinalIgnoreCase)
        {
            ["Hidden"] = hidden, ["Permanent"] = permanent
        };
    }
}
