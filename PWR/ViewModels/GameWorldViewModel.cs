using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

public sealed class GameWorldViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly Action _closeAction;
    private List<GameWorldAreaInfo> _areas = [];

    private GameWorldAreaInfo? _selectedArea;
    private GameWorldRegionInfo? _selectedRegion;
    private bool _isHelpOpen;
    private bool _isVenuesOpen;
    private bool _isIndySettingsOpen;
    private int _editMensIndyShows;
    private int _editWomensIndyShows;

    public GameWorldViewModel(string? databasePath, Action closeAction)
    {
        _databasePath = databasePath;
        _closeAction = closeAction;

        SelectAreaCommand = new ParameterRelayCommand<string>(SelectAreaByKey);
        ToggleHelpCommand = new ParameterRelayCommand<object>(_ => IsHelpOpen = !IsHelpOpen);
        ShowSpilloverCommand = new ParameterRelayCommand<object>(_ => ShowSpilloverDialog());
        OpenIndySettingsCommand = new ParameterRelayCommand<object>(_ => OpenIndySettings());
        CloseIndySettingsCommand = new ParameterRelayCommand<object>(_ => IsIndySettingsOpen = false);
        SaveIndySettingsCommand = new ParameterRelayCommand<object>(_ => SaveIndySettings());
        OpenVenuesCommand = new ParameterRelayCommand<object>(_ =>
        {
            if (SelectedArea is not null)
                IsVenuesOpen = true;
        });
        CloseVenuesCommand = new ParameterRelayCommand<object>(_ => IsVenuesOpen = false);
        CloseCommand = new ParameterRelayCommand<object>(_ => _closeAction());

        ReloadWorld("USA");
    }

    public IReadOnlyList<int> IndyShowOptions { get; } = [0, 1, 2, 3, 4, 5, 6];

    public ImageSource? BackgroundImage =>
        SkinAssets.GameWorldBackground(SelectedArea?.Key ?? "USA");

    public GameWorldAreaInfo? SelectedArea
    {
        get => _selectedArea;
        private set
        {
            if (Set(ref _selectedArea, value))
            {
                _selectedRegion = _selectedArea?.Regions.FirstOrDefault();
                RaiseAreaProperties();
                RaiseRegionProperties();
            }
        }
    }

    public IReadOnlyList<GameWorldRegionInfo> AreaRegions => SelectedArea?.Regions ?? [];

    public GameWorldRegionInfo? SelectedRegion
    {
        get => _selectedRegion;
        set
        {
            if (Set(ref _selectedRegion, value))
                RaiseRegionProperties();
        }
    }

    public bool IsHelpOpen
    {
        get => _isHelpOpen;
        set => Set(ref _isHelpOpen, value);
    }

    public bool IsVenuesOpen
    {
        get => _isVenuesOpen;
        set => Set(ref _isVenuesOpen, value);
    }

    public bool IsIndySettingsOpen
    {
        get => _isIndySettingsOpen;
        set => Set(ref _isIndySettingsOpen, value);
    }

    public int EditMensIndyShows
    {
        get => _editMensIndyShows;
        set => Set(ref _editMensIndyShows, value);
    }

    public int EditWomensIndyShows
    {
        get => _editWomensIndyShows;
        set => Set(ref _editWomensIndyShows, value);
    }

    public string HelpText =>
        "Click any of the 11 area flags at the top to inspect that wrestling market's Economy, Wrestling Industry, " +
        "active companies, eligible workers, and dojos. Choose a region from the dropdown to view local details, " +
        "key venues, and popularity spillover.";

    // Area Info
    public string AreaLeadParagraph => SelectedArea?.LeadParagraph ?? string.Empty;
    public string AreaSecondParagraph => SelectedArea?.SecondParagraph ?? string.Empty;
    public string RegionDropdownLabel => SelectedArea?.RegionDropdownLabel ?? "Regions";

    // Economy & Wrestling Industry
    public string EconomyGradeText => GradeLabel(SelectedArea?.EconomyLevel ?? 65);
    public Brush EconomyGradeBrush => GradeBrush(SelectedArea?.EconomyLevel ?? 65);
    public string EconomyTrendText => (SelectedArea?.EconomyRising ?? true) ? "Rising" : "Falling";

    public string IndustryGradeText => GradeLabel(SelectedArea?.IndustryLevel ?? 65);
    public Brush IndustryGradeBrush => GradeBrush(SelectedArea?.IndustryLevel ?? 65);
    public string IndustryTrendText => (SelectedArea?.IndustryRising ?? true) ? "Rising" : "Falling";

    // Lower-left Area Stats
    public string AreaStatusText => (SelectedArea?.IsActive ?? true) ? "Active game area" : "Inactive game area";
    public Brush AreaStatusBrush => (SelectedArea?.IsActive ?? true)
        ? FrozenBrush(0xE8, 0xB9, 0x4B)
        : FrozenBrush(0xE0, 0x52, 0x52);

    public string RegionCountText => SelectedArea is null ? string.Empty : $"Contains {SelectedArea.Regions.Count} regions";
    public string ActiveCompaniesText => SelectedArea is null ? string.Empty : $"{SelectedArea.ActiveCompanyCount:N0} active companies";
    public string EligibleWorkersText => SelectedArea is null ? string.Empty : $"{SelectedArea.EligibleWorkersCount:N0} eligible workers";
    public string EligibleMenText => SelectedArea is null ? string.Empty : $"{SelectedArea.EligibleMenCount:N0} eligible men's division workers";
    public string EligibleWomenText => SelectedArea is null ? string.Empty : $"{SelectedArea.EligibleWomenCount:N0} eligible women's division workers";
    public string ActiveDojosText => SelectedArea is null ? string.Empty : $"{SelectedArea.ActiveDojosCount:N0} active dojos";

    // Right Region Details
    public string RegionDescriptionText => SelectedRegion?.Description ?? string.Empty;
    public string RegionHomeCompaniesText => SelectedRegion?.HomeCompaniesLine ?? string.Empty;
    public string RegionKeyLocalesText => SelectedRegion is null ? string.Empty : $"Key locales: {SelectedRegion.KeyLocales}";
    public string RegionKeyVenuesText => SelectedRegion?.KeyVenuesLine ?? string.Empty;
    public string RegionFanBaseText => SelectedRegion is null ? string.Empty : $"Potential fan base: {SelectedRegion.FanBaseText}";
    public string RegionSpilloverText => SelectedRegion?.SpilloverSummaryLine ?? string.Empty;
    public string RegionLanguagesText => SelectedRegion is null ? string.Empty : $"Languages: {SelectedRegion.Languages}";

    // Venues Modal
    public string VenuesModalTitle => SelectedRegion is null
        ? "VENUES & LOCATIONS"
        : $"VENUES & LOCATIONS — {SelectedRegion.Name.ToUpperInvariant()}";

    public IReadOnlyList<GameWorldVenueRecord> CurrentRegionVenues => SelectedRegion?.Venues ?? [];
    public bool HasCurrentRegionVenues => CurrentRegionVenues.Count > 0;
    public bool HasNoCurrentRegionVenues => !HasCurrentRegionVenues;

    // Indy Settings Modal
    public string IndyModalTitle => SelectedArea is null
        ? "INDEPENDENT SHOWS SETTINGS"
        : $"INDEPENDENT SHOWS — {SelectedArea.Name.ToUpperInvariant()}";

    public ICommand SelectAreaCommand { get; }
    public ICommand ToggleHelpCommand { get; }
    public ICommand ShowSpilloverCommand { get; }
    public ICommand OpenIndySettingsCommand { get; }
    public ICommand CloseIndySettingsCommand { get; }
    public ICommand SaveIndySettingsCommand { get; }
    public ICommand OpenVenuesCommand { get; }
    public ICommand CloseVenuesCommand { get; }
    public ICommand CloseCommand { get; }

    private void ReloadWorld(string selectAreaKey, int? selectRegionCode = null)
    {
        _areas = GameWorldService.LoadGameWorld(_databasePath).ToList();
        var area = _areas.FirstOrDefault(a => a.Key.Equals(selectAreaKey, StringComparison.OrdinalIgnoreCase))
            ?? _areas.FirstOrDefault();

        _selectedArea = area;
        _selectedRegion = selectRegionCode.HasValue
            ? area?.Regions.FirstOrDefault(r => r.Code == selectRegionCode.Value) ?? area?.Regions.FirstOrDefault()
            : area?.Regions.FirstOrDefault();

        RaiseAreaProperties();
        RaiseRegionProperties();
    }

    private void SelectAreaByKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return;

        var found = _areas.FirstOrDefault(a => a.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (found is not null)
        {
            IsVenuesOpen = false;
            IsIndySettingsOpen = false;
            SelectedArea = found;
        }
    }

    private void ShowSpilloverDialog()
    {
        if (SelectedRegion is null)
            return;

        string body = SelectedRegion.SpilloverLinks.Count == 0
            ? $"{SelectedRegion.Name} does not currently spill popularity into any neighboring regions."
            : string.Join(Environment.NewLine, SelectedRegion.SpilloverLinks
                .OrderByDescending(x => x.Percent)
                .Select(x => $"• {x.Destination}: {x.Percent}% minimum spillover"));

        PwrMessageBox.ShowMessage(body, $"{SelectedRegion.Name} — Popularity Spillover");
    }

    private void OpenIndySettings()
    {
        if (SelectedArea is null)
            return;

        EditMensIndyShows = SelectedArea.MensIndyShows;
        EditWomensIndyShows = SelectedArea.WomensIndyShows;
        IsIndySettingsOpen = true;
    }

    private void SaveIndySettings()
    {
        if (SelectedArea is null)
            return;

        string areaKey = SelectedArea.Key;
        int? regionCode = SelectedRegion?.Code;

        bool saved = GameWorldService.TrySaveIndyShowSettings(
            _databasePath,
            areaKey,
            EditMensIndyShows,
            EditWomensIndyShows,
            out string message);

        IsIndySettingsOpen = false;
        PwrMessageBox.ShowMessage(message, "Independent Shows Settings");

        if (saved)
            ReloadWorld(areaKey, regionCode);
    }

    private void RaiseAreaProperties()
    {
        OnPropertyChanged(nameof(SelectedArea));
        OnPropertyChanged(nameof(BackgroundImage));
        OnPropertyChanged(nameof(AreaRegions));
        OnPropertyChanged(nameof(AreaLeadParagraph));
        OnPropertyChanged(nameof(AreaSecondParagraph));
        OnPropertyChanged(nameof(RegionDropdownLabel));
        OnPropertyChanged(nameof(EconomyGradeText));
        OnPropertyChanged(nameof(EconomyGradeBrush));
        OnPropertyChanged(nameof(EconomyTrendText));
        OnPropertyChanged(nameof(IndustryGradeText));
        OnPropertyChanged(nameof(IndustryGradeBrush));
        OnPropertyChanged(nameof(IndustryTrendText));
        OnPropertyChanged(nameof(AreaStatusText));
        OnPropertyChanged(nameof(AreaStatusBrush));
        OnPropertyChanged(nameof(RegionCountText));
        OnPropertyChanged(nameof(ActiveCompaniesText));
        OnPropertyChanged(nameof(EligibleWorkersText));
        OnPropertyChanged(nameof(EligibleMenText));
        OnPropertyChanged(nameof(EligibleWomenText));
        OnPropertyChanged(nameof(ActiveDojosText));
        OnPropertyChanged(nameof(IndyModalTitle));
    }

    private void RaiseRegionProperties()
    {
        OnPropertyChanged(nameof(SelectedRegion));
        OnPropertyChanged(nameof(RegionDescriptionText));
        OnPropertyChanged(nameof(RegionHomeCompaniesText));
        OnPropertyChanged(nameof(RegionKeyLocalesText));
        OnPropertyChanged(nameof(RegionKeyVenuesText));
        OnPropertyChanged(nameof(RegionFanBaseText));
        OnPropertyChanged(nameof(RegionSpilloverText));
        OnPropertyChanged(nameof(RegionLanguagesText));
        OnPropertyChanged(nameof(VenuesModalTitle));
        OnPropertyChanged(nameof(CurrentRegionVenues));
        OnPropertyChanged(nameof(HasCurrentRegionVenues));
        OnPropertyChanged(nameof(HasNoCurrentRegionVenues));
    }

    private static string GradeLabel(int level) => level switch
    {
        >= 90 => "Booming",
        >= 75 => "Very Strong",
        >= 60 => "Strong",
        >= 45 => "Normal",
        >= 30 => "Weak",
        >= 15 => "Very Weak",
        _ => "Crisis"
    };

    private static Brush GradeBrush(int level)
    {
        if (level >= 75) return FrozenBrush(0x52, 0xC4, 0xEB); // Cyan / Light Blue
        if (level >= 60) return FrozenBrush(0x6D, 0xD4, 0x7E); // Green
        if (level >= 45) return FrozenBrush(0xE8, 0xB9, 0x4B); // Gold
        if (level >= 30) return FrozenBrush(0xE5, 0x8A, 0x45); // Orange
        return FrozenBrush(0xE0, 0x52, 0x52);                   // Red
    }

    private static SolidColorBrush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}