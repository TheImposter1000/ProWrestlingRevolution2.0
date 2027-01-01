using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PWR.Services;

public sealed record TournamentEntrantOption(int Uid, string Name, bool IsTeam, ImageSource? Portrait = null)
{
    public override string ToString() => Name;
}

public sealed class OfficeTournamentSlotRecord
{
    public int Position { get; set; }
    public string SideA { get; set; } = string.Empty;
    public string SideB { get; set; } = string.Empty;
    public string Status { get; set; } = "Scheduled";
    public string Winner { get; set; } = string.Empty;
    public string RoundName { get; set; } = string.Empty;
    public string EventDate { get; set; } = string.Empty;
    public string ResultText { get; set; } = string.Empty;
    public string Rating { get; set; } = string.Empty;
}

public sealed class OfficeTournamentRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public int CompanyUid { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Format { get; set; } = "Elimination"; // Elimination, Round Robin, Best of 7 Series
    public string SizeLabel { get; set; } = string.Empty;
    public string MatchType { get; set; } = "Singles";
    public string RuleLabel { get; set; } = string.Empty;
    public string SecondaryRuleLabel { get; set; } = string.Empty;
    public string CreatedDate { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public List<OfficeTournamentSlotRecord> Slots { get; set; } = [];

    public string SummaryLine => $"{Format} • {MatchType} • {SizeLabel}";
}

public sealed record OfficeTournamentsSnapshot(
    string CompanyName,
    IReadOnlyList<OfficeTournamentRecord> Tournaments,
    IReadOnlyList<TournamentEntrantOption> Workers,
    IReadOnlyList<TournamentEntrantOption> Teams);

public static class OfficeTournamentsService
{
    private static readonly JsonSerializerOptions TournamentJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static string GetTournamentsStorePath(string databasePath) =>
        Path.ChangeExtension(databasePath, ".tournaments.json");

    public static OfficeTournamentsSnapshot LoadTournaments(string? databasePath, int companyUid, string? pictureFolder = null)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new OfficeTournamentsSnapshot("Company", [], [], []);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var companyInfo = ReadCompanyMeta(conn, tables, companyUid);
        var resolvedPictureFolder = !string.IsNullOrWhiteSpace(pictureFolder)
            ? pictureFolder
            : ReadDatabasePictureFolder(conn, tables);
        var companyBackdrop = LoadCompanyBackdrop(resolvedPictureFolder, companyInfo.Initials, companyInfo.LogoFileName);

        var workersLookup = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);

        var workers = new List<TournamentEntrantOption>();
        var workerPortraitByUid = new Dictionary<int, ImageSource?>();
        var seenWorkers = new HashSet<int>();
        foreach (var c in contracts)
        {
            var uid = FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker");
            if (uid <= 0 || !seenWorkers.Add(uid)) continue;
            workersLookup.TryGetValue(uid, out var w);
            var name = Text(c, "Name") is { Length: > 0 } cn ? cn : Text(w, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;

            var picName = Text(c, "Picture") is { Length: > 0 } cp ? cp : Text(w, "Picture");
            var portrait = LoadWorkerPortrait(resolvedPictureFolder, picName, companyBackdrop);
            workerPortraitByUid[uid] = portrait;
            workers.Add(new TournamentEntrantOption(uid, name, false, portrait));
        }

        var teams = new List<TournamentEntrantOption>();
        var teamTable = FirstTable(tables, "tblTagTeam", "tblTagTeams", "tblTeam", "tblTeams");
        if (teamTable is not null)
        {
            foreach (var row in ReadTable(conn, teamTable))
            {
                var fed = FirstInt(row, "FedUID", "CompanyUID", "Company", "Fed");
                if (fed > 0 && fed != companyUid) continue;
                if (Bool(row, "Disbanded", "Inactive")) continue;
                var uid = FirstInt(row, "UID", "TeamUID", "ID");
                var name = Text(row, "Name", "TeamName");
                if (string.IsNullOrWhiteSpace(name)) continue;

                var member1Uid = FirstInt(row, "Worker1", "Member1", "Worker1UID");
                ImageSource? teamPortrait = null;
                if (member1Uid > 0 && !workerPortraitByUid.TryGetValue(member1Uid, out teamPortrait) && workersLookup.TryGetValue(member1Uid, out var m1))
                    teamPortrait = LoadWorkerPortrait(resolvedPictureFolder, Text(m1, "Picture"), companyBackdrop);

                teams.Add(new TournamentEntrantOption(uid, name, true, teamPortrait));
            }
        }

        var allSaved = ReadSavedTournaments(databasePath);
        var companyTournaments = allSaved
            .Where(t => t.CompanyUid == companyUid || t.CompanyUid <= 0)
            .OrderByDescending(t => t.IsActive)
            .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new OfficeTournamentsSnapshot(
            companyInfo.Name,
            companyTournaments,
            workers.OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            teams.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ToList());
    }

