using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PWR.Database;

namespace PWR.ViewModels;

/// <summary>
/// Presentation over actual tblContract records. Display labels never become
/// database columns and do not change the saved contract schema.
/// </summary>
public sealed record WorkerContractListItem(
    WorkerSectionRow Record, string Company, string ContractType,
    string StartDate, string EndDate, string Status);

public sealed record WorkerContractPanel(
    string Title, IReadOnlyList<WorkerGeneralField> Fields);

public static class WorkerContractPresentation
{
    public static IReadOnlyList<WorkerContractListItem> Selection(
        IEnumerable<WorkerSectionRow> records) => records.Select(row =>
            new WorkerContractListItem(
                row,
                Value(row, "CompanyName", "EmployerName", "EmployerInitials",
                    "CompanyInitials", "CompanyUID", "CompanyID", "Company", "Employer"),
                Value(row, "ContractType", "DealType", "AgreementType",
                    "EmploymentType", "Type"),
                Value(row, "StartDate", "ContractStart", "DateStarted",
                    "DateSigned", "Start"),
                Value(row, "EndDate", "ExpiryDate", "ExpirationDate",
                    "ContractEnd", "Expires"),
                Value(row, "ContractStatus", "Status", "IsActive", "Active"))
        ).ToArray();

    private static string Value(WorkerSectionRow row, params string[] names)
    {
        foreach (var name in names)
        {
            if (!row.Values.TryGetValue(name, out var value) || value is null
                || value is DBNull)
                continue;
            if (value is DateTime date)
                return date.ToString("d", CultureInfo.CurrentCulture);
            if (value is bool enabled)
                return enabled ? "Yes" : "No";
            var text = Convert.ToString(value, CultureInfo.CurrentCulture);
            if (!string.IsNullOrWhiteSpace(text))
                return text;
        }
        return "Not set";
    }

    public static IReadOnlyList<WorkerContractPanel> Panels(
        IEnumerable<WorkerGeneralField> fields)
    {
        var buckets = Enumerable.Range(0, 8)
            .Select(_ => new List<WorkerGeneralField>()).ToArray();
        foreach (var field in fields)
            buckets[PanelIndex(field.Column)].Add(field);
        string[] titles =
        [
            "CONTRACT DETAILS", "FINANCIAL TERMS", "DATES & DURATION",
            "POSITION & EXPECTATIONS", "RESTRICTIONS", "APPEARANCES",
            "CONTRACT OPTIONS", "OTHER TERMS"
        ];
        return titles.Select((title, index) =>
            new WorkerContractPanel(title, buckets[index])).ToArray();
    }

    private static int PanelIndex(string column)
    {
        var c = column.ToLowerInvariant();
        if (Has(c, "company", "employer", "promotion", "agreementtype",
            "contracttype", "dealtype", "contractname", "employmenttype"))
            return 0;
        if (Has(c, "wage", "salary", "payment", "payper", "payrate",
            "bonus", "guarantee", "downside", "amount", "income",
            "merchandise", "royalty", "expense", "financial"))
            return 1;
        if (Has(c, "start", "enddate", "expiry", "expire", "expiration",
            "signeddate", "length", "duration", "months", "years",
            "renewaldate", "contractend", "dateend"))
            return 2;
        if (Has(c, "push", "position", "role", "brand", "creative",
            "morale", "perception", "usage", "promised", "expectation"))
            return 3;
        if (Has(c, "exclusive", "restriction", "outside", "compete",
            "noncompete", "territory", "permission", "availability"))
            return 4;
        if (Has(c, "appearance", "event", "shows", "match", "booking",
            "datesper", "minimumdate", "schedule"))
            return 5;
        if (Has(c, "option", "clause", "control", "renew",
            "termination", "notice", "release", "extension"))
            return 6;
        return 7;
    }

    private static bool Has(string text, params string[] parts) =>
        parts.Any(text.Contains);
}
