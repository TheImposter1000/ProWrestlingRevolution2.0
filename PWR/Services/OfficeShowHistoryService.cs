using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media;

namespace PWR.Services;

public sealed record ShowHistorySegmentItem(
    int Uid,
    bool IsAngle,
    int Placement,
    int Order,
    string DisplayText,
    int Rating,
    int DurationMinutes,
    string DetailText)
{
    public Brush TextBrush => IsAngle ? GoldBrush : WhiteBrush;
    public Brush RatingBrush => GetRatingBrush(Rating);

    private static readonly SolidColorBrush GoldBrush = Freeze(0xE8, 0xB9, 0x4B);
    private static readonly SolidColorBrush WhiteBrush = Freeze(0xF2, 0xF4, 0xF8);

    private static Brush GetRatingBrush(int rating)
    {
        if (rating >= 80) return Freeze(0x52, 0xC4, 0xEB); // Cyan
        if (rating >= 65) return Freeze(0x6D, 0xD4, 0x7E); // Green
        if (rating >= 50) return Freeze(0xE8, 0xB9, 0x4B); // Gold
        if (rating >= 35) return Freeze(0xE5, 0x8A, 0x45); // Orange
        return Freeze(0xE0, 0x52, 0x52);                   // Red
    }

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        var bsh = new SolidColorBrush(Color.FromRgb(r, g, b));
        bsh.Freeze();
        return bsh;
    }
}

public sealed record ShowHistoryBroadcastItem(
    int Uid,
    string BroadcasterName,
    DateTime? BroadcastDate,
    int Viewers,
    int PpvBuys);

public sealed record ShowHistoryItem(
    int Uid,
    string ShowName,
    int FedUid,
    int ShowType,
    DateTime? ShowDate,
    DateTime? BroadcastDate,
    int RegionCode,
    string RegionName,
    int VenueUid,
    string VenueName,
    int Attendance,
    int OverallRating,
    bool SellOut,
    int ShowDuration,
    string ShowDescription,
    IReadOnlyList<ShowHistoryBroadcastItem> Broadcasts,
    IReadOnlyList<ShowHistorySegmentItem> Segments)
{
    public int Year => ShowDate?.Year ?? BroadcastDate?.Year ?? 0;

    public bool IsTvShow => ShowType == 1;
    public bool IsEvent => ShowType != 1;

    public string VenueAndDateLine
    {
        get
        {
            string venuePart = !string.IsNullOrWhiteSpace(VenueName)
                ? (!string.IsNullOrWhiteSpace(RegionName) ? $"{VenueName} ({RegionName})" : VenueName)
                : (!string.IsNullOrWhiteSpace(RegionName) ? RegionName : "Unknown Venue");

            string datePart = ShowDate.HasValue
                ? ShowDate.Value.ToString("dddd dd MMMM yyyy", CultureInfo.InvariantCulture)
                : "Date Unknown";

            return $"Held in {venuePart} on {datePart}";
        }
    }

    public string AttendanceText => SellOut
        ? $"{Attendance:N0} (Sell Out)"
        : $"{Attendance:N0}";

    public string BroadcastSummaryText
    {
        get
        {
            var sb = new StringBuilder();
            if (Broadcasts.Count > 0)
            {
                long totalViewers = Broadcasts.Sum(b => (long)Math.Max(0, b.Viewers));
                long totalBuys = Broadcasts.Sum(b => (long)Math.Max(0, b.PpvBuys));

                if (totalBuys > 0 && totalViewers > 0)
                    sb.Append($"This show drew {totalBuys:N0} PPV buys and {totalViewers:N0} total viewers. ");
                else if (totalBuys > 0)
                    sb.Append($"This show drew {totalBuys:N0} PPV buys. ");
                else if (totalViewers > 0)
                    sb.Append($"This show had a total of {totalViewers:N0} viewers. ");

                var parts = Broadcasts.Select(b =>
                {
                    if (b.PpvBuys > 0 && b.Viewers > 0)
                        return $"{b.BroadcasterName} ({b.PpvBuys:N0} buys, {b.Viewers:N0} viewers)";
                    if (b.PpvBuys > 0)
                        return $"{b.BroadcasterName} ({b.PpvBuys:N0} buys)";
                    if (b.Viewers > 0)
                        return $"{b.BroadcasterName} ({b.Viewers:N0} viewers)";
                    return b.BroadcasterName;
                });

                sb.Append($"It was shown on: {string.Join(", ", parts)}.");
            }
            else if (!string.IsNullOrWhiteSpace(ShowDescription))
            {
                sb.Append(ShowDescription);
            }
            else
            {
                sb.Append("This show was not broadcast.");
            }

            if (Broadcasts.Count > 0 && !string.IsNullOrWhiteSpace(ShowDescription))
                sb.Append($" {ShowDescription}");

            return sb.ToString();
        }
    }
}

