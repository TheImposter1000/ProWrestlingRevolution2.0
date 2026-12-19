using PWR.Gameplay.Broadcasting;
using PWR.Simulation;
using PWR.Validation;

namespace PWR.Gameplay.GameSettings;

// These three lookup IDs are explicitly approved. No invented probability multipliers.
public enum OccurrenceFrequency : byte { None=0,Low=1,Normal=2,High=3,Extreme=4 }
public enum RandomDeathFrequency : byte { None=0,Low=1,Normal=2,High=3 }
public enum RestrictedAreas : byte { None=0,Partial=1,Full=2 }
public enum ManagementLanding { News,CompanyOffice }
public enum GenerationSource { Regeneration,OrganicWorker,OrganicCompany,GeneratedGraduate,Celebrity,WorkforceBalance,PredefinedEntrant }
public enum BackdropFallback { Hidden,DefaultBackdrop,AssociatedLogo }

// Only the 26 editable tblGameInfo settings; never include runtime identifiers or dates.
public sealed record WorldGameSettings(string PictureFolder,
    bool NewWorkerHighlights=true,bool BoomBust=false,RestrictedAreas Restrictions=RestrictedAreas.Partial,
    bool StopForMail=true,bool ReturnToOffice=false,
    OccurrenceFrequency InjuryFrequency=OccurrenceFrequency.Normal,
    OccurrenceFrequency RandomEventFrequency=OccurrenceFrequency.Normal,
    RandomDeathFrequency DeathFrequency=RandomDeathFrequency.Normal,
    bool WorkerRegeneration=true,bool DirtyTricks=true,int TV_Rating_Unit=750000,int PPV_Rating_Unit=500000,
    bool OrganicWorkerGeneration=true,bool OrganicCompanyGeneration=true,bool Oversaturation=true,
    bool Graduation=true,bool CelebrityGeneration=true,bool AnnualBackup=true,
    bool AutoBalanceWorkforce=true,bool PictureRequirement=false,bool OrganicBiographies=true,
    bool CompanyRankingEffects=true,bool LoadingScreenProfiles=true,bool BackgroundLogos=true,bool DefaultBackdrop=true);
public sealed record PlayerSaveSettings(int PlayerUID,bool AutoSave=true);
public sealed record GameSettingsSelection(WorldGameSettings World,PlayerSaveSettings Player);
// Application configuration only, no previous player UID or save/runtime state in defaults.
public sealed record GameSettingsDefaults(WorldGameSettings World,bool AutoSave);
public sealed record BroadcastDisplayRatings(decimal TelevisionRating,decimal? PayPerViewRating);
// Logical source request, not a new persisted table/field. Source must deduplicate actual completed year transitions.
public sealed record CompletedBoundarySaveRequest(GameClock CompletedAM,bool AutoSave,int? AnnualBackupYear);

