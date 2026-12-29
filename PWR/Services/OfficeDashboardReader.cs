using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PWR.Editor;

namespace PWR.Services;

public static partial class InsiderNewsService
{
    private static OfficeDashboardSnapshot ReadOfficeDashboard(OfficeReadContext? context, DateTime? current,
        Func<string, List<Row>> read, InsiderWebsiteArchive archive, string pictureFolder)
    {
        if (context is null || context.CompanyUid <= 0)
            return OfficeDashboardSnapshot.NoCompany();
        int companyUid = context.CompanyUid;
        var company = read("tblCompany").FirstOrDefault(r => Int(r, "FedUID") == companyUid);
        var name = Text(company, "Name");
        if (company is null || name.Length == 0)
            return OfficeDashboardSnapshot.NoCompany("The selected company is not available in the save.");
        var initials = Text(company, "Initals");
        if (initials.Length == 0) initials = Text(company, "Initials");
        var shortName = initials.Length > 0 ? initials : name;
        var logo = CompanySelectionService.FindLogo(Text(company, "Logo"), pictureFolder);
        var summary = new List<OfficeLine>();
        if (!string.IsNullOrWhiteSpace(context.PlayerName) && !string.IsNullOrWhiteSpace(context.Role))
            summary.Add(new(context.IsSavedAssignment
                ? $"You ({context.PlayerName}) are the current {context.Role.ToLowerInvariant()} of {shortName}."
                : $"You ({context.PlayerName}) have selected the {context.Role.ToLowerInvariant()} role for {shortName}."));
        var size = DatabaseClassificationCatalog.CompanySize.FirstOrDefault(o => o.Code == Int(company, "CompanySize"))?.Label;
        var rank = Int(company, "Ranking");
        if (!string.IsNullOrWhiteSpace(size) || rank is > 0)
            summary.Add(new(string.Join(" ", new[] {
                string.IsNullOrWhiteSpace(size) ? "" : $"{shortName} are considered to be {size} in size.",
                rank is > 0 ? $"They are ranked #{rank} in the world." : ""
            }.Where(s => s.Length > 0))));
        if (decimal.TryParse(Text(company, "Money"), NumberStyles.Number, CultureInfo.InvariantCulture, out var money))
            summary.Add(new($"You have {money.ToString("$#,##0;-$#,##0;$0", CultureInfo.InvariantCulture)} available."));
        var prestige = Int(company, "Prestige");
        var momentum = Int(company, "Momentum");
        var scores = new List<string>();
        if (prestige is >= 0 and <= 100) scores.Add($"prestige of {prestige}/100");
        if (momentum is >= 0 and <= 100) scores.Add($"momentum of {momentum}/100");
        if (scores.Count > 0) summary.Add(new($"{shortName} have {string.Join(" and ", scores)}."));
        var schedule = OfficeDashboardProjection.CompanySchedule(archive.Diary, companyUid, current);
        summary.Add(OfficeDashboardProjection.NextShow(schedule, current, false));
        summary.Add(OfficeDashboardProjection.NextShow(schedule, current, true));
        var diary = schedule.Select(s => new OfficeLine($"{s.DateText}  •  {s.Name}  •  {(s.IsEvent && s.IsTelevision ? "Television special" : s.IsTelevision ? "Television" : "Event")}",
            current is DateTime date && s.Date.Date == date.Date)).ToArray();

        var workers = read("tblWorker").Where(r => Int(r, "WorkerUID") is > 0)
            .GroupBy(r => Int(r, "WorkerUID")!.Value).Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single());
        (int Uid, string Name)[] roster = current is not DateTime gameDate ? [] : read("tblContract")
            .Where(r => Int(r, "Employer") == companyUid && Int(r, "Employee") is int id && workers.ContainsKey(id)
                && (Date(r, "ContractBegins") is not DateTime starts || starts.Date <= gameDate.Date))
            .GroupBy(r => Int(r, "Employee")!.Value)
            .Select(g => (Uid: g.Key, Name: Text(g.First(), "Name") is { Length: > 0 } contractName
                ? contractName : Text(workers[g.Key], "Name")))
            .Where(r => r.Name.Length > 0 && !Bool(workers[r.Uid], "Deceased"))
            .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        var rosterLines = roster.Select(r => new OfficeLine(r.Name)).ToArray();
        var birthdays = new List<OfficeLine>();
        if (current is DateTime today)
        {
            foreach (var entry in roster)
                if (Date(workers[entry.Uid], "Born") is DateTime birth && birth.Date < today.Date &&
                    birth.Month == today.Month && birth.Day == today.Day &&
                    !Bool(workers[entry.Uid], "Dead") &&
                    (Date(workers[entry.Uid], "Death") is not DateTime death || death.Date > today.Date))
                    birthdays.Add(new($"{entry.Name} turns {today.Year - birth.Year} today."));
        }

        // The approved Assistant table has no company/player ID. Only show its already
        // recorded current notices in the known single-player session; do not generate
        // notifications, infer category IDs, or expose unscoped notices for other players.
        var notices = new List<OfficeLine>();
        if (context.SinglePlayer && current is DateTime dateNow)
        {
            notices.AddRange(read("tblAssistantNotification")
                .Where(r => Date(r, "NotificationDate") is DateTime date && date.Date <= dateNow.Date
                    && Text(r, "NotificationText").Length > 0)
                .OrderBy(r => Date(r, "NotificationDate")).ThenBy(r => Int(r, "UID"))
                .Select(r => new OfficeLine(Text(r, "NotificationText"), Bool(r, "Important"))));
        }
        return new(companyUid, name, initials, logo, summary, notices, diary, rosterLines, birthdays);
    }
}
