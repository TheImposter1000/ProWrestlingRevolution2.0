using System;
using System.Collections.Generic;
using System.Linq;

namespace PWR.Editor;

/// <summary>
/// Worker-specific editor sections. Only the selected editable MDB is ever opened.
/// Single-record sections use the worker's existing UID as their row identity.
/// Multiple-record sections use a worker foreign key and their own row identity.
/// </summary>
public sealed record WorkerSectionDefinition(
    string Key, string Label, string Table, bool MultipleRecords,
    string Description);

public static class WorkerSectionCatalog
{
    public static IReadOnlyList<WorkerSectionDefinition> Sections { get; } =
    [
        new("skills", "Skills", "tblWorkerSkills", false,
            "Primary, mental, performance, fundamental and physical skills, potential and scouting."),
        new("attributes", "Attributes", "tblAttribute", true,
            "Worker attribute assignments and their stored flags."),
        new("popularity", "Popularity", "tblWorkerPopularity", false,
            "Regional popularity values stored in the worker popularity table."),
        new("business", "Business Skills", "tblWorkerBusinessSkills", false,
            "Owner and head booker ratings, preferences and potential."),
        new("health", "Physical Health", "tblWorkerHealth", false,
            "Head, body, arms and legs conditions."),
        new("alteregos", "Alter Egos", "tblAlternative", true,
            "Alternate worker identities and their associated settings."),
        new("contracts", "Contracts", "tblContract", true,
            "Existing contract records and their approved database fields."),
        new("jobhistory", "Job History", "tblJobHistory", true,
            "The worker's prior wrestling employment records."),
        new("businesshistory", "Business History", "tblBusinessHistory", true,
            "Previous owner, booker and other business positions.")
    ];

    public static WorkerSectionDefinition Find(string key) =>
        Sections.FirstOrDefault(section => string.Equals(section.Key, key, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException("Unknown worker editor section: " + key, nameof(key));
}
