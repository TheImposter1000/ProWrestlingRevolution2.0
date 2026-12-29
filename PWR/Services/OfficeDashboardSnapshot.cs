using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Media;

namespace PWR.Services;

// A selected session scope, not a durable player assignment. A future save player
// adapter can supply the same context once its verified ownership mapping exists.
public sealed record OfficeReadContext(int CompanyUid, string PlayerName, string Role, bool SinglePlayer);
public sealed record OfficeLine(string Text, bool Important = false);
public sealed record OfficeDashboardSnapshot(int? CompanyUid, string CompanyName, string Initials,
    ImageSource? Logo, IReadOnlyList<OfficeLine> Summary, IReadOnlyList<OfficeLine> Assistant,
    IReadOnlyList<OfficeLine> Diary, IReadOnlyList<OfficeLine> Roster, IReadOnlyList<OfficeLine> Birthdays)
{
    public bool HasCompany => CompanyUid is > 0 && !string.IsNullOrWhiteSpace(CompanyName);
    public string Title => HasCompany ? $"The {CompanyName} office" : "Company office";
    public static OfficeDashboardSnapshot NoCompany(string reason = "No player company assignment is available for this save.") =>
        new(null, "", "", null, [new(reason)], [], [], [], []);
}

public static class OfficeDashboardProjection
{
    public static IReadOnlyList<InsiderArchiveRow> CompanySchedule(IEnumerable<InsiderArchiveRow> schedule,
        int companyUid, DateTime? current) => current is not DateTime date || companyUid <= 0 ? [] :
        schedule.Where(s => s.CompanyUid == companyUid && s.Date.Date >= date.Date)
            .DistinctBy(s => (s.Name, s.Date.Date, s.IsEvent, s.IsTelevision))
            .OrderBy(s => s.Date).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToArray();

    public static OfficeLine NextShow(IEnumerable<InsiderArchiveRow> companySchedule, DateTime? current, bool television)
    {
        string noun = television ? "TV show" : "event";
        var next = companySchedule.Where(s => television ? s.IsTelevision : s.IsEvent)
            .OrderBy(s => s.Date).FirstOrDefault();
        if (next is null || current is not DateTime date)
            return new($"No upcoming {noun} is recorded.");
        var days = (next.Date.Date - date.Date).Days;
        var when = days == 0 ? "today" : days == 1 ? "tomorrow" :
            next.Date.ToString("dddd dd MMMM yyyy", CultureInfo.InvariantCulture);
        return new($"The next {noun} is scheduled to be {next.Name}, {when}.", days == 0);
    }
}
