using System.Data.OleDb;
using System.Globalization;
using PWR.Editor;

namespace PWR.Database;

/// <summary>Current company personnel come from contracts in the selected editor database.</summary>
internal static class CompanyContractWorkerOptions
{
    internal const string Query =
        "SELECT c.[Employee], c.[Name], w.[Name] FROM [tblContract] AS c " +
        "INNER JOIN [tblWorker] AS w ON c.[Employee] = w.[WorkerUID] " +
        "WHERE c.[Employer] = ? ORDER BY c.[UID]";

    internal static IReadOnlyList<WorkerOption> Read(OleDbConnection connection, object? companyUid)
    {
        if (companyUid is null || Convert.ToInt32(companyUid, CultureInfo.InvariantCulture) <= 0)
            return [new WorkerOption(0, "None")];

        using var command = connection.CreateCommand();
        command.CommandText = Query;
        command.Parameters.Add("?", OleDbType.Integer).Value = Convert.ToInt32(companyUid, CultureInfo.InvariantCulture);
        using var reader = command.ExecuteReader();
        var rows = new List<(int WorkerUid, string ContractName, string WorkerName)>();
        while (reader.Read())
        {
            if (reader.IsDBNull(0)) continue;
            rows.Add((Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture),
                reader.IsDBNull(1) ? "" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? "",
                reader.IsDBNull(2) ? "" : Convert.ToString(reader.GetValue(2), CultureInfo.InvariantCulture) ?? ""));
        }
        return Build(rows);
    }

    // Keep the real WorkerUID, use the name they work under for this employer, and
    // never count multiple contracts or put duplicate employees in the picker.
    internal static IReadOnlyList<WorkerOption> Build(IEnumerable<(int WorkerUid,string ContractName,string WorkerName)> rows)
    {
        var result = new List<WorkerOption> { new(0, "None") };
        result.AddRange(rows.Where(r=>r.WorkerUid>0).GroupBy(r=>r.WorkerUid)
            .Select(group =>
            {
                var name = group.Select(r=>r.ContractName.Trim()).FirstOrDefault(n=>n.Length>0)
                    ?? group.Select(r=>r.WorkerName.Trim()).FirstOrDefault(n=>n.Length>0)
                    ?? $"Worker #{group.Key}";
                return new WorkerOption(group.Key,name);
            }).OrderBy(o=>o.Label,StringComparer.CurrentCultureIgnoreCase).ThenBy(o=>o.Code));
        return result;
    }
}
