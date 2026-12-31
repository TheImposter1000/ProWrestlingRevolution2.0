namespace PWR.ViewModels;

public sealed record EditorSection(string Table, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// The Current Section dropdown preserves the user-specified order and uses
/// friendly labels without changing the names of physical MDB tables.
/// Supporting tables remain inside their owning editors and database metadata
/// belongs to Database Details.
/// </summary>
public static class EditorSectionCatalog
{
    // Explicit user order: intentionally not re-sorted alphabetically. In particular
    // Hall of Immortals precedes Hall of Fame, as requested.
    private static readonly EditorSection[] DropdownEntries =
    [
        new("tblAllianceMembership", "Alliance Members"),
        new("tblAlliance", "Alliance"),
        new("tblAlternative", "Alter Egos"),
        new("tblCommercialBrand", "Brands"),
        new("tblBroadcaster", "Broadcaster"),
        new("tblBroadcastingAgreement", "Broadcasting Agreement"),
        new("tblChemistry", "Chemistry"),
        new("tblCommentaryExperience", "Commentary Experience"),
        new("tblCompany", "Company"),
        new("tblCompanyRelationship", "Company Relationship"),
        new("tblContract", "Contracts"),
        new("tblEndOfYearAwards", "End Of Year Awards"),
        new("tblEndOfYearCompanyAwards", "End Of Year Company Awards"),
        new("tblEvent", "Events"),
        new("tblExcursion", "Excursions"),
        new("tblFreePics", "Free Pictures"),
        new("tblGimmick", "Gimmick Ideas"),
        new("tblGraduate", "Graduates"),
        new("tblHallOfImmortals", "Hall of Immortals"),
        new("tblHallOfFame", "Hall of Fame"),
        new("tblInjury", "Injuries"),
        new("tblInjuryHistory", "Injury History"),
        new("tblMaskHairHistory", "Mask And Hair History"),
        new("tblMatchType", "Match Types"),
        new("tblMediaGroup", "Media Group"),
        new("tblMoveSet", "Movesets"),
        new("tblWrestlingMove", "Moves"),
        new("tblNarrative", "Narrative"),
        new("tblOnThisDay", "On This Day"),
        new("tblPodcast", "Podcast"),
        new("tblPodcastAgreement", "Podcast Agreement"),
        new("tblPower500", "Power 500"),
        new("tblScandal", "Scandals"),
        new("tblShowHistory", "Show History"),
        new("tblGenerateShow", "Show Names"),
        new("tblCompanySponsorship", "Sponsorship"),
        new("tblStable", "Stables"),
        new("tblGenerateStable", "Stable Names"),
        new("tblStartAway", "Starting Absences"),
        new("tblStartInjury", "Starting Injuries"),
        new("tblStartingMorale", "Starting Morale"),
        new("tblStartStoryline", "Starting Storylines"),
        new("tblTagTeam", "Tag Teams"),
        new("tblTagTeamExperience", "Tag Team Experience"),
        new("tblGenerateTeam", "Tag Team Names"),
        new("tblTitleBelt", "Title"),
        new("tblTitleLineage", "Title Lineage"),
        new("tblGenerateTitle", "Title Names"),
        new("tblTrainingFacility", "Training Facilities"),
        new("tblTribute", "Tribute Shows"),
        new("tblTVShow", "TV Show"),
        new("tblVenuesAndLocations", "Venues and Location"),
        new("tblGenerateName", "Worker Names"),
        new("tblWorkerRelationship", "Worker Relationship"),
        new("tblWorker", "Worker"),
    ];

    public static IReadOnlyList<EditorSection> CurrentSections { get; } =
        Array.AsReadOnly(DropdownEntries);

    public static IReadOnlyList<EditorSection> IndependentSections => CurrentSections;

    public static string? DefaultTable(IReadOnlyList<EditorSection> installed) =>
        installed.FirstOrDefault(s=>s.Table.Equals("tblCompany",StringComparison.OrdinalIgnoreCase))?.Table
        ?? installed.FirstOrDefault()?.Table;

    // These tables are edited inside their parent record rather than appearing
    // as a separate Current Section option.
    public static IReadOnlyDictionary<string, string> AttachedTables { get; } =
        new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["tblAngleHistory"] = "tblShowHistory",
                ["tblAngleHistoryParticipants"] = "tblShowHistory",
                ["tblAttribute"] = "tblWorker",
                ["tblBroadcastHistory"] = "tblShowHistory",
                ["tblBusinessHistory"] = "tblWorker",
                ["tblCompanyBackstage"] = "tblCompany",
                ["tblCompanyBio"] = "tblCompany",
                ["tblCompanyBrand"] = "tblCompany",
                ["tblCompanyDeptProduction"] = "tblCompany",
                ["tblCompanyPopularity"] = "tblCompany",
                ["tblCompanyPower"] = "tblCompany",
                ["tblCompanyProduct"] = "tblCompany",
                ["tblHiringRules"] = "tblCompany",
                ["tblJobHistory"] = "tblWorker",
                ["tblMatchHistory"] = "tblShowHistory",
                ["tblMatchHistoryCompetitors"] = "tblShowHistory",
                ["tblMoveSetArsenal"] = "tblMoveSet",
                ["tblNarrativeEffect"] = "tblNarrative",
                ["tblNarrativeRequirement"] = "tblNarrative",
                ["tblStartStorylineParticipants"] = "tblStartStoryline",
                ["tblWorkerBio"] = "tblWorker",
                ["tblWorkerBusinessSkills"] = "tblWorker",
                ["tblWorkerHealth"] = "tblWorker",
                ["tblWorkerPopularity"] = "tblWorker",
                ["tblWorkerSkills"] = "tblWorker",
            });

    // Database Details is a separate editor action; it is not a dropdown section.
    public static IReadOnlyList<string> DatabaseDetailsTables { get; } =
        Array.AsReadOnly(new[] { "tblInfo", "tblGameAreaStatus" });

    // These are alternate layouts, not additional tables in the approved 82-table split schema.
    public static IReadOnlyList<string> AlternateDatabaseDetailsTables { get; } =
        Array.AsReadOnly(new[] { "tblDatabaseInfo", "tblDatabaseDetails" });

    public static IReadOnlyList<EditorSection> ForTables(IEnumerable<string> installedTables)
    {
        ArgumentNullException.ThrowIfNull(installedTables);
        var available = new HashSet<string>(installedTables, StringComparer.OrdinalIgnoreCase);
        return DropdownEntries.Where(section => available.Contains(section.Table)).ToArray();
    }
}
