using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using PWR.Editor;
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
