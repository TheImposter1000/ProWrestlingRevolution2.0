using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PWR.Database;
using PWR.Editor;

namespace PWR.ViewModels;

/// <summary>
/// User-facing contract list backed by the current tblContract row. The contract
/// controls are defined by the actual PWRDefault tblContract column names.
/// </summary>
public sealed record WorkerContractListItem(
    WorkerSectionRow Record, string Company, string ContractType,
    string StartDate, string EndDate, string Status);

public sealed record WorkerContractPanel(
    string Title, IReadOnlyList<WorkerGeneralField> Fields);

public static class WorkerContractPresentation
{
    // Deliberate field placement, not automatic guesses from fragments of a
    // database column name. UID and Employee are keys owned by the database
    // service and are not editable form fields.
    public static IReadOnlyList<(string Title, string[] Columns)> Layout { get; } =
    [
        ("CONTRACT DETAILS", ["Employer", "ContractType", "ContractBegins",
            "ExpiresIn", "Exclusive", "Touring"]),
        ("ROSTER ASSIGNMENTS", ["Push", "Alignment", "LastTurn", "CompetesIn",
            "Brand", "Division", "Manager", "Momentum", "RosterUsage",
            "IntendedRole", "ShowsControl"]),
        ("FINANCIAL TERMS", ["Pay", "Wage", "Downside", "AppearancesLeft",
            "BonusType", "BonusAmount", "MerchandiseCut"]),
        ("GIMMICK & PRESENTATION", ["Gimmick", "GimmickBasis",
            "GimmickRating", "GimmickStatus", "Mask", "Moveset"]),
        ("WORKER ROLES", ["Wrestler", "PartTime", "RoleManager", "Personality",
            "PlayByPlay", "ColourCommentator", "Referee", "Producer"]),
        ("CONTRACTUAL CLAUSES", ["IronClad", "OnLoan", "Developmental",
            "CreativeControl", "HiringVeto", "WageMatching", "TravelCover"]),
        ("WORKER IDENTITY", ["Name", "ShortName", "Picture"]),
        ("BIOGRAPHY", ["Biography"])
    ];

    public static IReadOnlyDictionary<string, string> Labels { get; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Employer"] = "Company", ["ContractType"] = "Contract Type",
            ["ContractBegins"] = "Contract Begins", ["ExpiresIn"] = "Expires In",
            ["Exclusive"] = "Exclusive", ["Touring"] = "Touring",
            ["Push"] = "Push", ["Alignment"] = "Alignment",
            ["LastTurn"] = "Last Turn", ["CompetesIn"] = "Competes In",
            ["Brand"] = "Brand", ["Division"] = "Division",
            ["Manager"] = "Manager", ["Momentum"] = "Momentum",
            ["RosterUsage"] = "Roster Usage", ["IntendedRole"] = "Intended Role",
            ["ShowsControl"] = "Shows Control", ["Pay"] = "Pay Type",
            ["Wage"] = "Wage", ["Downside"] = "Downside Guarantee",
            ["AppearancesLeft"] = "Appearances Left", ["BonusType"] = "Bonus Type",
            ["BonusAmount"] = "Bonus Amount", ["MerchandiseCut"] = "Merchandise Cut",
            ["Gimmick"] = "Gimmick", ["GimmickBasis"] = "Gimmick Basis",
            ["GimmickRating"] = "Gimmick Rating", ["GimmickStatus"] = "Gimmick Status",
            ["Mask"] = "Mask", ["Moveset"] = "Moveset",
            ["Wrestler"] = "Wrestler", ["PartTime"] = "Part Time",
            ["RoleManager"] = "Manager", ["Personality"] = "Personality",
            ["PlayByPlay"] = "Play by Play", ["ColourCommentator"] = "Color",
            ["Referee"] = "Referee", ["Producer"] = "Producer",
            ["IronClad"] = "Iron Clad", ["OnLoan"] = "On Loan",
            ["Developmental"] = "Developmental", ["CreativeControl"] = "Creative Control",
            ["HiringVeto"] = "Hiring Veto", ["WageMatching"] = "Wage Matching",
            ["TravelCover"] = "Travel Covered", ["Name"] = "Contract Name",
            ["ShortName"] = "Short Name", ["Picture"] = "Picture",
            ["Biography"] = "Biography"
        };