public static class GameSettingsRules
{
    // TODO(PWR-GS-01): Verify all physical fields, removed legacy meanings, migration and new defaults.
    // TODO(PWR-GS-02): Actual game settings screen, save/default config, picture compatibility and player ownership.
    // TODO(PWR-GS-03): Bind actual source injury/random event/random death/restrictions/industry/competition mechanics.
    // TODO(PWR-GS-04): Bind actual generation, picture eligibility, biographies and News entrant identity.
    // TODO(PWR-GS-05): Actual save/checkpoint/annual backup file transaction, dedup, recovery and errors.
    // TODO(PWR-GS-06): Actual UI navigation, loading profiles, backdrop asset fallback and audience presentation.
    public static WorldGameSettings Validate(WorldGameSettings settings)
    {
        if(settings is null||settings.PictureFolder is null||!Enum.IsDefined(settings.Restrictions)||
            !Enum.IsDefined(settings.InjuryFrequency)||!Enum.IsDefined(settings.RandomEventFrequency)||
            !Enum.IsDefined(settings.DeathFrequency)||settings.TV_Rating_Unit<=0||settings.PPV_Rating_Unit<=0)
            throw new ArgumentException("Invalid game settings.");
        return settings;
    }
    public static GameSettingsSelection Preserve(GameSettingsSelection selection)
    {
        Validate(selection.World);
        if(selection.Player.PlayerUID<=0)throw new ArgumentException("Actual player identity required.");
        return selection;
    }
    public static GameSettingsSelection SaveSettings(GameSettingsSelection current,GameSettingsSelection selected)
    {
        Preserve(current);Preserve(selected);
        if(current.Player.PlayerUID!=selected.Player.PlayerUID)throw new InvalidOperationException("Cannot change the save's player identity.");
        return selected;
    }
    public static GameSettingsDefaults SetAsDefault(GameSettingsSelection selected)
    {
        Preserve(selected);
        return new(selected.World,selected.Player.AutoSave);
    }
    // Caller supplies selected compatible picture collection for this new database and actual compatibility check.
    public static GameSettingsSelection NewGame(int actualPlayerUID,string selectedPictureFolder,
        GameSettingsDefaults? defaults=null,Func<string,bool>? compatiblePictureCollection=null)
    {
        if(selectedPictureFolder is null)throw new ArgumentNullException(nameof(selectedPictureFolder));
        var world=defaults is null?new WorldGameSettings(selectedPictureFolder):Validate(defaults.World);
        if(defaults is not null&&(compatiblePictureCollection is null||!compatiblePictureCollection(world.PictureFolder)))
            world=world with {PictureFolder=selectedPictureFolder};
        return Preserve(new(world,new(actualPlayerUID,defaults?.AutoSave??true)));
    }
    public static ManagementLanding Landing(bool returnToOffice)=>returnToOffice?ManagementLanding.CompanyOffice:ManagementLanding.News;
    public static bool InterruptForImportantMail(bool stopForMail,bool multiAdvance,bool newlyDeliveredImportant)=>
        stopForMail&&multiAdvance&&newlyDeliveredImportant;
    public static bool AllowsNewInjury(WorldGameSettings settings)=>Validate(settings).InjuryFrequency!=OccurrenceFrequency.None;
    public static bool AllowsRandomWorldEvent(WorldGameSettings settings)=>Validate(settings).RandomEventFrequency!=OccurrenceFrequency.None;
    public static bool AllowsRandomDeath(WorldGameSettings settings)=>Validate(settings).DeathFrequency!=RandomDeathFrequency.None;
    // These source-only gates do not apply to ordinary simulation, existing injuries, natural mortality or backstage incidents.
    public static bool AllowsGeneration(WorldGameSettings settings,GenerationSource source)
    {
        Validate(settings);
        return source switch
        {
            GenerationSource.Regeneration=>settings.WorkerRegeneration,
            GenerationSource.OrganicWorker=>settings.OrganicWorkerGeneration,
            GenerationSource.OrganicCompany=>settings.OrganicCompanyGeneration,
            GenerationSource.GeneratedGraduate=>settings.Graduation,
            GenerationSource.Celebrity=>settings.CelebrityGeneration,
            GenerationSource.WorkforceBalance=>settings.AutoBalanceWorkforce,
            GenerationSource.PredefinedEntrant=>true,
            _=>throw new ArgumentOutOfRangeException(nameof(source))
        };
    }
    // Actual generation eligibility and interactions between sources stay with the generation mechanic.
    public static bool PictureAllowsIntroduction(WorldGameSettings settings,bool subjectToRequirement,bool suitablePictureAvailable)=>
        !Validate(settings).PictureRequirement||!subjectToRequirement||suitablePictureAvailable;
    public static bool AllowsOrganicBiography(WorldGameSettings settings,bool organicallyGenerated,bool authoredByDatabaseMakerOrPlayer)=>
        Validate(settings).OrganicBiographies&&organicallyGenerated&&!authoredByDatabaseMakerOrPlayer;
    public static string ValidateGeneratedBiography(string text)
    {
        DescriptiveTextRules.Validate(text,nameof(text));return text;
    }
    // Source provides actual public introduction and durable existing highlight identity; no article or worker generation here.
    public static bool AllowsNewWorkerHighlight(WorldGameSettings settings,bool actualPublicEntry,bool alreadyReported)=>
        Validate(settings).NewWorkerHighlights&&actualPublicEntry&&!alreadyReported;
    public static decimal RankingEffect(WorldGameSettings settings,decimal approvedEffect)=>
        Validate(settings).CompanyRankingEffects?approvedEffect:0m;
    public static decimal OversaturationEffect(WorldGameSettings settings,decimal approvedEffect)=>
        Validate(settings).Oversaturation?approvedEffect:0m;
    public static BroadcastDisplayRatings DisplayRatings(WorldGameSettings settings,BroadcastAudience audience)
    {
        Validate(settings);
        if(audience.Viewers<0||audience.PayPerViewPurchases is <0)throw new ArgumentOutOfRangeException(nameof(audience));
        return new((decimal)audience.Viewers/settings.TV_Rating_Unit,
            audience.PayPerViewPurchases.HasValue?(decimal)audience.PayPerViewPurchases.Value/settings.PPV_Rating_Unit:null);
    }
    public static BackdropFallback MissingBackdrop(WorldGameSettings settings)=>
        !Validate(settings).BackgroundLogos?BackdropFallback.Hidden:settings.DefaultBackdrop?
            BackdropFallback.DefaultBackdrop:BackdropFallback.AssociatedLogo;
    public static CompletedBoundarySaveRequest CompletedBoundary(GameClock completedPM,GameClock nextAM,bool autoSave,bool annualBackup)
    {
        GameAdvancementRules.Validate(completedPM);GameAdvancementRules.Validate(nextAM);
        if(completedPM.Phase!=GamePhase.PM||nextAM!=new GameClock(completedPM.CurrentGameDate.AddDays(1),completedPM.GameStartDate,GamePhase.AM))
            throw new InvalidOperationException("Only an actual completed consecutive PM-to-AM boundary is eligible.");
        return new(nextAM,autoSave,annualBackup&&completedPM.CurrentGameDate.Year!=nextAM.CurrentGameDate.Year?
            nextAM.CurrentGameDate.Year:null);
    }
}
