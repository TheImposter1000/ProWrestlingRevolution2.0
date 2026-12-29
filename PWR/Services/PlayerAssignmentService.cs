using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using PWR.Database;

namespace PWR.Services;

public static class PlayerAssignmentService
{
    public static void SavePlayerAssignment(
        string saveDatabasePath,
        AvatarWorkerData avatar,
        SavedPlayerRole role,
        int? companyUid,
        string? password = null)
    {
        if (string.IsNullOrWhiteSpace(saveDatabasePath))
            throw new ArgumentException("Save database path is required.", nameof(saveDatabasePath));
        if (avatar is null)
            throw new ArgumentNullException(nameof(avatar));

        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = AccessDatabaseService.ValidateMdbPath(saveDatabasePath)
        };

        using var conn = new OleDbConnection(builder.ConnectionString);
        conn.Open();

        int resolvedWorkerUid = EnsureWorkerExists(conn, avatar);
        int resolvedCompanyUid = role == SavedPlayerRole.Unemployed ? 0 : (companyUid ?? 0);

        EnsurePlayerInfoTable(conn);
        WritePlayerInfoRow(conn, resolvedWorkerUid, resolvedCompanyUid, role, avatar.Name, password ?? "");

        if (resolvedCompanyUid > 0 && role is SavedPlayerRole.Owner or SavedPlayerRole.HeadBooker)
            TrySyncCompanyPower(conn, resolvedCompanyUid, resolvedWorkerUid, role);
    }

    private static int EnsureWorkerExists(OleDbConnection conn, AvatarWorkerData avatar)
    {
        if (!TableExists(conn, "tblWorker"))
            return avatar.WorkerUid > 0 ? avatar.WorkerUid : 1;

        if (avatar.WorkerUid > 0)
        {
            using var check = new OleDbCommand("SELECT COUNT(*) FROM [tblWorker] WHERE [WorkerUID] = ?", conn);
            check.Parameters.Add("?", OleDbType.Integer).Value = avatar.WorkerUid;
            if (ToInt(check.ExecuteScalar()) > 0)
                return avatar.WorkerUid;
        }

        if (!string.IsNullOrWhiteSpace(avatar.Name))
        {
            using var byName = new OleDbCommand("SELECT TOP 1 [WorkerUID] FROM [tblWorker] WHERE [Name] = ?", conn);
            byName.Parameters.Add("?", OleDbType.VarWChar).Value = avatar.Name.Trim();
            var existing = byName.ExecuteScalar();
            if (existing is not null && existing != DBNull.Value)
            {
                int foundUid = ToInt(existing);
                if (foundUid > 0)
                    return foundUid;
            }
        }

        var cols = GetColumns(conn, "tblWorker");
        bool uidIsAuto = cols.TryGetValue("WorkerUID", out var uidAuto) && uidAuto;

        int nextUid = 1;
        if (!uidIsAuto)
        {
            using var maxCmd = new OleDbCommand("SELECT MAX([WorkerUID]) FROM [tblWorker]", conn);
            nextUid = ToInt(maxCmd.ExecuteScalar()) + 1;
            if (nextUid <= 0) nextUid = 1;
        }

        var insertCols = new List<string>();
        var insertParams = new List<(OleDbType Type, object Value)>();

        void AddCol(string name, OleDbType type, object value)
        {
            if (!cols.TryGetValue(name, out var isAuto) || isAuto) return;
            insertCols.Add($"[{name}]");
            insertParams.Add((type, value));
        }

        if (!uidIsAuto)
            AddCol("WorkerUID", OleDbType.Integer, nextUid);
        AddCol("Name", OleDbType.VarWChar, string.IsNullOrWhiteSpace(avatar.Name) ? "Player Avatar" : avatar.Name.Trim());
        if (!string.IsNullOrWhiteSpace(avatar.ShortName))
            AddCol("ShortName", OleDbType.VarWChar, avatar.ShortName.Trim());
        if (!string.IsNullOrWhiteSpace(avatar.Picture))
            AddCol("Picture", OleDbType.VarWChar, avatar.Picture.Trim());
        AddCol("Active", OleDbType.Boolean, true);
        AddCol("Deceased", OleDbType.Boolean, false);
        AddCol("Dead", OleDbType.Boolean, false);

        if (insertCols.Count == 0)
            return avatar.WorkerUid > 0 ? avatar.WorkerUid : nextUid;

        var placeholders = string.Join(", ", Enumerable.Repeat("?", insertCols.Count));
        using var insert = new OleDbCommand(
            $"INSERT INTO [tblWorker] ({string.Join(", ", insertCols)}) VALUES ({placeholders})",
            conn);
        foreach (var (type, value) in insertParams)
            insert.Parameters.Add("?", type).Value = value;
        insert.ExecuteNonQuery();

        if (uidIsAuto)
        {
            using var idCmd = new OleDbCommand("SELECT @@IDENTITY", conn);
            int created = ToInt(idCmd.ExecuteScalar());
            if (created > 0)
                return created;
        }

        return nextUid;
    }

    private static void EnsurePlayerInfoTable(OleDbConnection conn)
    {
        if (TableExists(conn, "tblPlayerInfo"))
            return;

        using var create = new OleDbCommand(
            "CREATE TABLE [tblPlayerInfo] ([UID] LONG, [WorkerUID] LONG, [CompanyUID] LONG, [Role] BYTE, [Password] TEXT(64))",
            conn);
        create.ExecuteNonQuery();
    }

    private static void WritePlayerInfoRow(
        OleDbConnection conn,
        int workerUid,
        int companyUid,
        SavedPlayerRole role,
        string playerName,
        string password)
    {
        var cols = GetColumns(conn, "tblPlayerInfo");

        using (var clear = new OleDbCommand("DELETE FROM [tblPlayerInfo]", conn))
            clear.ExecuteNonQuery();

        var insertCols = new List<string>();
        var insertParams = new List<(OleDbType Type, object Value)>();

        void AddCol(string name, OleDbType type, object value)
        {
            if (!cols.TryGetValue(name, out var isAuto) || isAuto) return;
            insertCols.Add($"[{name}]");
            insertParams.Add((type, value));
        }

        AddCol("UID", OleDbType.Integer, 1);
        AddCol("PlayerUID", OleDbType.Integer, 1);
        AddCol("WorkerUID", OleDbType.Integer, workerUid);
        AddCol("CompanyUID", OleDbType.Integer, companyUid);
        AddCol("Role", OleDbType.Integer, (int)role);
        AddCol("Password", OleDbType.VarWChar, password);
        AddCol("PlayerName", OleDbType.VarWChar, playerName);
        AddCol("Name", OleDbType.VarWChar, playerName);

        if (insertCols.Count == 0)
            return;

        var placeholders = string.Join(", ", Enumerable.Repeat("?", insertCols.Count));
        using var insert = new OleDbCommand(
            $"INSERT INTO [tblPlayerInfo] ({string.Join(", ", insertCols)}) VALUES ({placeholders})",
            conn);
        foreach (var (type, value) in insertParams)
            insert.Parameters.Add("?", type).Value = value;
        insert.ExecuteNonQuery();
    }

    private static void TrySyncCompanyPower(OleDbConnection conn, int companyUid, int workerUid, SavedPlayerRole role)
    {
        try
        {
            if (!TableExists(conn, "tblCompanyPower"))
                throw new InvalidOperationException("Missing tblCompanyPower.");

            var cols = GetColumns(conn, "tblCompanyPower");
            if (!cols.ContainsKey("FedUID") || !cols.ContainsKey("HeadBooker") || (role == SavedPlayerRole.Owner && !cols.ContainsKey("Owner")))
                throw new InvalidOperationException("Missing required company power fields.");

            var targetCols = new List<string>();
            if (role == SavedPlayerRole.Owner)
            {
                if (cols.ContainsKey("Owner")) targetCols.Add("Owner");
                if (cols.ContainsKey("HeadBooker")) targetCols.Add("HeadBooker");
            }
            else if (role == SavedPlayerRole.HeadBooker)
            {
                if (cols.ContainsKey("HeadBooker")) targetCols.Add("HeadBooker");
            }

            if (targetCols.Count == 0)
                return;

            using var exists = new OleDbCommand("SELECT COUNT(*) FROM [tblCompanyPower] WHERE [FedUID] = ?", conn);
            exists.Parameters.Add("?", OleDbType.Integer).Value = companyUid;
            if (ToInt(exists.ExecuteScalar()) > 0)
            {
                var setClause = string.Join(", ", targetCols.Select(c => $"[{c}] = ?"));
                using var update = new OleDbCommand(
                    $"UPDATE [tblCompanyPower] SET {setClause} WHERE [FedUID] = ?",
                    conn);
                foreach (var _ in targetCols)
                    update.Parameters.Add("?", OleDbType.Integer).Value = workerUid;
                update.Parameters.Add("?", OleDbType.Integer).Value = companyUid;
                if (update.ExecuteNonQuery() != 1) throw new InvalidOperationException("Expected one company power row.");
            }
            else
            {
                var colList = "[FedUID], " + string.Join(", ", targetCols.Select(c => $"[{c}]"));
                var placeholders = string.Join(", ", Enumerable.Repeat("?", targetCols.Count + 1));
                using var insert = new OleDbCommand(
                    $"INSERT INTO [tblCompanyPower] ({colList}) VALUES ({placeholders})",
                    conn);
                insert.Parameters.Add("?", OleDbType.Integer).Value = companyUid;
                foreach (var _ in targetCols)
                    insert.Parameters.Add("?", OleDbType.Integer).Value = workerUid;
                if (insert.ExecuteNonQuery() != 1) throw new InvalidOperationException("Could not insert company power row.");
            }
        }
        catch
        {
            throw;
        }
    }

    private static bool TableExists(OleDbConnection conn, string tableName)
    {
        using var schema = conn.GetSchema("Tables", new[] { null, null, tableName, "TABLE" });
        return schema.Rows.Count > 0;
    }

    private static Dictionary<string, bool> GetColumns(OleDbConnection conn, string tableName)
    {
        var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        using var cmd = new OleDbCommand($"SELECT * FROM [{tableName}] WHERE 1=0", conn);
        using var reader = cmd.ExecuteReader(CommandBehavior.SchemaOnly);
        var schema = reader.GetSchemaTable();
        if (schema is null) return result;

        foreach (DataRow row in schema.Rows)
        {
            var colName = Convert.ToString(row["ColumnName"]);
            if (string.IsNullOrWhiteSpace(colName)) continue;
            bool isAuto = row.Table.Columns.Contains("IsAutoIncrement")
                && row["IsAutoIncrement"] is bool b && b;
            result[colName] = isAuto;
        }

        return result;
    }

    private static int ToInt(object? value) =>
        value is null || value == DBNull.Value
            ? 0
            : int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : 0;
}