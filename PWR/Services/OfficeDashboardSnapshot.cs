using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Media;

namespace PWR.Services;

// A read-only projection of either the confirmed starting choice or the existing saved player.
public sealed record OfficeReadContext(int CompanyUid, string PlayerName, string Role, bool SinglePlayer,
    bool IsSavedAssignment = false);

// Existing tblPlayerInfo.Role byte codes confirmed for PWR; these are not Business History codes.
public enum SavedPlayerRole : byte { Unemployed = 0, Owner = 1, HeadBooker = 2 }
public sealed record OfficeSavedPlayer(int? WorkerUid, int? CompanyUid, int? RoleCode);
public sealed record OfficeAssignmentResolution(OfficeReadContext? Context, string UnavailableReason);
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
    public static OfficeAssignmentResolution ResolveSavedPlayer(IReadOnlyList<OfficeSavedPlayer> players,
        IEnumerable<(int? Uid, string Name)> workers, IEnumerable<(int? Uid, string Name)> companies)
    {
        if (players.Count == 0)
            return new(null, "No player assignment is recorded in this save.");
        // Multi-player turn selection is not connected. Do not choose someone else's company.
        if (players.Count != 1)
            return new(null, "The active player could not be resolved from this save's player records.");
        var player = players[0];
        if (player.RoleCode == (int)SavedPlayerRole.Unemployed)
            return new(null, "You are currently unemployed.");
        var role = player.RoleCode switch
        {
            (int)SavedPlayerRole.Owner => "Owner",
            (int)SavedPlayerRole.HeadBooker => "Head Booker",
            _ => ""
        };
        if (role.Length == 0)
            return new(null, "The saved player role could not be resolved.");
        if (player.WorkerUid is not int workerUid || workerUid <= 0)
            return new(null, "The saved player has no valid worker reference.");
        var workerMatches = workers.Where(w => w.Uid == workerUid).ToArray();
        if (workerMatches.Length != 1 || string.IsNullOrWhiteSpace(workerMatches[0].Name))
            return new(null, "The saved player character could not be resolved.");
        if (player.CompanyUid is not int companyUid || companyUid <= 0)
            return new(null, "The saved player has no valid company reference.");
        var companyMatches = companies.Where(c => c.Uid == companyUid).ToArray();
        if (companyMatches.Length != 1 || string.IsNullOrWhiteSpace(companyMatches[0].Name))
            return new(null, "The saved player company could not be resolved.");
        return new(new OfficeReadContext(companyUid, workerMatches[0].Name, role, true,
            IsSavedAssignment: true), "");
    }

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
