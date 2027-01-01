using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;
using PWR.Simulation;

namespace PWR.ViewModels;

public enum OfficeQuickTab { Assistant, Diary, Email, Roster, Shortlist, Birthdays }
public sealed record OfficeTabOption(OfficeQuickTab Key, string Label);
public sealed record OfficeManagementSlot(string Label, int X, int Y, int Width, int Height, bool AvailableInPm, bool IsConnected = false)
{
    public string ToolTip => IsConnected ? $"Open {Label}" : $"{Label}: gameplay screen not connected yet.";
}

public class OfficeViewModel : ViewModelBase
{
    private static readonly HashSet<string> ConnectedSlotLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        "Booking Team", "Brand Split", "Chemistry", "Creative", "Divisions",
        "End of Year Awards", "Figurehead", "Inner Circle", "Product", "Roster",
        "Stables", "Storylines", "Teams", "Titles", "Tournaments",
        "Commentary", "Broadcasting", "Coverage"
    };

    private readonly OfficeDashboardSnapshot _data;
    private readonly Action<string>? _openSection;
    private GamePhase? _phase;
    private OfficeQuickTab _selectedTab = OfficeQuickTab.Assistant;

    public OfficeDashboardSnapshot Data => _data;
    public bool IsPm => _phase == GamePhase.PM;
    public ImageSource? Background => IsPm ? SkinAssets.GameplayOfficePmBackground : SkinAssets.GameplayOfficeBackground;
    public ImageSource? CompanyLogo => _data.Logo ?? (_data.HasCompany ? SkinAssets.Placeholder : null);
    public string Title => _data.Title;
    public IReadOnlyList<OfficeLine> Summary => _data.Summary;
    public ICommand OpenSlotCommand { get; }

    public IReadOnlyList<OfficeTabOption> Tabs { get; } = [
        new(OfficeQuickTab.Assistant, "Assistant"), new(OfficeQuickTab.Diary, "Quick Diary"),
        new(OfficeQuickTab.Email, "Quick E-Mail"), new(OfficeQuickTab.Roster, "Quick Roster"),
        new(OfficeQuickTab.Shortlist, "Quick Shortlist"), new(OfficeQuickTab.Birthdays, "Birthdays") ];

    public OfficeQuickTab SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (!Enum.IsDefined(value) || !Set(ref _selectedTab, value)) return;
            OnPropertyChanged(nameof(PanelHeading));
            OnPropertyChanged(nameof(PanelRows));
        }
    }

    public string PanelHeading => SelectedTab switch
    {
        OfficeQuickTab.Assistant => "ASSISTANT  (ALERTS AND NOTICES ON IMPORTANT ITEMS FROM ACROSS THE COMPANY)",
        OfficeQuickTab.Diary => "QUICK DIARY",
        OfficeQuickTab.Email => "QUICK E-MAIL",
        OfficeQuickTab.Roster => "QUICK ROSTER",
        OfficeQuickTab.Shortlist => "QUICK SHORTLIST",
        _ => "BIRTHDAYS"
    };

    public IReadOnlyList<OfficeLine> PanelRows
    {
        get
        {
            if (!_data.HasCompany) return Rows(_data.Summary, "No company is assigned to this Office session.");
            return SelectedTab switch
            {
                OfficeQuickTab.Assistant => Rows(_data.Assistant, "No recorded Assistant notices."),
                OfficeQuickTab.Diary => Rows(_data.Diary, "No upcoming company shows are recorded."),
                OfficeQuickTab.Roster => Rows(_data.Roster, "No company roster entries are recorded."),
                OfficeQuickTab.Birthdays => Rows(_data.Birthdays, "No company roster birthdays today."),
                OfficeQuickTab.Email => [new("The player e-mail system is not connected yet.")],
                OfficeQuickTab.Shortlist => [new("The player shortlist is not connected yet.")],
                _ => []
            };
        }
    }

    private static IReadOnlyList<OfficeLine> Rows(IReadOnlyList<OfficeLine> rows, string empty) =>
        rows.Count > 0 ? rows : [new(empty)];

    public static IReadOnlyList<OfficeManagementSlot> AllSlots { get; } = BuildSlots(connected: false);
    public IReadOnlyList<OfficeManagementSlot> VisibleSlots =>
        (IsPm ? _slots.Where(s => s.AvailableInPm) : _slots).ToArray();
    private readonly IReadOnlyList<OfficeManagementSlot> _slots;

    public OfficeViewModel(OfficeDashboardSnapshot data, GamePhase? phase = null, Action<string>? openSection = null)
    {
        _data = data;
        _phase = phase;
        _openSection = openSection;
        _slots = BuildSlots(connected: openSection is not null && data.HasCompany);
        OpenSlotCommand = new ParameterRelayCommand<string>(label =>
        {
            if (!string.IsNullOrWhiteSpace(label)) _openSection?.Invoke(label);
        });
    }

    public void ApplyPhase(GamePhase phase)
    {
        if (!Enum.IsDefined(phase)) throw new ArgumentOutOfRangeException(nameof(phase));
        if (_phase == phase) return;
        _phase = phase;
        OnPropertyChanged(nameof(IsPm));
        OnPropertyChanged(nameof(Background));
        OnPropertyChanged(nameof(VisibleSlots));
    }

    private static IReadOnlyList<OfficeManagementSlot> BuildSlots(bool connected)
    {
        var slots = new List<OfficeManagementSlot>();
        void Row(int y, params (string Name, bool Pm)[] items)
        {
            for (var i = 0; i < items.Length; i++)
                slots.Add(new(items[i].Name, 920 + i * 128, y, 120, 35, items[i].Pm,
                    connected && ConnectedSlotLabels.Contains(items[i].Name)));
        }
        Row(73, ("Booking Team", true), ("Brand Split", false), ("Chemistry", true), ("Creative", true), ("Divisions", true));
        Row(115, ("End of Year Awards", true), ("Figurehead", true), ("Inner Circle", true), ("Product", true), ("Roster", true));
        Row(157, ("Stables", true), ("Storylines", true), ("Teams", true), ("Titles", true), ("Tournaments", true));
        Row(272, ("Commentary", true), ("Broadcasting", false), ("Coverage", true), ("Events & TV", false), ("Pre Booking", true));
        Row(314, ("Show History", true), ("Records", true), ("Venues", true), ("Ticket Sales", true));
        Row(429, ("Absences", true), ("Backstage", true), ("Child Companies", false), ("Company Info", false), ("Contract Overview", true));
        Row(471, ("Developmental", false), ("Wellness Policy", false), ("Finance", true), ("Personnel", true), ("House Shows", true));
        Row(513, ("Hall of Fame", true), ("Investments", false), ("Merchandise", true), ("Owner Goals", true), ("Production", true));
        Row(555, ("Promises", true), ("Size", true), ("Ticket Prices", true), ("Training Facilities", true));
        Row(670, ("Alliances", false), ("Talent Scout", false), ("Dirty Tricks", true), ("Relationships", false), ("Talent Trades", false));
        slots.Add(new("Shortlist", 904, 739, 138, 38, true));
        slots.Add(new("Blacklist", 1052, 739, 138, 38, true));
        slots.Add(new("Resign", 1412, 739, 160, 38, false));
        return slots.AsReadOnly();
    }
}