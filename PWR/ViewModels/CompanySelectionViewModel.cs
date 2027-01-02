using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

public enum StartingCompanyRole { Unemployed, Owner, Booker }

/// <summary>Confirmed starting company role choice for the new game session.</summary>
public sealed record StartingCompanyChoice(int? CompanyUid, StartingCompanyRole Role);

public class CompanySelectionViewModel : ViewModelBase
{
    private const int RosterPageSize = 18;
    private readonly IReadOnlyList<CompanySelectionData> _allCompanies;
    private readonly string _avatarPassword;
    private readonly Action<CompanySelectionViewModel>? _onChoice;
    private IReadOnlyList<CompanySelectionData> _companies = [];
    private CompanySelectionData? _selectedCompany;
    private string _filterText = "";
    private bool _orderBySize;
    private int _rosterPage;
    private StartingCompanyChoice? _pendingChoice;

    public NewGameSession Session { get; }
    public AvatarWorkerData Avatar { get; }
    public ImageSource? BackgroundImage => SkinAssets.NewGameCompanyBackground;
    public IReadOnlyList<CompanySelectionData> Companies { get => _companies; private set => Set(ref _companies, value); }
    public CompanySelectionData? SelectedCompany
    {
        get => _selectedCompany;
        set
        {
            if (!Set(ref _selectedCompany, value)) return;
            _rosterPage = 0;
            OnPropertyChanged(nameof(HasCompany));
            NotifyRoster();
        }
    }
    public bool HasCompany => SelectedCompany is not null;
    public bool CanPreviousRosterPage => _rosterPage > 0;
    public bool CanNextRosterPage => SelectedCompany is not null &&
        (_rosterPage + 1) * RosterPageSize < SelectedCompany.Roster.Count;
    public IReadOnlyList<string> RosterPage => SelectedCompany?.Roster
        .Skip(_rosterPage * RosterPageSize).Take(RosterPageSize).ToArray() ?? [];
    public string CountText => Companies.Count == _allCompanies.Count
        ? $"Showing {_allCompanies.Count:N0} active companies"
        : $"Showing {Companies.Count:N0} of {_allCompanies.Count:N0} active companies";
    public string OrderText => _orderBySize ? "Ordered: Size" : "Ordered: Name";
    public string FilterText
    {
        get => _filterText;
        set { if (Set(ref _filterText, value ?? "")) ApplyFilter(); }
    }
    public StartingCompanyChoice? PendingChoice
    {
        get => _pendingChoice;
        private set => Set(ref _pendingChoice, value);
    }
    public ICommand SearchCommand { get; }
    public ICommand OrderCommand { get; }
    public ICommand PreviousRosterCommand { get; }
    public ICommand NextRosterCommand { get; }
    public ICommand TourCompanyCommand { get; }
    public ICommand RosterCommand { get; }
    public ICommand ProductCommand { get; }
    public ICommand StartUnemployedCommand { get; }
    public ICommand PlayAsOwnerCommand { get; }
    public ICommand PlayAsBookerCommand { get; }
    public ICommand BackCommand { get; }

    public CompanySelectionViewModel(NewGameSession session, AvatarWorkerData avatar, string password, Action back,
        Action<CompanySelectionViewModel>? onChoice = null)
        : this(session, avatar, password, back, CompanySelectionService.Load(session), onChoice) { }

