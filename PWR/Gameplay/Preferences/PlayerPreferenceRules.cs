using PWR.Gameplay.Morale;
using PWR.Gameplay.Momentum;
using PWR.Gameplay.Backstage;

namespace PWR.Gameplay.Preferences;

// Logical catalogue only, not persisted numeric codes. Names match approved tblPlayerInfo fields.
public enum PlayerPreference { Morale,Momentum,BackstageAtmosphere,GimmickEffects,ChemistryEffects,WorkerRelationshipEffects,StorylineHeatEffects,CrowdManagement,CrowdBurnout,OverusePenalties,RepetitiveBookingPenalties,AdvanceBookingBonuses,AdvanceBookingPenalties,MatchRatioRequirements,MatchAimRequirements,StorylineRequirements,ProductionQualityPenalties,WorkerFatigueEffects,RingRustEffects,CreativeEnergyRequirements,Colours,DirtSheet,ProducerTips,OveruseWarnings,AdvanceBookingReminder }
public sealed record PresentationPreferences(bool Colours,bool DirtSheet,bool ProducerTips,bool OveruseWarnings,bool AdvanceBookingReminder);
public sealed record PreferenceSettings(PresentationPreferences Presentation,
    bool Morale=true,
    bool Momentum=true,
    bool BackstageAtmosphere=true,
    bool GimmickEffects=true,
    bool ChemistryEffects=true,
    bool WorkerRelationshipEffects=true,
    bool StorylineHeatEffects=true,
    bool CrowdManagement=true,
    bool CrowdBurnout=true,
    bool OverusePenalties=true,
    bool RepetitiveBookingPenalties=true,
    bool AdvanceBookingBonuses=true,
    bool AdvanceBookingPenalties=true,
    bool MatchRatioRequirements=true,
    bool MatchAimRequirements=true,
    bool StorylineRequirements=true,
    bool ProductionQualityPenalties=true,
    bool WorkerFatigueEffects=true,
    bool RingRustEffects=true,
    bool CreativeEnergyRequirements=true);
public sealed record PlayerPreferenceState(int PlayerUID,PreferenceSettings Settings);
public sealed record PlayerPreferenceContext(int PlayerUID,int ManagedCompanyUID,PreferenceSettings Settings);
public sealed record PreferenceDefaults(PreferenceSettings Settings);

