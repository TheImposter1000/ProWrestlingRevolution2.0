using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Editor;
using PWR.Gameplay.Events;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.CompanySizes;
using PWR.ViewModels;
using Catalog = PWR.Editor.DatabaseClassificationCatalog;

namespace PWR.Tests;

[TestClass]
public sealed class DatabaseClassificationTests
{
    private static string Normalize(string label) =>
        new string(label.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static void CheckEnum<T>(IReadOnlyList<WorkerOption> options) where T : struct, Enum
    {
        var values = Enum.GetValues<T>();
        Assert.AreEqual(values.Length, options.Count, typeof(T).Name);
        foreach (var value in values)
        {
            var code = Convert.ToInt32(value);
            var option = options.SingleOrDefault(o => o.Code == code);
            Assert.IsNotNull(option, $"{typeof(T).Name} is missing code {code}");
            Assert.AreEqual(Normalize(value.ToString()), Normalize(option!.Label), $"{typeof(T).Name} code {code}");
        }
    }

    [TestMethod]
    public void ExplicitGameplayStorageCodesMatchEditorLabels()
    {
        CheckEnum<PWR.Gameplay.Ratings.MatchChemistryType>(Catalog.ChemistryType);
        CheckEnum<PWR.Gameplay.Commentary.CommentaryExperienceLevel>(Catalog.CommentaryExperience);
        CheckEnum<PWR.Gameplay.Relationships.FamilyRelationship>(Catalog.FamilyRelationship);
        CheckEnum<PWR.Gameplay.Relationships.PersonalRelationship>(Catalog.PersonalRelationship);
        CheckEnum<PWR.Gameplay.Relationships.ProfessionalRelationship>(Catalog.ProfessionalRelationship);
        CheckEnum<PWR.Gameplay.Relationships.RomanticRelationship>(Catalog.RomanticRelationship);
        CheckEnum<PWR.Gameplay.CompanyRelationships.CompanyOpinionClass>(Catalog.CompanyOpinion);
        CheckEnum<PWR.Gameplay.Broadcasting.BroadcasterSize>(Catalog.BroadcasterSize);
        CheckEnum<PWR.Gameplay.Broadcasting.BroadcastType>(Catalog.BroadcasterType);
        CheckEnum<PWR.Gameplay.Broadcasting.BroadcastStyle>(Catalog.BroadcastStyle);
        CheckEnum<PWR.Gameplay.Broadcasting.WrestlingStance>(Catalog.WrestlingStance);
        CheckEnum<PWR.Gameplay.Broadcasting.BroadcastRisk>(Catalog.BroadcastRisk);
        CheckEnum<PWR.Gameplay.Broadcasting.BroadcastClosureType>(Catalog.ClosureType);
        CheckEnum<PWR.Gameplay.Broadcasting.BroadcastPurpose>(Catalog.BroadcastPurpose);
        CheckEnum<PWR.Gameplay.Broadcasting.BroadcastTimeSlot>(Catalog.BroadcastTimeSlot);
        CheckEnum<PWR.Gameplay.CompanyPopularity.EventClassification>(Catalog.EventIntent);
        CheckEnum<PWR.Gameplay.Events.EventSchedule>(Catalog.EventSchedule);
        CheckEnum<PWR.Gameplay.Ratings.MatchRule>(Catalog.MatchRules);
        CheckEnum<PWR.Gameplay.Ratings.EntranceType>(Catalog.MatchEntrances);
        CheckEnum<PWR.Gameplay.Podcasts.PodcastType>(Catalog.PodcastType);
        CheckEnum<PWR.Gameplay.Podcasts.PodcastFormat>(Catalog.PodcastFormat);
        CheckEnum<PWR.Gameplay.CommercialPartnerships.EndorsementSignificance>(Catalog.CommercialSignificance);
        CheckEnum<PWR.Gameplay.CommercialPartnerships.SponsorshipType>(Catalog.SponsorshipType);
        CheckEnum<PWR.Gameplay.TrainingFacilities.TrainingFacilityType>(Catalog.FacilityType);
        CheckEnum<PWR.Gameplay.TrainingFacilities.GraduateGender>(Catalog.GraduateGender);
        CheckEnum<PWR.Gameplay.TrainingFacilities.AiGraduateHiring>(Catalog.AiGraduateHiring);
        CheckEnum<PWR.Booking.VenueManagementType>(Catalog.VenueManagement);
        CheckEnum<PWR.Gameplay.Storylines.StorylineType>(Catalog.StorylineType);
        CheckEnum<PWR.Gameplay.Storylines.StorylineStage>(Catalog.StorylineStage);
        CheckEnum<PWR.Gameplay.Storylines.ParticipantRole>(Catalog.StorylineRole);
        CheckEnum<PWR.Gameplay.TrainingFacilities.FacilityClosureType>(Catalog.ClosureType);
        CheckEnum<EventType>(DatabaseClassificationCatalog.CompanyRecords.EventType);
        CheckEnum<MatchChemistryLevel>(Catalog.ChemistryLevel.Where(o => o.Code != 3).ToArray());
        Assert.AreEqual("Neutral", Catalog.Label(Catalog.ChemistryLevel, 3)); // legacy no-effect record
    }

    [TestMethod]
    public void MatchStructuresAndCompanySizeUseExistingCodeContracts()
    {
        CollectionAssert.AreEqual(Enumerable.Range(1, 67).ToArray(), Catalog.MatchFormat.Select(o => o.Code!.Value).ToArray());
        foreach (var option in Catalog.MatchFormat)
        {
            var sizes = MatchBookingRules.TeamSizes(option.Code!.Value);
            if (option.Code <= 6)
                Assert.AreEqual($"{sizes[0]} vs {sizes[1]}", option.Label);
            else if (option.Code <= 14)
                Assert.AreEqual($"{sizes.Count} Way Singles", option.Label);
            else if (option.Code <= 18)
                Assert.AreEqual($"{sizes.Count} Way Tag Team", option.Label);
            else if (option.Code <= 20)
                Assert.AreEqual($"{sizes.Count} Way Trios", option.Label);
            else if (option.Code <= 26)
                Assert.AreEqual($"{sizes[0]} vs {sizes[1]}", option.Label);
            else
                Assert.AreEqual($"Battle Royal ({sizes.Count} Competitors)", option.Label);
        }
        foreach (var option in Catalog.CompanySize)
            Assert.AreEqual(option.Label, CompanySizeRules.FromCode(option.Code!.Value).ToString());
        Assert.AreSame(Catalog.CompanySize, BroadcasterEditorViewModel.DefaultCompanySizeOptions);
        Assert.AreSame(Catalog.MatchFormat, MatchTypeEditorViewModel.DefaultMatchFormatOptions);
    }

    [TestMethod]
    public void ProductionAndSignificanceShareTheCorrectCatalogues()
    {
        Assert.AreSame(Catalog.Merchandising, DatabaseClassificationCatalog.CompanyRecords.ProductionOptionsFor("Merchandising"));
        Assert.AreSame(Catalog.ProductionValues, DatabaseClassificationCatalog.CompanyRecords.ProductionOptionsFor("ProductionValues"));
        Assert.AreSame(Catalog.LiveEventExperience, DatabaseClassificationCatalog.CompanyRecords.ProductionOptionsFor("LiveEventExperience"));
        Assert.AreSame(Catalog.BroadcastQuality, DatabaseClassificationCatalog.CompanyRecords.ProductionOptionsFor("BroadcastQuality"));
        Assert.AreSame(Catalog.Music, DatabaseClassificationCatalog.CompanyRecords.ProductionOptionsFor("Music"));
        Assert.AreSame(Catalog.ProductionValues, BroadcasterEditorViewModel.DefaultProductionTierOptions);
        Assert.AreSame(Catalog.Music, BroadcasterEditorViewModel.DefaultMusicTierOptions);
        Assert.AreSame(CommercialBrandEditorViewModel.DefaultSignificanceOptions, CompanySponsorshipEditorViewModel.DefaultSignificanceOptions);
        CollectionAssert.AreEqual(new[] {10,8,7,7,7},
            new[]{Catalog.Merchandising.Count,Catalog.ProductionValues.Count,Catalog.LiveEventExperience.Count,Catalog.BroadcastQuality.Count,Catalog.Music.Count});
        Assert.AreEqual("Premium Licensing", Catalog.Label(Catalog.Music, 7));
    }

    [TestMethod]
    public void ActualScoresSchedulesAndNewEventTypeRemainValid()
    {
        CollectionAssert.AreEqual(Enumerable.Range(0, 101).ToArray(), Catalog.Rating.Select(o => o.Code!.Value).ToArray());
        CollectionAssert.AreEqual(Enumerable.Range(0, 101).ToArray(), Catalog.FanSuccess.Select(o => o.Code!.Value).ToArray());
        Assert.AreSame(Catalog.Rating, TrainingFacilityEditorViewModel.DefaultRatingTierOptions);
        Assert.AreSame(Catalog.FanSuccess, StartStorylineEditorViewModel.FanSuccessOptions);
        CollectionAssert.AreEqual(Enumerable.Range(2, 15).Select(i => i * 30).ToArray(), DatabaseClassificationCatalog.CompanyRecords.EventLength.Select(o => o.Code!.Value).ToArray());
        Assert.AreEqual("Average", Catalog.FanSuccessLabel(50));
        Assert.AreEqual("Exceptional", Catalog.FanSuccessLabel(90));
        var e = EventDefinitionRules.Create(1, "Joint event", 1);
        var joint = EventDefinitionRules.ChangeType(e, EventType.JointPromotion, 1);
        Assert.AreEqual(3, (int)joint.EventType);
        Assert.IsNull(joint.AssociatedTVShow);
    }

    [TestMethod]
    public void ApprovedOriginalMoraleCodesMatchGameplay()
    {
        Assert.AreSame(Catalog.IncidentSignificance, StartingMoraleEditorViewModel.SignificanceOptions);
        var values = Enum.GetValues<PWR.Gameplay.Incidents.IncidentSignificance>();
        CollectionAssert.AreEqual(Enumerable.Range(1, 7).ToArray(),
            Catalog.IncidentSignificance.Select(o => o.Code!.Value).ToArray());
        foreach (var value in values)
            Assert.IsTrue(Catalog.Label(Catalog.IncidentSignificance, (int)value).StartsWith(value.ToString() + " ("));
        Assert.AreEqual("Moderate (±5 pts / 30d)", Catalog.Label(Catalog.IncidentSignificance, 3));
        Assert.AreEqual("Phenomenal (±50 pts / 365d)", Catalog.Label(Catalog.IncidentSignificance, 7));
        Assert.IsNotNull(Catalog.InvalidSelection(("Incident Significance", Catalog.IncidentSignificance, 0)));
    }

    [TestMethod]
    public void ApprovedOriginalEditorOptionsRemainCompatible()
    {
        Assert.AreSame(Catalog.ContractAlignment, WorkerContractPresentation.AlignmentOptions);
        CollectionAssert.AreEqual(new[] {"Neutral", "Face", "Heel", "Tweener"},
            Catalog.ContractAlignment.Select(o => o.Label).ToArray());
        CollectionAssert.AreEqual(Enumerable.Range(0, 4).ToArray(), Catalog.ContractAlignment.Select(o => o.Code!.Value).ToArray());
        Assert.AreSame(Catalog.ExcursionEnds, ExcursionEditorViewModel.DefaultEndsOptions);
        CollectionAssert.AreEqual(Enumerable.Range(0,37).ToArray(), Catalog.ExcursionEnds.Select(o => o.Code!.Value).ToArray());
        Assert.AreEqual("Specific Date", Catalog.Label(Catalog.ExcursionEnds, 0));
        Assert.AreEqual("36 Months", Catalog.Label(Catalog.ExcursionEnds, 36));
        Assert.AreSame(Catalog.PodcastFrequency, PodcastEditorViewModel.DefaultReleaseFrequencyOptions);
        CollectionAssert.AreEqual(new[] {"Weekly", "Every Two Weeks", "Monthly", "Manual"},
            Catalog.PodcastFrequency.Select(o => o.Label).ToArray());
        CollectionAssert.AreEqual(new[] {2,3,4,5}, Catalog.PodcastFrequency.Select(o => o.Code!.Value).ToArray());
        Assert.AreSame(Catalog.StorylineStatus, StartStorylineEditorViewModel.StorylineStatusOptions);
        CheckEnum<PWR.Gameplay.Storylines.StorylineStatus>(Catalog.StorylineStatus);
        Assert.AreSame(Catalog.StorylineImportance, StartStorylineEditorViewModel.ImportanceOptions);
        CollectionAssert.AreEqual(new[] {"Minor", "Standard", "Major"}, Catalog.StorylineImportance.Select(o => o.Label).ToArray());
        CollectionAssert.AreEqual(new[] {1,2,3}, Catalog.StorylineImportance.Select(o => o.Code!.Value).ToArray());
    }

    [TestMethod]
    public void MasterCatalogueContainsAllFixedEditorDomains()
    {
        var all = Catalog.All;
        Assert.IsTrue(all.Count >= 200, "Master catalogue must include the editor domains, not just the previously reconciled subset.");
        Assert.AreSame(DatabaseClassificationCatalog.WorkerProfile.Gender, all["WorkerProfile.Gender"]);
        Assert.AreSame(DatabaseClassificationCatalog.WorkerProfile.BodyType, all["WorkerProfile.BodyType"]);
        Assert.AreSame(DatabaseClassificationCatalog.CompanyRecords.EventType, all["CompanyRecords.EventType"]);
        Assert.AreSame(DatabaseClassificationCatalog.CompanyGeneral.Location, all["CompanyGeneral.Location"]);
        Assert.AreSame(WorkerContractPresentation.MomentumOptions, all["Contract.MomentumOptions"]);
        Assert.AreSame(InjuryEditorViewModel.DefaultSeverityOptions, all["Injury.DefaultSeverityOptions"]);
        Assert.AreSame(StartingMoraleEditorViewModel.MoraleClassOptions, all["StartingMorale.MoraleClassOptions"]);
        Assert.AreSame(DatabaseClassificationCatalog.WorkerDevelopment.Skills, Catalog.WorkerDevelopment.Skills);
        Assert.AreSame(DatabaseClassificationCatalog.WorkerDevelopment.Business, Catalog.WorkerDevelopment.Business);
        Assert.AreSame(BroadcasterEditorViewModel.AllCoverageRegions, Catalog.Broadcaster.AllCoverageRegions);
        Assert.AreEqual(72, Catalog.Broadcaster.AllCoverageRegions.Count);
        Assert.AreEqual("Random", Catalog.Label(all["WorkerDevelopment.Potential.Primary Skills"], 0));
        Assert.AreEqual("In", Catalog.Label(all["AlterEgo.CompanyRestriction"], 1));
    }

    [TestMethod]
    public void OriginalEconomyAndIndustryCodesAreAvailableForDatabaseDetails()
    {
        var expected = new[] { "Random", "High and Rising", "High and Falling", "Average and Rising",
            "Average and Falling", "Low and Rising", "Low and Falling" };
        foreach (var key in new[] { "DatabaseDetails.Economy", "DatabaseDetails.WrestlingIndustry" })
        {
            var options = Catalog.All[key];
            CollectionAssert.AreEqual(Enumerable.Range(0, 7).ToArray(), options.Select(o => o.Code!.Value).ToArray());
            CollectionAssert.AreEqual(expected, options.Select(o => o.Label).ToArray());
        }
        Assert.AreEqual("Partial", Catalog.Label(Catalog.DatabaseDetails.RestrictedAreas, 1));
    }

    [TestMethod]
    public void InvalidStoredCodesAreNotClampedToAValidClassification()
    {
        Assert.IsNotNull(Catalog.InvalidSelection(("Chemistry", Catalog.ChemistryType, 0)));
        Assert.IsNotNull(Catalog.InvalidSelection(("Commentary", Catalog.CommentaryExperience, 25)));
        Assert.IsNotNull(Catalog.InvalidSelection(("Fan success", Catalog.FanSuccess, 101)));
        Assert.IsNull(Catalog.InvalidSelection(("Company opinion", Catalog.CompanyOpinion, 6)));
        Assert.AreEqual("Unknown code (25)", Catalog.Label(Catalog.CommentaryExperience, 25));
    }
}
