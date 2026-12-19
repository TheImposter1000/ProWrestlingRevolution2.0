using System.Data;
using System.Data.OleDb;
using System.IO;
using PWR.Models;
namespace PWR.Database;
public sealed class AccessDatabaseService
{
    public static string ValidateMdbPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        if (!string.Equals(Path.GetExtension(fullPath), ".mdb", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Select an existing .mdb file.", nameof(path));
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("The selected MDB does not exist.", fullPath);
        return fullPath;
    }

    public (string[] Records, int Count) ReadEditorSection(string path, string table)
    {
        if (!Inspect(path).Tables.Contains(table, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("Unknown editor section.");
        var builder = new OleDbConnectionStringBuilder { Provider = "Microsoft.ACE.OLEDB.12.0", DataSource = ValidateMdbPath(path) };
        builder["Mode"] = "Read";
        using var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM [" + table.Replace("]", "]]") + "]";
        using var reader = command.ExecuteReader();
        var names = Enumerable.Range(0, reader.FieldCount).ToDictionary(i => reader.GetName(i), i => i, StringComparer.OrdinalIgnoreCase);
        var label = new[] { "Name", "RecordName", "WorkerName", "CompanyName", "Title", "EventName", "ShortName" }.FirstOrDefault(names.ContainsKey);
        var records = new List<string>();
        while (reader.Read())
        {
            string? value = label is null ? null : Convert.ToString(reader.GetValue(names[label]));
            records.Add(string.IsNullOrWhiteSpace(value) ? "Record " + (records.Count + 1) : value);
        }
        return (records.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(), records.Count);
    }

    public int CountEditorSection(string path, string table)
    {
        var builder = new OleDbConnectionStringBuilder { Provider = "Microsoft.ACE.OLEDB.12.0", DataSource = ValidateMdbPath(path) };
        builder["Mode"] = "Read";
        using var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM [" + table.Replace("]", "]]") + "]";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public DatabaseInspection Inspect(string path)
    {
        var fullPath = ValidateMdbPath(path);
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = fullPath
        };
        builder["Mode"] = "Read";
        using var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();
        using var schema = connection.GetSchema("Tables");
        var tables = schema.Rows.Cast<DataRow>()
            .Where(row => string.Equals(Convert.ToString(row["TABLE_TYPE"]), "TABLE", StringComparison.OrdinalIgnoreCase))
            .Select(row => Convert.ToString(row["TABLE_NAME"]) ?? "")
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return new DatabaseInspection(Array.AsReadOnly(tables));
    }
}
