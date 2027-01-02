using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

public sealed class AlliancesViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly string? _pictureFolder;
    private readonly Action _closeAction;
    private readonly List<AllianceItem> _allAlliances = [];

    private string _searchText = string.Empty;
    private string _selectedStatusFilter = "All Alliances";
    private bool _isFilterOpen;
    private bool _isHelpOpen;
    private bool _isEligibilityOpen;
    private bool _showFormerMembers;
    private AllianceItem? _selectedAlliance;

    public AlliancesViewModel(string? databasePath, int companyUid, string? pictureFolder, Action closeAction)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;
        _closeAction = closeAction;

        SearchCommand = new ParameterRelayCommand<object>(_ => ApplyFilter());
        ClearFilterCommand = new ParameterRelayCommand<object>(_ => ClearFilters());
        ToggleFilterCommand = new ParameterRelayCommand<object>(_ => IsFilterOpen = !IsFilterOpen);
        ToggleHelpCommand = new ParameterRelayCommand<object>(_ => IsHelpOpen = !IsHelpOpen);
        ToggleEligibilityCommand = new ParameterRelayCommand<object>(_ =>
        {
            if (SelectedAlliance is not null)
                IsEligibilityOpen = !IsEligibilityOpen;
        });
        CloseEligibilityCommand = new ParameterRelayCommand<object>(_ => IsEligibilityOpen = false);
        ToggleMembersModeCommand = new ParameterRelayCommand<object>(_ => ShowFormerMembers = !ShowFormerMembers);
        TitlesCommand = new ParameterRelayCommand<object>(_ => ShowAllianceTitles());
        ApplyForMembershipCommand = new ParameterRelayCommand<object>(_ => ApplyForMembership());
        CloseCommand = new ParameterRelayCommand<object>(_ => _closeAction());

        ReloadAlliances();
    }

    public ImageSource? BackgroundImage => SkinAssets.AlliancesBackground;
    public ImageSource? EligibilityBackgroundImage => SkinAssets.AllianceEligibilityBackground;

    public ObservableCollection<AllianceItem> FilteredAlliances { get; } = [];

    public IReadOnlyList<string> StatusFilterOptions { get; } =
    [
        "All Alliances",
        "Active Only",
        "Closed Only"
    ];

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value ?? string.Empty))
                ApplyFilter();
        }
    }

    public string SelectedStatusFilter
    {
        get => _selectedStatusFilter;
        set
        {
            if (Set(ref _selectedStatusFilter, value ?? "All Alliances"))
                ApplyFilter();
        }
    }

    public bool IsFilterOpen
    {
        get => _isFilterOpen;
        set => Set(ref _isFilterOpen, value);
    }

    public bool IsHelpOpen
    {
        get => _isHelpOpen;
        set => Set(ref _isHelpOpen, value);
    }

    public bool IsEligibilityOpen
    {
        get => _isEligibilityOpen;
        set => Set(ref _isEligibilityOpen, value);
    }

    public bool ShowFormerMembers
    {
        get => _showFormerMembers;
        set
        {
            if (Set(ref _showFormerMembers, value))
            {
                OnPropertyChanged(nameof(MembersHeaderText));
                OnPropertyChanged(nameof(DisplayedMembers));
                OnPropertyChanged(nameof(HasDisplayedMembers));
                OnPropertyChanged(nameof(HasNoDisplayedMembers));
                OnPropertyChanged(nameof(MembersEmptyText));
            }
        }
    }

    public string HelpText =>
        "Browse wrestling alliances across the world, inspect their membership rules and member companies, " +
        "open Eligibility Criteria to see which companies qualify, or apply for membership with your current promotion.";

    public AllianceItem? SelectedAlliance
    {
        get => _selectedAlliance;
        set
        {
            if (Set(ref _selectedAlliance, value))
            {
                IsEligibilityOpen = false;
                RaiseSelectedAllianceProperties();
            }
        }
    }

    public bool HasSelectedAlliance => SelectedAlliance is not null;
    public bool HasNoAlliances => FilteredAlliances.Count == 0;

    public ImageSource? SelectedLogo => SelectedAlliance?.Logo ?? SkinAssets.NoLogo ?? SkinAssets.NoBackdrop;
    public string HeadlineText => SelectedAlliance?.HeadlineText ?? string.Empty;
    public string ProfileText => string.IsNullOrWhiteSpace(SelectedAlliance?.Profile)
        ? "No profile description recorded for this alliance."
        : SelectedAlliance!.Profile;

    public string ActiveDateRangeText => SelectedAlliance?.ActiveDateRangeText ?? string.Empty;
    public string MemberCountText => SelectedAlliance?.MemberCountText ?? string.Empty;

    public string RulesCardHeaderText => SelectedAlliance is null
        ? "Members..."
        : $"Members of {SelectedAlliance.Name}...";

    public IReadOnlyList<string> AllianceRulesList => SelectedAlliance?.RulesLines ?? [];

    public string MembersHeaderText => ShowFormerMembers ? "Former members" : "Current members";

    public IReadOnlyList<AllianceMemberRecord> DisplayedMembers
    {
        get
        {
            if (SelectedAlliance is null)
                return [];

            return ShowFormerMembers
                ? SelectedAlliance.FormerMembers
                : SelectedAlliance.CurrentMembers;
        }
    }

    public bool HasDisplayedMembers => DisplayedMembers.Count > 0;
    public bool HasNoDisplayedMembers => !HasDisplayedMembers;

    public string MembersEmptyText => ShowFormerMembers
        ? "No former members recorded."
        : "No current members recorded.";

    public bool IsPlayerCurrentMember => SelectedAlliance is not null &&
        _companyUid > 0 &&
        SelectedAlliance.CurrentMembers.Any(m => m.CompanyUid == _companyUid);

    public string ApplyButtonText => IsPlayerCurrentMember ? "Current Member" : "Apply For Membership";

    public IReadOnlyList<string> EligibleBases =>
        SelectedAlliance is { EligibleBases.Count: > 0 } ? SelectedAlliance.EligibleBases : ["Any Base"];

    public IReadOnlyList<string> EligibleSizes =>
        SelectedAlliance is { EligibleSizes.Count: > 0 } ? SelectedAlliance.EligibleSizes : ["Any Size"];

    public IReadOnlyList<string> EligibleProducts =>
        SelectedAlliance is { EligibleProducts.Count: > 0 } ? SelectedAlliance.EligibleProducts : ["Any Product"];

    public IReadOnlyList<string> EligibleGenders =>
        SelectedAlliance is { EligibleGenders.Count: > 0 } ? SelectedAlliance.EligibleGenders : ["Any Division"];

    public ICommand SearchCommand { get; }
    public ICommand ClearFilterCommand { get; }
    public ICommand ToggleFilterCommand { get; }
    public ICommand ToggleHelpCommand { get; }
    public ICommand ToggleEligibilityCommand { get; }
    public ICommand CloseEligibilityCommand { get; }
    public ICommand ToggleMembersModeCommand { get; }
    public ICommand TitlesCommand { get; }
    public ICommand ApplyForMembershipCommand { get; }
    public ICommand CloseCommand { get; }

    private void ReloadAlliances(int? preserveUid = null)
    {
        _allAlliances.Clear();
        _allAlliances.AddRange(AlliancesService.LoadAlliances(_databasePath, _pictureFolder));
        ApplyFilter(preserveUid);
    }

    private void ApplyFilter(int? preserveUid = null)
    {
        int? targetUid = preserveUid ?? SelectedAlliance?.Uid;
        string term = SearchText.Trim();

        IEnumerable<AllianceItem> query = _allAlliances;

        if (!string.IsNullOrWhiteSpace(term))
        {
            query = query.Where(a =>
                a.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                a.Members.Any(m => m.CompanyName.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        if (SelectedStatusFilter == "Active Only")
            query = query.Where(a => a.Active);
        else if (SelectedStatusFilter == "Closed Only")
            query = query.Where(a => !a.Active);

        FilteredAlliances.Clear();
        foreach (var item in query)
            FilteredAlliances.Add(item);

        SelectedAlliance = targetUid.HasValue
            ? FilteredAlliances.FirstOrDefault(a => a.Uid == targetUid.Value) ?? FilteredAlliances.FirstOrDefault()
            : FilteredAlliances.FirstOrDefault();

        OnPropertyChanged(nameof(HasNoAlliances));
    }

    private void ClearFilters()
    {
        _searchText = string.Empty;
        _selectedStatusFilter = "All Alliances";
        OnPropertyChanged(nameof(SearchText));
        OnPropertyChanged(nameof(SelectedStatusFilter));
        ApplyFilter();
    }

    private void ShowAllianceTitles()
    {
        if (SelectedAlliance is null)
            return;

        if (SelectedAlliance.Titles.Count == 0)
        {
            PwrMessageBox.ShowMessage($"{SelectedAlliance.Name} does not currently have any alliance titles.", $"{SelectedAlliance.Name} — Titles");
            return;
        }

        string lines = string.Join(Environment.NewLine, SelectedAlliance.Titles.Select(t =>
            string.IsNullOrWhiteSpace(t.HolderName) ? $"• {t.Name}" : $"• {t.Name} ({t.HolderName})"));

        PwrMessageBox.ShowMessage(lines, $"{SelectedAlliance.Name} — Titles");
    }

    private void ApplyForMembership()
    {
        if (SelectedAlliance is null)
            return;

        if (_companyUid <= 0)
        {
            PwrMessageBox.ShowMessage("You must be controlling a company to apply for alliance membership.", "Alliances");
            return;
        }

        if (IsPlayerCurrentMember)
        {
            PwrMessageBox.ShowMessage($"Your company is already a current member of {SelectedAlliance.Name}.", "Alliances");
            return;
        }

        if (!SelectedAlliance.Active)
        {
            PwrMessageBox.ShowMessage($"{SelectedAlliance.Name} is closed and no longer accepting members.", "Alliances");
            return;
        }

        if (SelectedAlliance.MaxMembers > 0 && SelectedAlliance.CurrentMembers.Count >= SelectedAlliance.MaxMembers)
        {
            PwrMessageBox.ShowMessage($"{SelectedAlliance.Name} is already at its maximum capacity of {SelectedAlliance.MaxMembers} members.", "Alliances");
            return;
        }

        int allianceUid = SelectedAlliance.Uid;
        bool joined = AlliancesService.TryJoinAlliance(_databasePath, allianceUid, _companyUid, SelectedAlliance.Name, out string message);
        PwrMessageBox.ShowMessage(message, "Alliances");

        if (joined)
            ReloadAlliances(allianceUid);
    }

    private void RaiseSelectedAllianceProperties()
    {
        OnPropertyChanged(nameof(HasSelectedAlliance));
        OnPropertyChanged(nameof(SelectedLogo));
        OnPropertyChanged(nameof(HeadlineText));
        OnPropertyChanged(nameof(ProfileText));
        OnPropertyChanged(nameof(ActiveDateRangeText));
        OnPropertyChanged(nameof(MemberCountText));
        OnPropertyChanged(nameof(RulesCardHeaderText));
        OnPropertyChanged(nameof(AllianceRulesList));
        OnPropertyChanged(nameof(DisplayedMembers));
        OnPropertyChanged(nameof(HasDisplayedMembers));
        OnPropertyChanged(nameof(HasNoDisplayedMembers));
        OnPropertyChanged(nameof(MembersEmptyText));
        OnPropertyChanged(nameof(IsPlayerCurrentMember));
        OnPropertyChanged(nameof(ApplyButtonText));
        OnPropertyChanged(nameof(EligibleBases));
        OnPropertyChanged(nameof(EligibleSizes));
        OnPropertyChanged(nameof(EligibleProducts));
        OnPropertyChanged(nameof(EligibleGenders));
    }
}