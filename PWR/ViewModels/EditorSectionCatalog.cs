namespace PWR.ViewModels;

public sealed record EditorSection(string Table, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// User-approved Current Section entries for the default database.
/// Supporting tables remain in their parent editor and database metadata is
/// accessed through Database Details, not Current Section.
/// </summary>
public static class EditorSectionCatalog
{
    private static readonly EditorSection[] Entries =
    [
        new("tblAllianceMembership", "Alliance Membership"),
        new("tblAlliance", "Alliances"),
        new("tblAlternative", "Alter Egos"),
        new("tblCommercialBrand", "Brands"),
        new("tblBroadcaster", "Broadcasters"),
        new("tblBroadcastingAgreement", "Broadcasting Agreements"),
        new("tblChemistry", "Chemistry"),
        new("tblCommentaryExperience", "Commentary Experience"),
        new("tblCompany", "Companies"),
        new("tblEndOfYearCompanyAwards", "Company Awards"),
        new("tblCompanyRelationship", "Company Relationships"),
        new("tblContract", "Contracts"),
        new("tblEndOfYearAwards", "End of Year Awards"),
        new("tblEvent", "Events"),
        new("tblExcursion", "Excursions"),
        new("tblFreePics", "Free Pictures"),
        new("tblGimmick", "Gimmicks"),
        new("tblGraduate", "Graduates"),
        new("tblHallOfFame", "Hall of Fame"),
        new("tblHallOfImmortals", "Hall of Immortals"),
        new("tblInjury", "Injuries"),
        new("tblInjuryHistory", "Injury History"),
        new("tblMaskHairHistory", "Mask and Hair History"),
        new("tblMatchType", "Match Types"),
        new("tblMediaGroup", "Media Groups"),
        new("tblMoveSet", "Move Sets"),
        new("tblNarrative", "Narratives"),
        new("tblOnThisDay", "On This Day"),
        new("tblPodcastAgreement", "Podcast Agreements"),
        new("tblPodcast", "Podcasts"),
        new("tblPower500", "Power 500"),
        new("tblScandal", "Scandals"),
        new("tblShowHistory", "Show History"),
        new("tblCompanySponsorship", "Sponsorships"),
        new("tblStable", "Stables"),
        new("tblStartAway", "Starting Absences"),
        new("tblStartInjury", "Starting Injuries"),
        new("tblStartingMorale", "Starting Morale"),
        new("tblStartStoryline", "Starting Storylines"),
        new("tblTagTeamExperience", "Tag Team Experience"),
        new("tblTagTeam", "Tag Teams"),
        new("tblTitleLineage", "Title Lineage"),
        new("tblTitleBelt", "Titles"),
        new("tblTrainingFacility", "Training Facilities"),
        new("tblTribute", "Tributes"),
        new("tblTVShow", "TV Shows"),
        new("tblVenuesAndLocations", "Venues and Locations"),
        new("tblWorkerRelationship", "Worker Relationships"),
        new("tblWorker", "Workers"),
        new("tblWrestlingMove", "Wrestling Moves"),

        // Name pools appear at the end rather than among regular records.
        new("tblGenerateName", "Worker Names"),
        new("tblGenerateShow", "Show Names"),
        new("tblGenerateStable", "Stable Names"),
        new("tblGenerateTeam", "Tag Team Names"),
        new("tblGenerateTitle", "Title Names"),
    ];

    public static IReadOnlyList<EditorSection> IndependentSections { get; } =
        Array.AsReadOnly(Entries);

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

    public static IReadOnlyList<EditorSection> ForTables(IEnumerable<string> installedTables)
    {
        ArgumentNullException.ThrowIfNull(installedTables);
        var available = new HashSet<string>(installedTables, StringComparer.OrdinalIgnoreCase);
        return Entries.Where(section => available.Contains(section.Table)).ToArray();
    }
}