public static class OfficeShowHistoryService
{
    public static IReadOnlyList<ShowHistoryItem> LoadCompanyShowHistory(string? databasePath, int companyUid)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return [];

        try
        {
            using var conn = OpenConnection(databasePath);
            var tables = GetTableNames(conn);
            if (!tables.Contains("tblShowHistory"))
                return [];

            var venues = LoadVenues(conn, tables);
            var broadcasters = LoadBroadcasters(conn, tables);
            var workers = LoadWorkers(conn, tables);

            var shows = new List<(
                int Uid,
                string ShowName,
                int FedUid,
                int ShowType,
                DateTime? ShowDate,
                DateTime? BroadcastDate,
                int RegionCode,
                int VenueUid,
                int Attendance,
                int OverallRating,
                bool SellOut,
                int ShowDuration,
                string ShowDescription)>();

            string sql = companyUid > 0
                ? "SELECT [UID], [RecordName], [ShowName], [FedUID], [ShowType], [ShowUID], [Brand], [ShowDate], [BroadcastDate], [Region], [Venue], [Attendance], [OverallRating], [SellOut], [ShowDuration], [ShowDescription] FROM [tblShowHistory] WHERE [FedUID] = ? ORDER BY [ShowDate] DESC, [UID] DESC"
                : "SELECT [UID], [RecordName], [ShowName], [FedUID], [ShowType], [ShowUID], [Brand], [ShowDate], [BroadcastDate], [Region], [Venue], [Attendance], [OverallRating], [SellOut], [ShowDuration], [ShowDescription] FROM [tblShowHistory] ORDER BY [ShowDate] DESC, [UID] DESC";

            using (var cmd = new OleDbCommand(sql, conn))
            {
                if (companyUid > 0)
                    cmd.Parameters.AddWithValue("@p1", companyUid);

                using var reader = cmd.ExecuteReader();
                if (reader is not null)
                {
                    var cols = GetColumnSet(reader);
                    while (reader.Read())
                    {
                        int uid = ReadInt(reader, cols, "UID");
                        if (uid <= 0) continue;

                        string showName = ReadString(reader, cols, "ShowName");
                        if (string.IsNullOrWhiteSpace(showName))
                            showName = ReadString(reader, cols, "RecordName");
                        if (string.IsNullOrWhiteSpace(showName))
                            showName = $"Show #{uid}";

                        shows.Add((
                            uid,
                            showName,
                            ReadInt(reader, cols, "FedUID"),
                            ReadInt(reader, cols, "ShowType"),
                            ReadDate(reader, cols, "ShowDate"),
                            ReadDate(reader, cols, "BroadcastDate"),
                            ReadInt(reader, cols, "Region"),
                            ReadInt(reader, cols, "Venue"),
                            ReadInt(reader, cols, "Attendance"),
                            Math.Clamp(ReadInt(reader, cols, "OverallRating"), 0, 100),
                            ReadBool(reader, cols, "SellOut"),
                            ReadInt(reader, cols, "ShowDuration"),
                            ReadString(reader, cols, "ShowDescription")));
                    }
                }
            }

            if (shows.Count == 0)
                return [];

            var showIdSet = shows.Select(s => s.Uid).ToHashSet();
            var broadcastsByShow = LoadBroadcasts(conn, tables, showIdSet, broadcasters);
            var matchesByShow = LoadMatches(conn, tables, showIdSet, workers);
            var anglesByShow = LoadAngles(conn, tables, showIdSet);

            var results = new List<ShowHistoryItem>(shows.Count);
            foreach (var s in shows)
            {
                venues.TryGetValue(s.VenueUid, out var venueInfo);
                int regionCode = s.RegionCode > 0 ? s.RegionCode : venueInfo.RegionCode;
                string regionName = ResolveRegionName(regionCode);

                var broadcasts = broadcastsByShow.TryGetValue(s.Uid, out var bList)
                    ? bList
                    : [];

                var combinedSegments = new List<ShowHistorySegmentItem>();
                if (matchesByShow.TryGetValue(s.Uid, out var mList))
                    combinedSegments.AddRange(mList);
                if (anglesByShow.TryGetValue(s.Uid, out var aList))
                    combinedSegments.AddRange(aList);

                var orderedSegments = combinedSegments
                    .OrderBy(seg => seg.Placement)
                    .ThenBy(seg => seg.Order)
                    .ThenBy(seg => seg.Uid)
                    .ToList();

                results.Add(new ShowHistoryItem(
                    Uid: s.Uid,
                    ShowName: s.ShowName,
                    FedUid: s.FedUid,
                    ShowType: s.ShowType,
                    ShowDate: s.ShowDate,
                    BroadcastDate: s.BroadcastDate,
                    RegionCode: regionCode,
                    RegionName: regionName,
                    VenueUid: s.VenueUid,
                    VenueName: venueInfo.Name ?? string.Empty,
                    Attendance: s.Attendance,
                    OverallRating: s.OverallRating,
                    SellOut: s.SellOut,
                    ShowDuration: s.ShowDuration,
                    ShowDescription: s.ShowDescription,
                    Broadcasts: broadcasts,
                    Segments: orderedSegments));
            }

            return results;
        }
        catch
        {
            return [];
        }
    }

    private static Dictionary<int, List<ShowHistoryBroadcastItem>> LoadBroadcasts(
        OleDbConnection conn,
        HashSet<string> tables,
        HashSet<int> showIds,
        Dictionary<int, string> broadcasters)
    {
        var map = new Dictionary<int, List<ShowHistoryBroadcastItem>>();
        if (!tables.Contains("tblBroadcastHistory"))
            return map;

        try
        {
            using var cmd = new OleDbCommand(
                "SELECT [UID], [ShowHistory], [Broadcaster], [BroadcastDate], [Viewers], [PPVBuys] FROM [tblBroadcastHistory] ORDER BY [BroadcastDate], [UID]",
                conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null) return map;

            var cols = GetColumnSet(reader);
            while (reader.Read())
            {
                int showUid = ReadInt(reader, cols, "ShowHistory");
                if (!showIds.Contains(showUid)) continue;

                int uid = ReadInt(reader, cols, "UID");
                int broadcasterUid = ReadInt(reader, cols, "Broadcaster");
                string broadcasterName = broadcasters.TryGetValue(broadcasterUid, out var bName)
                    ? bName
                    : $"Broadcaster #{broadcasterUid}";

                if (!map.TryGetValue(showUid, out var bucket))
                {
                    bucket = [];
                    map[showUid] = bucket;
                }

                bucket.Add(new ShowHistoryBroadcastItem(
                    uid,
                    broadcasterName,
                    ReadDate(reader, cols, "BroadcastDate"),
                    ReadInt(reader, cols, "Viewers"),
                    ReadInt(reader, cols, "PPVBuys")));
            }
        }
        catch
        {
            // Ignore optional broadcast history error
        }

        return map;
    }

    private static Dictionary<int, List<ShowHistorySegmentItem>> LoadMatches(
        OleDbConnection conn,
        HashSet<string> tables,
        HashSet<int> showIds,
        Dictionary<int, string> workers)
    {
        var map = new Dictionary<int, List<ShowHistorySegmentItem>>();
        if (!tables.Contains("tblMatchHistory"))
            return map;

        var competitorsByMatch = LoadMatchCompetitors(conn, tables);

        try
        {
            using var cmd = new OleDbCommand(
                "SELECT [UID], [ShowHistory], [RecordName], [MatchOrder], [MatchPlacement], [MatchType], [MatchDuration], [MatchRating], [MatchResult], [WinningSide], [Victor], [Defeated], [Title1ChangedHands], [Title2ChangedHands], [Title3ChangedHands], [MatchNotes] FROM [tblMatchHistory] ORDER BY [MatchPlacement], [MatchOrder], [UID]",
                conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null) return map;

            var cols = GetColumnSet(reader);
            while (reader.Read())
            {
                int showUid = ReadInt(reader, cols, "ShowHistory");
                if (!showIds.Contains(showUid)) continue;

                int matchUid = ReadInt(reader, cols, "UID");
                string recordName = ReadString(reader, cols, "RecordName");
                int order = ReadInt(reader, cols, "MatchOrder");
                int placement = ReadInt(reader, cols, "MatchPlacement");
                int duration = ReadInt(reader, cols, "MatchDuration");
                int rating = Math.Clamp(ReadInt(reader, cols, "MatchRating"), 0, 100);
                int winningSide = ReadInt(reader, cols, "WinningSide");
                int victorUid = ReadInt(reader, cols, "Victor");
                int defeatedUid = ReadInt(reader, cols, "Defeated");
                string notes = ReadString(reader, cols, "MatchNotes");
                bool titleChange = ReadBool(reader, cols, "Title1ChangedHands") ||
                                   ReadBool(reader, cols, "Title2ChangedHands") ||
                                   ReadBool(reader, cols, "Title3ChangedHands");

                competitorsByMatch.TryGetValue(matchUid, out var comps);
                string headline = BuildMatchHeadline(recordName, winningSide, victorUid, defeatedUid, workers, comps);

                var detail = new StringBuilder();
                detail.AppendLine(headline);
                if (duration > 0) detail.AppendLine($"Duration: {duration} minutes");
                detail.AppendLine($"Match Rating: {rating}");
                if (titleChange) detail.AppendLine("Title changed hands!");
                if (comps is { Count: > 0 })
                {
                    detail.AppendLine();
                    detail.AppendLine("Competitors:");
                    foreach (var c in comps)
                        detail.AppendLine(c.Rating > 0 ? $"• {c.Name} (Rating: {c.Rating})" : $"• {c.Name}");
                }
                if (!string.IsNullOrWhiteSpace(notes))
                {
                    detail.AppendLine();
                    detail.AppendLine(notes);
                }

                if (!map.TryGetValue(showUid, out var bucket))
                {
                    bucket = [];
                    map[showUid] = bucket;
                }

                bucket.Add(new ShowHistorySegmentItem(
                    Uid: matchUid,
                    IsAngle: false,
                    Placement: placement,
                    Order: order,
                    DisplayText: headline,
                    Rating: rating,
                    DurationMinutes: duration,
                    DetailText: detail.ToString().Trim()));
            }
        }
        catch
        {
            // Ignore optional match history error
        }

        return map;
    }

    private static string BuildMatchHeadline(
        string recordName,
        int winningSide,
        int victorUid,
        int defeatedUid,
        Dictionary<int, string> workers,
        List<(string Name, int Side, int Rating)>? comps)
    {
        if (comps is { Count: >= 2 })
        {
            var sides = comps.GroupBy(c => c.Side).OrderBy(g => g.Key).ToList();
            if (sides.Count >= 2 && winningSide > 0)
            {
                var winners = sides.FirstOrDefault(g => g.Key == winningSide)?.Select(x => x.Name).ToList();
                var losers = sides.Where(g => g.Key != winningSide).SelectMany(g => g.Select(x => x.Name)).ToList();
                if (winners is { Count: > 0 } && losers.Count > 0)
                    return $"{FormatNameList(winners)} defeated {FormatNameList(losers)}";
            }
            if (sides.Count >= 2)
            {
                string sideA = FormatNameList(sides[0].Select(x => x.Name).ToList());
                string sideB = FormatNameList(sides[1].Select(x => x.Name).ToList());
                return $"{sideA} vs. {sideB}";
            }
        }

        if (!string.IsNullOrWhiteSpace(recordName))
            return recordName;

        if (victorUid > 0 && defeatedUid > 0 &&
            workers.TryGetValue(victorUid, out var vName) &&
            workers.TryGetValue(defeatedUid, out var dName))
        {
            return $"{vName} defeated {dName}";
        }

        return "Recorded Match";
    }

    private static string FormatNameList(List<string> names)
    {
        if (names.Count == 0) return string.Empty;
        if (names.Count == 1) return names[0];
        if (names.Count == 2) return $"{names[0]} and {names[1]}";
        return $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";
    }

    private static Dictionary<int, List<(string Name, int Side, int Rating)>> LoadMatchCompetitors(
        OleDbConnection conn,
        HashSet<string> tables)
    {
        var map = new Dictionary<int, List<(string Name, int Side, int Rating)>>();
        if (!tables.Contains("tblMatchHistoryCompetitors"))
            return map;

        try
        {
            using var cmd = new OleDbCommand(
                "SELECT [MatchHistory], [WorkerName], [CompetitorOrder], [Side], [IndividualRating] FROM [tblMatchHistoryCompetitors] ORDER BY [CompetitorOrder], [UID]",
                conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null) return map;

            var cols = GetColumnSet(reader);
            while (reader.Read())
            {
                int matchUid = ReadInt(reader, cols, "MatchHistory");
                string name = ReadString(reader, cols, "WorkerName");
                if (matchUid <= 0 || string.IsNullOrWhiteSpace(name)) continue;

                if (!map.TryGetValue(matchUid, out var bucket))
                {
                    bucket = [];
                    map[matchUid] = bucket;
                }

                bucket.Add((name, ReadInt(reader, cols, "Side", 1), ReadInt(reader, cols, "IndividualRating")));
            }
        }
        catch
        {
            // Ignore optional competitor error
        }

        return map;
    }

    private static Dictionary<int, List<ShowHistorySegmentItem>> LoadAngles(
        OleDbConnection conn,
        HashSet<string> tables,
        HashSet<int> showIds)
    {
        var map = new Dictionary<int, List<ShowHistorySegmentItem>>();
        if (!tables.Contains("tblAngleHistory"))
            return map;

        var participantsByAngle = LoadAngleParticipants(conn, tables);

        try
        {
            using var cmd = new OleDbCommand(
                "SELECT [UID], [ShowHistory], [RecordName], [AngleOrder], [AnglePlacement], [AngleDuration], [AngleRating], [AngleOutput] FROM [tblAngleHistory] ORDER BY [AnglePlacement], [AngleOrder], [UID]",
                conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null) return map;

            var cols = GetColumnSet(reader);
            while (reader.Read())
            {
                int showUid = ReadInt(reader, cols, "ShowHistory");
                if (!showIds.Contains(showUid)) continue;

                int angleUid = ReadInt(reader, cols, "UID");
                string output = ReadString(reader, cols, "AngleOutput");
                string recordName = ReadString(reader, cols, "RecordName");
                string rawText = !string.IsNullOrWhiteSpace(output) ? output : recordName;
                if (string.IsNullOrWhiteSpace(rawText))
                    rawText = "Segment";

                string display = rawText.StartsWith("ANGLE:", StringComparison.OrdinalIgnoreCase)
                    ? rawText
                    : $"ANGLE: {rawText}";

                int order = ReadInt(reader, cols, "AngleOrder");
                int placement = ReadInt(reader, cols, "AnglePlacement");
                int duration = ReadInt(reader, cols, "AngleDuration");
                int rating = Math.Clamp(ReadInt(reader, cols, "AngleRating"), 0, 100);

                var detail = new StringBuilder();
                detail.AppendLine(display);
                if (duration > 0) detail.AppendLine($"Duration: {duration} minutes");
                detail.AppendLine($"Segment Rating: {rating}");

                if (participantsByAngle.TryGetValue(angleUid, out var parts) && parts.Count > 0)
                {
                    detail.AppendLine();
                    detail.AppendLine("Participants:");
                    foreach (var p in parts)
                        detail.AppendLine(p.Rating > 0 ? $"• {p.Name} (Rating: {p.Rating})" : $"• {p.Name}");
                }

                if (!map.TryGetValue(showUid, out var bucket))
                {
                    bucket = [];
                    map[showUid] = bucket;
                }

                bucket.Add(new ShowHistorySegmentItem(
                    Uid: angleUid,
                    IsAngle: true,
                    Placement: placement,
                    Order: order,
                    DisplayText: display,
                    Rating: rating,
                    DurationMinutes: duration,
                    DetailText: detail.ToString().Trim()));
            }
        }
        catch
        {
            // Ignore optional angle history error
        }

        return map;
    }

    private static Dictionary<int, List<(string Name, int Rating)>> LoadAngleParticipants(
        OleDbConnection conn,
        HashSet<string> tables)
    {
        var map = new Dictionary<int, List<(string Name, int Rating)>>();
        if (!tables.Contains("tblAngleHistoryParticipants"))
            return map;

        try
        {
            using var cmd = new OleDbCommand(
                "SELECT [AngleHistory], [WorkerName], [ParticipantOrder], [IndividualRating] FROM [tblAngleHistoryParticipants] ORDER BY [ParticipantOrder]",
                conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null) return map;

            var cols = GetColumnSet(reader);
            while (reader.Read())
            {
                int angleUid = ReadInt(reader, cols, "AngleHistory");
                string name = ReadString(reader, cols, "WorkerName");
                if (angleUid <= 0 || string.IsNullOrWhiteSpace(name)) continue;

                if (!map.TryGetValue(angleUid, out var bucket))
                {
                    bucket = [];
                    map[angleUid] = bucket;
                }

                bucket.Add((name, ReadInt(reader, cols, "IndividualRating")));
            }
        }
        catch
        {
            // Ignore optional participant error
        }

        return map;
    }

    private static Dictionary<int, (string Name, int RegionCode)> LoadVenues(OleDbConnection conn, HashSet<string> tables)
    {
        var map = new Dictionary<int, (string Name, int RegionCode)>();
        if (!tables.Contains("tblVenuesAndLocations"))
            return map;

        try
        {
            using var cmd = new OleDbCommand("SELECT [UID], [InGameName], [RecordName], [Region] FROM [tblVenuesAndLocations]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null) return map;

            var cols = GetColumnSet(reader);
            while (reader.Read())
            {
                int uid = ReadInt(reader, cols, "UID");
                if (uid <= 0) continue;

                string name = ReadString(reader, cols, "InGameName");
                if (string.IsNullOrWhiteSpace(name))
                    name = ReadString(reader, cols, "RecordName");

                map[uid] = (name, ReadInt(reader, cols, "Region"));
            }
        }
        catch
        {
            // Ignore optional venue lookup error
        }

        return map;
    }

    private static Dictionary<int, string> LoadBroadcasters(OleDbConnection conn, HashSet<string> tables)
    {
        var map = new Dictionary<int, string>();
        if (!tables.Contains("tblBroadcaster"))
            return map;

        try
        {
            using var cmd = new OleDbCommand("SELECT [UID], [Name] FROM [tblBroadcaster]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null) return map;

            var cols = GetColumnSet(reader);
            while (reader.Read())
            {
                int uid = ReadInt(reader, cols, "UID");
                string name = ReadString(reader, cols, "Name");
                if (uid > 0 && !string.IsNullOrWhiteSpace(name))
                    map[uid] = name;
            }
        }
        catch
        {
            // Ignore optional broadcaster lookup error
        }

        return map;
    }

    private static Dictionary<int, string> LoadWorkers(OleDbConnection conn, HashSet<string> tables)
    {
        var map = new Dictionary<int, string>();
        string? table = tables.Contains("tblWorker") ? "tblWorker" : (tables.Contains("tblWorkers") ? "tblWorkers" : null);
        if (table is null) return map;

        try
        {
            using var cmd = new OleDbCommand($"SELECT * FROM [{table}]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null) return map;

            var cols = GetColumnSet(reader);
            string? idCol = cols.Contains("WorkerUID") ? "WorkerUID" : (cols.Contains("UID") ? "UID" : null);
            if (idCol is null) return map;

            while (reader.Read())
            {
                int uid = ReadInt(reader, cols, idCol);
                string name = ReadString(reader, cols, "Name");
                if (uid > 0 && !string.IsNullOrWhiteSpace(name))
                    map[uid] = name;
            }
        }
        catch
        {
            // Ignore optional worker lookup error
        }

        return map;
    }

    private static string ResolveRegionName(int code) => code switch
    {
        9 => "Great Lakes",
        10 => "Mid Atlantic",
        11 => "Mid South",
        12 => "Mid West",
        13 => "New England",
        14 => "North West",
        15 => "South East",
        16 => "South West",
        17 => "Tri State",
        18 => "Puerto Rico",
        19 => "Hawaii",
        20 => "Alberta",
        21 => "British Columbia",
        22 => "Manitoba",
        23 => "Ontario",
        24 => "Quebec",
        25 => "Saskatchewan",
        26 => "The Maritimes",
        27 => "Centro",
        28 => "Noreste",
        29 => "Noroccidente",
        30 => "Occidente",
        31 => "Sur",
        32 => "Sureste",
        33 => "Midlands",
        34 => "Northern England",
        35 => "Southern England",
        36 => "Ireland",
        37 => "Scotland",
        38 => "Wales",
        39 => "Central Europe",
        40 => "Eastern Europe",
        41 => "Eastern-Central Europe",
        42 => "Iberia",
        43 => "Northern Europe",
        44 => "Southern Europe",
        45 => "Southern Mediterranean",
        46 => "Western Europe",
        47 => "Chubu",
        48 => "Chugoku",
        49 => "Hokkaido",
        50 => "Kansai",
        51 => "Kanto",
        52 => "Kyushu",
        53 => "Shikoku",
        54 => "Tohoku",
        55 => "Eastern India",
        56 => "Northern India",
        57 => "Southern India",
        58 => "Western India",
        59 => "New South Wales",
        60 => "New Zealand",
        61 => "Queensland",
        62 => "South Australia",
        63 => "Tasmania",
        64 => "Victoria",
        65 => "Western Australia",
        66 => "Northern South America",
        67 => "Andean Region",
        68 => "Brazil",
        69 => "Southern Cone",
        70 => "Other South America",
        71 => "North Africa",
        72 => "West Africa",
        73 => "Central Africa",
        74 => "East Africa",
        75 => "Southern Africa",
        76 => "China",
        77 => "Korea",
        78 => "Southeast Asia",
        79 => "Central Asia",
        80 => "Western Asia",
        _ => string.Empty
    };

    private static OleDbConnection OpenConnection(string databasePath)
    {
        var conn = new OleDbConnection($"Provider=Microsoft.ACE.OLEDB.12.0;Data Source={databasePath};Persist Security Info=False;");
        conn.Open();
        return conn;
    }

    private static HashSet<string> GetTableNames(OleDbConnection conn)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var schema = conn.GetOleDbSchemaTable(OleDbSchemaGuid.Tables, [null, null, null, "TABLE"]);
        if (schema is null) return names;
        foreach (DataRow row in schema.Rows)
        {
            string? name = row["TABLE_NAME"]?.ToString();
            if (!string.IsNullOrWhiteSpace(name))
                names.Add(name);
        }
        return names;
    }

    private static HashSet<string> GetColumnSet(IDataRecord reader)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < reader.FieldCount; i++)
            set.Add(reader.GetName(i));
        return set;
    }

    private static string ReadString(IDataRecord r, HashSet<string> cols, string col)
    {
        if (!cols.Contains(col)) return string.Empty;
        object? val = r[col];
        return val is null or DBNull ? string.Empty : Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
    }

    private static int ReadInt(IDataRecord r, HashSet<string> cols, string col, int fallback = 0)
    {
        if (!cols.Contains(col)) return fallback;
        object? val = r[col];
        if (val is null or DBNull) return fallback;
        if (double.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out double d))
            return (int)Math.Round(d, MidpointRounding.AwayFromZero);
        return fallback;
    }

    private static bool ReadBool(IDataRecord r, HashSet<string> cols, string col, bool fallback = false)
    {
        if (!cols.Contains(col)) return fallback;
        object? val = r[col];
        if (val is null or DBNull) return fallback;
        if (val is bool b) return b;
        string s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        if (bool.TryParse(s, out bool parsed)) return parsed;
        if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out double d))
            return Math.Abs(d) > 0.0001;
        return fallback;
    }

    private static DateTime? ReadDate(IDataRecord r, HashSet<string> cols, string col)
    {
        if (!cols.Contains(col)) return null;
        object? val = r[col];
        if (val is null or DBNull) return null;
        if (val is DateTime dt) return dt.Year > 1900 ? dt : null;
        string s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed) && parsed.Year > 1900)
            return parsed;
        return null;
    }
}