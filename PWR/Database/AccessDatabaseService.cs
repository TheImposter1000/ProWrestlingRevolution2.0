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