    public static bool SaveTournament(string? databasePath, int companyUid, OfficeTournamentRecord tournament)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || tournament is null || string.IsNullOrWhiteSpace(tournament.Name))
            return false;
        try
        {
            tournament.CompanyUid = companyUid;
            if (string.IsNullOrWhiteSpace(tournament.Id))
                tournament.Id = Guid.NewGuid().ToString("N");

            var list = ReadSavedTournaments(databasePath);
            var idx = list.FindIndex(t => t.Id.Equals(tournament.Id, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) list[idx] = tournament;
            else list.Add(tournament);

            var storePath = GetTournamentsStorePath(databasePath);
            File.WriteAllText(storePath, JsonSerializer.Serialize(list, TournamentJsonOptions));
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool DeleteTournament(string? databasePath, int companyUid, string? tournamentId)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || string.IsNullOrWhiteSpace(tournamentId))
            return false;
        try
        {
            var list = ReadSavedTournaments(databasePath);
            var removed = list.RemoveAll(t =>
                (t.CompanyUid == companyUid || t.CompanyUid <= 0) &&
                t.Id.Equals(tournamentId, StringComparison.OrdinalIgnoreCase));
            if (removed <= 0) return false;
            var storePath = GetTournamentsStorePath(databasePath);
            File.WriteAllText(storePath, JsonSerializer.Serialize(list, TournamentJsonOptions));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static List<OfficeTournamentRecord> ReadSavedTournaments(string databasePath)
    {
        try
        {
            var storePath = GetTournamentsStorePath(databasePath);
            if (!File.Exists(storePath)) return [];
            var json = File.ReadAllText(storePath);
            return JsonSerializer.Deserialize<List<OfficeTournamentRecord>>(json, TournamentJsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static OleDbConnection Open(string databasePath)
    {
        var conn = new OleDbConnection($"Provider=Microsoft.ACE.OLEDB.12.0;Data Source={databasePath};Persist Security Info=False;");
        conn.Open();
        return conn;
    }

    private static HashSet<string> GetTables(OleDbConnection conn)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var schema = conn.GetOleDbSchemaTable(OleDbSchemaGuid.Tables, [null, null, null, "TABLE"]);
        if (schema is null) return set;
        foreach (DataRow row in schema.Rows)
        {
            var name = Convert.ToString(row["TABLE_NAME"], CultureInfo.InvariantCulture);
            if (!string.IsNullOrWhiteSpace(name)) set.Add(name);
        }
        return set;
    }

    private static string? FirstTable(HashSet<string> tables, params string[] candidates) =>
        candidates.Select(c => tables.FirstOrDefault(t => t.Equals(c, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(t => t is not null);

    private static List<DataRow> ReadTable(OleDbConnection conn, string tableName)
    {
        var dt = new DataTable();
        using var adapter = new OleDbDataAdapter($"SELECT * FROM [{tableName}]", conn);
        adapter.Fill(dt);
        return dt.Rows.Cast<DataRow>().ToList();
    }

    private static (string Name, string Initials, string LogoFileName) ReadCompanyMeta(OleDbConnection conn, HashSet<string> tables, int companyUid)
    {
        var table = FirstTable(tables, "tblCompany", "tblFed", "tblCompanies", "tblPromotion");
        if (table is null) return ("Company", string.Empty, string.Empty);

        foreach (var row in ReadTable(conn, table))
        {
            var uid = FirstInt(row, "FedUID", "UID", "CompanyUID", "ID");
            if (uid != companyUid) continue;
            var name = Text(row, "Name", "FedName", "CompanyName");
            var initials = Text(row, "Initials", "ShortName", "Abbr");
            var logo = Text(row, "Picture", "Logo");
            return (string.IsNullOrWhiteSpace(name) ? "Company" : name, initials, logo);
        }
        return ("Company", string.Empty, string.Empty);
    }

    private static string ReadDatabasePictureFolder(OleDbConnection conn, HashSet<string> tables)
    {
        var table = FirstTable(tables, "tblInformation", "tblDatabaseInfo", "tblInfo", "tblGameInfo");
        if (table is null) return string.Empty;
        var row = ReadTable(conn, table).FirstOrDefault();
        return Text(row, "PictureFolder", "Pictures", "PicturePack", "GraphicsFolder");
    }

    private static ImageSource? LoadCompanyBackdrop(string? pictureFolder, string? companyInitials, string? storedLogoFileName)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(pictureFolder))
                return new PicturePack(pictureFolder).LoadBackdrop(companyInitials, storedLogoFileName);
        }
        catch
        {
        }
        return SkinAssets.NoBackdrop;
    }

    private static ImageSource? LoadWorkerPortrait(string? pictureFolder, string? pictureName, ImageSource? backdrop) =>
        CompositePortraitWithBackdrop(LoadWorkerPortrait(pictureFolder, pictureName), backdrop);

    private static ImageSource? LoadWorkerPortrait(string? pictureFolder, string? pictureName)
    {
        if (string.IsNullOrWhiteSpace(pictureName))
            return null;

        var fileName = Path.GetFileName(pictureName);
        var candidates = new List<string?>();

        if (!string.IsNullOrWhiteSpace(pictureFolder))
        {
            candidates.Add(AvatarSelectionService.ResolveWorkerPicturePath(fileName, pictureFolder));
            candidates.Add(Path.Combine(GamePaths.Pictures, pictureFolder, "People", fileName));
            candidates.Add(Path.Combine(GamePaths.Pictures, pictureFolder, "Workers", fileName));
            candidates.Add(Path.Combine(GamePaths.Pictures, pictureFolder, fileName));
            candidates.Add(Path.Combine(pictureFolder, "People", fileName));
            candidates.Add(Path.Combine(pictureFolder, "Workers", fileName));
            candidates.Add(Path.Combine(pictureFolder, fileName));
        }

        candidates.Add(Path.Combine(GamePaths.Pictures, "People", fileName));
        candidates.Add(Path.Combine(GamePaths.Pictures, "Workers", fileName));
        candidates.Add(Path.Combine(GamePaths.Pictures, fileName));

        foreach (var basePath in candidates)
        {
            if (string.IsNullOrWhiteSpace(basePath)) continue;
            foreach (var path in WithImageExtensions(basePath))
            {
                if (!File.Exists(path)) continue;
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(path, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
                catch { }
            }
        }
        return null;
    }

    private static IEnumerable<string> WithImageExtensions(string basePath)
    {
        yield return basePath;
        if (string.IsNullOrWhiteSpace(Path.GetExtension(basePath)))
        {
            yield return basePath + ".png";
            yield return basePath + ".jpg";
            yield return basePath + ".jpeg";
            yield return basePath + ".gif";
            yield return basePath + ".webp";
        }
    }

    private static ImageSource? CompositePortraitWithBackdrop(ImageSource? portrait, ImageSource? backdrop)
    {
        if (portrait is null) return null;
        if (backdrop is null) return portrait;

        try
        {
            const int size = 300;
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var destRect = new Rect(0, 0, size, size);
                var bw = backdrop.Width;
                var bh = backdrop.Height;
                if (bw > 0 && bh > 0)
                {
                    var scale = Math.Max(size / bw, size / bh);
                    var drawW = bw * scale;
                    var drawH = bh * scale;
                    dc.PushClip(new RectangleGeometry(destRect));
                    dc.DrawImage(backdrop, new Rect((size - drawW) / 2.0, (size - drawH) / 2.0, drawW, drawH));
                    dc.Pop();
                }
                else
                {
                    dc.DrawImage(backdrop, destRect);
                }

                var pw = portrait.Width;
                var ph = portrait.Height;
                if (pw > 0 && ph > 0)
                {
                    var scale = Math.Min(size / pw, size / ph);
                    var drawW = pw * scale;
                    var drawH = ph * scale;
                    dc.DrawImage(portrait, new Rect((size - drawW) / 2.0, (size - drawH) / 2.0, drawW, drawH));
                }
                else
                {
                    dc.DrawImage(portrait, destRect);
                }
            }

            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();
            return rtb;
        }
        catch
        {
            return portrait;
        }
    }

    private static Dictionary<int, DataRow> ReadWorkerLookup(OleDbConnection conn, HashSet<string> tables)
    {
        var dict = new Dictionary<int, DataRow>();
        var table = FirstTable(tables, "tblWorker", "tblWorkers");
        if (table is null) return dict;

        foreach (var row in ReadTable(conn, table))
        {
            var uid = FirstInt(row, "WorkerUID", "UID", "ID");
            if (uid > 0 && !dict.ContainsKey(uid))
                dict[uid] = row;
        }
        return dict;
    }

    private static List<DataRow> ReadCompanyContracts(OleDbConnection conn, HashSet<string> tables, int companyUid)
    {
        var table = FirstTable(tables, "tblContract", "tblContracts");
        if (table is null) return [];

        return ReadTable(conn, table)
            .Where(r => FirstInt(r, "Employer", "FedUID", "CompanyUID", "Fed_UID", "Company_UID", "PromotionUID") == companyUid)
            .ToList();
    }

    private static string Text(DataRow? row, params string[] cols)
    {
        if (row is null) return string.Empty;
        foreach (var col in cols)
        {
            if (!row.Table.Columns.Contains(col)) continue;
            var val = row[col];
            if (val is null || val == DBNull.Value) continue;
            var s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim();
            if (!string.IsNullOrWhiteSpace(s)) return s;
        }
        return string.Empty;
    }

    private static int FirstInt(DataRow? row, params string[] cols)
    {
        if (row is null) return 0;
        foreach (var col in cols)
        {
            if (!row.Table.Columns.Contains(col)) continue;
            var val = row[col];
            if (val is null || val == DBNull.Value) continue;
            if (int.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), out var n))
                return n;
        }
        return 0;
    }

    private static bool Bool(DataRow? row, params string[] cols)
    {
        if (row is null) return false;
        foreach (var col in cols)
        {
            if (!row.Table.Columns.Contains(col)) continue;
            var val = row[col];
            if (val is null || val == DBNull.Value) continue;
            if (val is bool b) return b;
            var s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim();
            if (bool.TryParse(s, out var parsed)) return parsed;
            if (int.TryParse(s, out var num)) return num != 0;
        }
        return false;
    }
}