    protected CompanySelectionViewModel(NewGameSession session, AvatarWorkerData avatar, string password,
        Action back, IReadOnlyList<CompanySelectionData> companies,
        Action<CompanySelectionViewModel>? onChoice = null)
    {
        Session = session;
        Avatar = avatar;
        _avatarPassword = password; // retained with the session, never displayed or logged
        _allCompanies = companies;
        _onChoice = onChoice;
        SearchCommand = new RelayCommand(ApplyFilter);
        OrderCommand = new RelayCommand(() =>
        {
            _orderBySize = !_orderBySize;
            OnPropertyChanged(nameof(OrderText));
            ApplyFilter();
        });
        PreviousRosterCommand = new RelayCommand(() =>
        {
            if (CanPreviousRosterPage) { _rosterPage--; NotifyRoster(); }
        });
        NextRosterCommand = new RelayCommand(() =>
        {
            if (CanNextRosterPage) { _rosterPage++; NotifyRoster(); }
        });
        TourCompanyCommand = new RelayCommand(() =>
        {
            if (SelectedCompany is not { } company) return;
            PwrMessageBox.ShowMessage(company.Biography + "\n\n" +
                string.Join("\n", company.Profile.Concat(company.Status).Select(p => p.Label + " " + p.Value)), company.Name);
        });
        RosterCommand = new RelayCommand(() =>
        {
            if (SelectedCompany is not { } company) return;
            PwrMessageBox.ShowMessage(company.Roster.Count == 0 ? "No roster entries recorded." :
                string.Join("\n", company.Roster), company.Name + " Roster");
        });
        ProductCommand = new RelayCommand(() =>
        {
            if (SelectedCompany is not { } company) return;
            PwrMessageBox.ShowMessage(company.Product == "-" ? "No product preset recorded." :
                company.Product, company.Name + " Product");
        });
        StartUnemployedCommand = new RelayCommand(() => Choose(StartingCompanyRole.Unemployed));
        PlayAsOwnerCommand = new RelayCommand(() => Choose(StartingCompanyRole.Owner));
        PlayAsBookerCommand = new RelayCommand(() => Choose(StartingCompanyRole.Booker));
        BackCommand = new RelayCommand(back);
        ApplyFilter();
        SelectedCompany = CompanySelectionService.FindAssignedCompany(Avatar.WorkerUid, Companies) ?? SelectedCompany;
    }

    private void ApplyFilter()
    {
        var selectedUid = SelectedCompany?.CompanyUid;
        string filter = FilterText.Trim();
        var matches = _allCompanies.Where(c => c.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || c.Initials.Contains(filter, StringComparison.OrdinalIgnoreCase));
        var ordered = _orderBySize
            ? matches.OrderByDescending(c => c.SizeCode ?? 0).ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
            : matches.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase);
        var next = ordered.ToArray();
        Companies = next;
        SelectedCompany = next.FirstOrDefault(c => c.CompanyUid == selectedUid) ?? next.FirstOrDefault();
        OnPropertyChanged(nameof(CountText));
    }

    private void NotifyRoster()
    {
        OnPropertyChanged(nameof(RosterPage));
        OnPropertyChanged(nameof(CanPreviousRosterPage));
        OnPropertyChanged(nameof(CanNextRosterPage));
    }

    private void Choose(StartingCompanyRole role)
    {
        if (role != StartingCompanyRole.Unemployed && SelectedCompany is null) return;
        int? companyUid = role == StartingCompanyRole.Unemployed ? null : SelectedCompany!.CompanyUid;
        PendingChoice = new(companyUid, role);

        var savedRole = role switch
        {
            StartingCompanyRole.Owner => SavedPlayerRole.Owner,
            StartingCompanyRole.Booker => SavedPlayerRole.HeadBooker,
            _ => SavedPlayerRole.Unemployed
        };

        try
        {
            PlayerAssignmentService.SavePlayerAssignment(
                SaveDatabase.ValidateSession(Session),
                Avatar,
                savedRole,
                companyUid,
                _avatarPassword);
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Unable to save your player assignment to the save file.\n\n{ex.Message}", "New Game");
            return;
        }

        if (_onChoice is not null)
        {
            _onChoice(this);
            return;
        }

        string description = role == StartingCompanyRole.Unemployed ? "Start as unemployed"
            : $"Play as {role.ToString().ToLowerInvariant()} of {SelectedCompany!.Name}";
        PwrMessageBox.ShowMessage($"{Avatar.Name}: {description}.", "New Game");
    }
}