public static class PlayerPreferenceRules
{
    // TODO(PWR-PF-01): Verify physical tblPlayerInfo fields, legacy renames and global Chemistry mapping.
    // TODO(PWR-PF-02): Bind actual player/control context and settings lifecycle; no global suppression.
    // TODO(PWR-PF-03): Verify initial presentation defaults and existing app-level defaults persistence.
    public static IReadOnlyList<PlayerPreference> Gameplay {get;}=Array.AsReadOnly(new[]{
        PlayerPreference.Morale,
        PlayerPreference.Momentum,
        PlayerPreference.BackstageAtmosphere,
        PlayerPreference.GimmickEffects,
        PlayerPreference.ChemistryEffects,
        PlayerPreference.WorkerRelationshipEffects,
        PlayerPreference.StorylineHeatEffects,
        PlayerPreference.CrowdManagement,
        PlayerPreference.CrowdBurnout,
        PlayerPreference.OverusePenalties,
        PlayerPreference.RepetitiveBookingPenalties,
        PlayerPreference.AdvanceBookingBonuses,
        PlayerPreference.AdvanceBookingPenalties,
        PlayerPreference.MatchRatioRequirements,
        PlayerPreference.MatchAimRequirements,
        PlayerPreference.StorylineRequirements,
        PlayerPreference.ProductionQualityPenalties,
        PlayerPreference.WorkerFatigueEffects,
        PlayerPreference.RingRustEffects,
        PlayerPreference.CreativeEnergyRequirements});
    public static IReadOnlyList<PlayerPreference> Presentation {get;}=Array.AsReadOnly(new[]{
        PlayerPreference.Colours,
        PlayerPreference.DirtSheet,
        PlayerPreference.ProducerTips,
        PlayerPreference.OveruseWarnings,
        PlayerPreference.AdvanceBookingReminder});
    public static PreferenceSettings NewGame(PresentationPreferences verifiedPresentation,PreferenceDefaults? savedDefaults=null)=>
        savedDefaults?.Settings??new(verifiedPresentation);
    public static PlayerPreferenceState Preserve(PlayerPreferenceState state)
    {
        if(state.PlayerUID<=0||state.Settings is null||state.Settings.Presentation is null)
            throw new ArgumentException("Use actual saved player preferences.");
        return state;
    }
    // Deliberately separate actions; neither modifies any other save or default record.
    public static PlayerPreferenceState SavePreferences(PlayerPreferenceState current,PreferenceSettings selected)=>
        Preserve(current with {Settings=selected});
    public static PreferenceDefaults UseAsDefaultSettings(PreferenceSettings selected)=>
        selected is null||selected.Presentation is null?throw new ArgumentException("Use valid preference selections."):new(selected);
    public static PlayerPreferenceContext ForManagement(PlayerPreferenceState state,int actualManagedCompanyUID)
    {
        Preserve(state);
        if(actualManagedCompanyUID<=0)throw new ArgumentOutOfRangeException(nameof(actualManagedCompanyUID));
        return new(state.PlayerUID,actualManagedCompanyUID,state.Settings);
    }
    public static bool Selected(PreferenceSettings settings,PlayerPreference preference)=>preference switch
    {
        PlayerPreference.Morale=>settings.Morale,
        PlayerPreference.Momentum=>settings.Momentum,
        PlayerPreference.BackstageAtmosphere=>settings.BackstageAtmosphere,
        PlayerPreference.GimmickEffects=>settings.GimmickEffects,
        PlayerPreference.ChemistryEffects=>settings.ChemistryEffects,
        PlayerPreference.WorkerRelationshipEffects=>settings.WorkerRelationshipEffects,
        PlayerPreference.StorylineHeatEffects=>settings.StorylineHeatEffects,
        PlayerPreference.CrowdManagement=>settings.CrowdManagement,
        PlayerPreference.CrowdBurnout=>settings.CrowdBurnout,
        PlayerPreference.OverusePenalties=>settings.OverusePenalties,
        PlayerPreference.RepetitiveBookingPenalties=>settings.RepetitiveBookingPenalties,
        PlayerPreference.AdvanceBookingBonuses=>settings.AdvanceBookingBonuses,
        PlayerPreference.AdvanceBookingPenalties=>settings.AdvanceBookingPenalties,
        PlayerPreference.MatchRatioRequirements=>settings.MatchRatioRequirements,
        PlayerPreference.MatchAimRequirements=>settings.MatchAimRequirements,
        PlayerPreference.StorylineRequirements=>settings.StorylineRequirements,
        PlayerPreference.ProductionQualityPenalties=>settings.ProductionQualityPenalties,
        PlayerPreference.WorkerFatigueEffects=>settings.WorkerFatigueEffects,
        PlayerPreference.RingRustEffects=>settings.RingRustEffects,
        PlayerPreference.CreativeEnergyRequirements=>settings.CreativeEnergyRequirements,
        PlayerPreference.Colours=>settings.Presentation.Colours,
        PlayerPreference.DirtSheet=>settings.Presentation.DirtSheet,
        PlayerPreference.ProducerTips=>settings.Presentation.ProducerTips,
        PlayerPreference.OveruseWarnings=>settings.Presentation.OveruseWarnings,
        PlayerPreference.AdvanceBookingReminder=>settings.Presentation.AdvanceBookingReminder,
        _=>throw new ArgumentOutOfRangeException(nameof(preference))
    };
    public static bool Enabled(PlayerPreferenceContext? context,int companyUID,PlayerPreference preference,bool legacyEnabled=true)
    {
        if(companyUID<=0||!Gameplay.Contains(preference))throw new ArgumentException("Use a company-scoped gameplay preference.");
        if(context is null)return legacyEnabled; // existing explicit source parameters before operational binding
        if(context.PlayerUID<=0||context.ManagedCompanyUID<=0)throw new ArgumentException("Invalid actual player scope.");
        return context.ManagedCompanyUID!=companyUID||Selected(context.Settings,preference);
    }
    public static bool Visible(PlayerPreferenceState state,PlayerPreference preference)
    {
        Preserve(state);
        if(!Presentation.Contains(preference))throw new ArgumentException("Use a presentation preference.");
        return Selected(state.Settings,preference);
    }
    public static decimal Effect(PlayerPreferenceContext? context,int companyUID,PlayerPreference preference,decimal calculated)=>
        Enabled(context,companyUID,preference)?calculated:0m;
    public static decimal EffectiveMorale(PlayerPreferenceContext? context,int companyUID,decimal current)=>
        Enabled(context,companyUID,PlayerPreference.Morale)?current:55m;
    public static decimal EffectiveStorylineHeat(PlayerPreferenceContext? context,int companyUID,decimal current)=>
        Enabled(context,companyUID,PlayerPreference.StorylineHeatEffects)?current:50m;
    public static decimal EffectiveCrowdHeat(PlayerPreferenceContext? context,int companyUID,decimal current)=>
        Enabled(context,companyUID,PlayerPreference.CrowdManagement)?current:50m;
    public static decimal MomentumPopularityFactor(PlayerPreferenceContext? context,int companyUID,decimal calculated)=>
        Enabled(context,companyUID,PlayerPreference.Momentum)?calculated:1m;
    // Preserve all real ledger/snapshot values. Only gate effective reads.
    public static MoraleSnapshot? Morale(PlayerPreferenceContext? context,int companyUID,MoraleSnapshot? snapshot)
    {
        if(snapshot is not null&&snapshot.CompanyUID!=companyUID)throw new ArgumentException("Morale snapshot company mismatch.");
        if(context is null)return snapshot;
        bool enabled=Enabled(context,companyUID,PlayerPreference.Morale);
        if(snapshot is null&&!enabled)throw new InvalidOperationException("Supply the authoritative company Morale snapshot for scoped disabled evaluation.");
        return snapshot is null?null:snapshot with {Enabled=enabled};
    }
    public static MomentumSnapshot? Momentum(PlayerPreferenceContext? context,int companyUID,MomentumSnapshot? snapshot)
    {
        if(snapshot is not null&&snapshot.CompanyUID!=companyUID)throw new ArgumentException("Momentum snapshot company mismatch.");
        return context is null||snapshot is null?snapshot:snapshot with {Enabled=Enabled(context,companyUID,PlayerPreference.Momentum)};
    }
    public static AtmosphereIncidentModifiers Atmosphere(PlayerPreferenceContext? context,int companyUID,AtmosphereIncidentModifiers actual)=>
        Enabled(context,companyUID,PlayerPreference.BackstageAtmosphere)?actual:new(0m,0m);
}
