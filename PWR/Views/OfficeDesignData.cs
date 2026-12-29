using PWR.Services;
using PWR.Simulation;
using PWR.ViewModels;

namespace PWR.Views;

// Illustrative data from the supplied mockup, available only to the XAML designer.
public class OfficeDesignData : OfficeViewModel
{
    public OfficeDesignData() : this(GamePhase.AM) { }
    protected OfficeDesignData(GamePhase phase) : base(Preview(), phase) { }
    public static OfficeDashboardSnapshot Preview() => new(1, "Dynamic National Alliance", "DNA", null,
        [
            new("You (Paxton Grey) are the current owner of DNA."),
            new("DNA are considered to be Medium in size. They are ranked as 15th in the world."),
            new("You have $32,543,914 available."),
            new("DNA are considered to have low prestige and a lot of momentum."),
            new("The next event is scheduled to be DNA Danger Zone, tomorrow night."),
            new("The next TV show is scheduled to be DNA Ignition, tonight.", true)
        ],
        [
            new("Zach Malcom has some minor morale issues."),
            new("Our broadcasting deal with Sportsnet PPV only has 2 episodes left.", true),
            new("You have not yet had a season finale event."),
            new("DNA WrestleDream is a season finale and is next scheduled for Saturday 22 October 2022.")
        ],
        [new("DNA Ignition  •  Television", true), new("DNA Danger Zone  •  Event")],
        [new("AJ Cassidy"), new("Aaron Andrews")], [new("AJ Cassidy turns 28 today.")]);
}
public sealed class OfficePmDesignData : OfficeDesignData
{
    public OfficePmDesignData() : base(GamePhase.PM) { }
}
