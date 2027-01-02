using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using PWR.ViewModels;

namespace PWR.Editor;

internal static class HistoricalWorkerReference
{
    internal const int CustomUid = -1;
    internal const int MaxNameLength = 255;
    internal static WorkerOption CustomOption => new(CustomUid, "Historical worker");

    // The blank dropdown entry is a UI choice, not a worker record.
    internal static bool TryAppearance(int selectedUid, string? customName,
        IReadOnlyList<WorkerOption> workers, out int uid, out string name)
    {
        uid = selectedUid == 0 ? CustomUid : selectedUid;
        name = uid == CustomUid ? customName?.Trim() ?? "" :
            uid > 0 ? workers.FirstOrDefault(w => w.Code == selectedUid)?.Label.Trim() ?? "" : "";
        return name.Length is > 0 and <= MaxNameLength && !name.Contains('\r') && !name.Contains('\n');
    }

    internal static bool TryHolder(int uid, string? typedName,
        IReadOnlyList<WorkerOption> workers, out int storedUid, out string name)
    {
        storedUid = uid;
        name = typedName?.Trim() ?? "";
        if (uid == 0 && name.Length > 0) storedUid = CustomUid;
        if (uid > 0 && name.Length == 0)
            name = workers.FirstOrDefault(w => w.Code == uid)?.Label.Trim() ?? "";
        return storedUid == 0 ? name.Length == 0 :
            (storedUid == CustomUid || storedUid > 0) && name.Length is > 0 and <= MaxNameLength;
    }

    // Result selections use competitor order, never worker UID: multiple historical
    // competitors have the same -1 UID. A readable note preserves the exact choice.
    private static readonly Regex ResultNote = new(
        @"(?m)^\[PWR historical (victor|defeated) (\d+)\] ([^\r\n]*)\r?\n?",
        RegexOptions.CultureInvariant);

    internal static string UserNotes(string? notes) =>
        ResultNote.Replace(notes ?? "", "").Trim();

    internal static string SaveResultNotes(string? notes, MatchCompetitorDraft? victor,
        MatchCompetitorDraft? defeated)
    {
        var lines = new List<string>();
        var user = UserNotes(notes);
        if (user.Length > 0) lines.Add(user);
        void Add(string role, MatchCompetitorDraft? competitor)
        {
            if (competitor?.WorkerUid == CustomUid)
                lines.Add($"[PWR historical {role} {competitor.CompetitorOrder}] {competitor.WorkerName}");
        }
        Add("victor", victor);
        Add("defeated", defeated);
        return string.Join(Environment.NewLine, lines);
    }

    internal static int? RestoreResultOrder(int uid, string? notes, string role,
        IReadOnlyList<MatchCompetitorDraft> competitors, int winningSide)
    {
        if (uid == 0) return 0;
        var matches = competitors.Where(c => c.WorkerUid == uid).ToArray();
        if (uid == CustomUid)
        {
            foreach (Match marker in ResultNote.Matches(notes ?? ""))
                if (marker.Groups[1].Value == role &&
                    int.TryParse(marker.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int order))
                {
                    var name = marker.Groups[3].Value.Trim();
                    var exact = matches.FirstOrDefault(c => c.CompetitorOrder == order && c.WorkerName == name);
                    if (exact is not null) return exact.CompetitorOrder;
                    var named = matches.Where(c => c.WorkerName == name).ToArray();
                    if (named.Length == 1) return named[0].CompetitorOrder;
                }
            if (winningSide > 0)
            {
                var side = matches.Where(c => role == "victor" ? c.Side == winningSide : c.Side != winningSide).ToArray();
                if (side.Length == 1) return side[0].CompetitorOrder;
            }
        }
        return matches.Length == 1 ? matches[0].CompetitorOrder : null;
    }
}

internal sealed record HistoricalShowDefinition(int Uid, int CompanyUid, string Name);

internal static class HistoricalShowLinks
{
    internal static IReadOnlyList<WorkerOption> Options(int showType, int companyUid,
        IEnumerable<HistoricalShowDefinition> events, IEnumerable<HistoricalShowDefinition> television)
    {
        IEnumerable<HistoricalShowDefinition> source = showType switch
        {
            1 => events,
            2 or 3 => television,
            _ => Array.Empty<HistoricalShowDefinition>()
        };
        return new[] { new WorkerOption(0, "None / One-Off Show") }
            .Concat(source.Where(s => s.Uid > 0 && (companyUid <= 0 || s.CompanyUid == companyUid))
                .GroupBy(s => s.Uid).Where(g => g.Count() == 1).Select(g => g.Single())
                .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .Select(s => new WorkerOption(s.Uid, s.Name))).ToArray();
    }
}
