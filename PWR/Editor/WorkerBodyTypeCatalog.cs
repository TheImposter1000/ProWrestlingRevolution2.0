using System;
using System.Collections.Generic;
using System.Linq;

namespace PWR.Editor;

/// <summary>
/// A display label paired with the numeric value used by PWR data.
/// The code is independent of its position in a WPF ComboBox.
/// </summary>
public sealed record WorkerBodyTypeOption(int Code, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// Approved PWR body type translations. These codes are PWR's explicitly
/// approved 0-based assignments, not a claim about TEW IX's unverified mapping.
/// New body types are appended from code 8, never inserted into codes 0 through 7.
/// </summary>
public static class WorkerBodyTypeCatalog
{
    public const int FirstAdditionalCode = 8;

    public static IReadOnlyList<WorkerBodyTypeOption> BaseTypes { get; } =
        Array.AsReadOnly(new[]
        {
            new WorkerBodyTypeOption(0, "Average"),
            new WorkerBodyTypeOption(1, "Skinny"),
            new WorkerBodyTypeOption(2, "Toned"),
            new WorkerBodyTypeOption(3, "Muscular"),
            new WorkerBodyTypeOption(4, "Ripped"),
            new WorkerBodyTypeOption(5, "Flabby"),
            new WorkerBodyTypeOption(6, "Bulky"),
            new WorkerBodyTypeOption(7, "Obese")
        });

    /// <summary>
    /// Supplies future approved labels in order. For example, the first
    /// addition receives code 8 and the second code 9. Calling this method
    /// does not mutate the original eight mappings.
    /// </summary>
    public static IReadOnlyList<WorkerBodyTypeOption> WithAdditions(
        IEnumerable<string> additionalNames) =>
        AppendApproved(BaseTypes, additionalNames);

    /// <summary>
    /// Appends approved types to the current catalog without renumbering
    /// existing values. Existing entries must stay in their approved order.
    /// </summary>
    public static IReadOnlyList<WorkerBodyTypeOption> AppendApproved(
        IEnumerable<WorkerBodyTypeOption> existingTypes,
        IEnumerable<string> additionalNames)
    {
        ArgumentNullException.ThrowIfNull(existingTypes);
        ArgumentNullException.ThrowIfNull(additionalNames);

        var options = existingTypes.ToList();
        if (options.Count < FirstAdditionalCode)
            throw new ArgumentException(
                "The eight base body types must be present.", nameof(existingTypes));

        for (int index = 0; index < options.Count; index++)
        {
            if (options[index].Code != index ||
                (index < FirstAdditionalCode && options[index] != BaseTypes[index]))
                throw new ArgumentException(
                    "Existing body type mappings must not be renumbered or reordered.",
                    nameof(existingTypes));
        }

        var usedNames = new HashSet<string>(
            options.Select(option => option.Name),
            StringComparer.OrdinalIgnoreCase);

        int nextCode = options.Count;
        foreach (string proposedName in additionalNames)
        {
            if (string.IsNullOrWhiteSpace(proposedName))
                throw new ArgumentException(
                    "Additional body type names cannot be blank.",
                    nameof(additionalNames));

            string name = proposedName.Trim();
            if (!usedNames.Add(name))
                throw new ArgumentException(
                    $"Duplicate body type name: {name}",
                    nameof(additionalNames));

            options.Add(new WorkerBodyTypeOption(nextCode, name));
            nextCode = checked(nextCode + 1);
        }

        return options.AsReadOnly();
    }
}