    private static readonly HashSet<string> ExpectedColumns =
        Layout.SelectMany(section => section.Columns)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> UnmappedColumns(IEnumerable<WorkerGeneralField> fields) =>
        fields.Select(field => field.Column)
            .Where(column => !ExpectedColumns.Contains(column))
            .ToArray();

    public static IReadOnlyList<WorkerContractPanel> Panels(
        IEnumerable<WorkerGeneralField> fields)
    {
        var dictionary = fields.ToDictionary(field => field.Column,
            StringComparer.OrdinalIgnoreCase);
        return Layout.Select(section => new WorkerContractPanel(section.Title,
            section.Columns.Where(dictionary.ContainsKey)
                .Select(column => dictionary[column]).ToArray())).ToArray();
    }

    public static IReadOnlyList<WorkerContractListItem> Selection(
        IEnumerable<WorkerSectionRow> records,
        IReadOnlyList<WorkerOption>? employers = null) => records.Select(row =>
            new WorkerContractListItem(
                row,
                EmployerName(row, employers),
                ContractType(row),
                Date(row, "ContractBegins"),
                Expiration(row),
                Status(row))
        ).ToArray();

    private static string EmployerName(WorkerSectionRow row,
        IReadOnlyList<WorkerOption>? employers)
    {
        var raw = Raw(row, "Employer");
        if (raw is not null && int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
        {
            var name = employers?.FirstOrDefault(option => option.Code == id)?.Label;
            if (!string.IsNullOrWhiteSpace(name)) return name;
            return "Company #" + id.ToString(CultureInfo.InvariantCulture);
        }
        return Value(row, "EmployerInitials", "CompanyName", "EmployerName");
    }

    private static string ContractType(WorkerSectionRow row)
    {
        // The Byte codes have not been certified against the PWR lookup table.
        // Display the real stored value rather than inventing a Written/Handshake
        // mapping that could misidentify every existing contract.
        var raw = Raw(row, "ContractType");
        return raw is null ? "Not set" : "Type " +
            Convert.ToString(raw, CultureInfo.InvariantCulture);
    }

    private static string Date(WorkerSectionRow row, string field)
    {
        var raw = Raw(row, field);
        if (raw is DateTime date) return date.ToString("d", CultureInfo.CurrentCulture);
        return raw is null ? "Not set" :
            Convert.ToString(raw, CultureInfo.CurrentCulture) ?? "Not set";
    }

    private static string Expiration(WorkerSectionRow row)
    {
        var raw = Raw(row, "ExpiresIn");
        if (raw is null) return "Not set";
        if (int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var duration)
            && duration == -1) return "Ongoing";
        return Convert.ToString(raw, CultureInfo.InvariantCulture) ?? "Not set";
    }

    private static string Status(WorkerSectionRow row)
    {
        // tblContract has arrangement flags, but no standalone Active/Expired
        // status that can be evaluated without the simulated game date.
        static bool Enabled(WorkerSectionRow row, string name)
        {
            var value = Raw(row, name);
            if (value is bool flag) return flag;
            return value is not null && Convert.ToString(value, CultureInfo.InvariantCulture) == "1";
        }
        if (Enabled(row, "OnLoan")) return "On Loan";
        if (Enabled(row, "Developmental")) return "Developmental";
        if (Enabled(row, "Touring")) return "Touring";
        return Enabled(row, "Exclusive") ? "Exclusive" : "Nonexclusive";
    }

    private static object? Raw(WorkerSectionRow row, string field) =>
        row.Values.TryGetValue(field, out var raw) && raw is not DBNull ? raw : null;

    private static string Value(WorkerSectionRow row, params string[] names)
    {
        foreach (var name in names)
        {
            var raw = Raw(row, name);
            if (raw is not null && !string.IsNullOrWhiteSpace(Convert.ToString(raw)))
                return Convert.ToString(raw, CultureInfo.CurrentCulture)!;
        }
        return "Not set";
    }
}
