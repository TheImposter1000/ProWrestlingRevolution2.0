using System;
using System.Linq;
using PWR.Services;
using PWR.ViewModels;

namespace PWR.Views;

public class NewsDesignData : NewsViewModel
{
    public NewsDesignData() : base(Preview()) { }

    public static InsiderSnapshot Preview()
    {
        // Design-only illustrative world and edition. Runtime data comes from the save.
        var era = new InsiderEra(new DateTime(2022, 8, 1), "August 2022",
            "The industry features established national promotions and ambitious new companies.", 4460, 94);
        var sampleLeader = new InsiderFeaturedWorker(1, "AJ Cassidy",
            "Design preview of the featured Power 500 worker.", ["DNA"], []);
        var stories = InsiderNewsService.BuildStartingStories(era,
            [new InsiderPower500Entry(2021, 1, 1)], uid => uid == 1 ? sampleLeader : null).ToArray();
        stories[0] = stories[0] with { PortraitName = "AJ CASSIDY", Caption = "DNA SUPERSTAR" };
        return new InsiderSnapshot(
            "Monday 01 August 2022 (Afternoon)",
            stories,
            [
                new("DNA Ignition"),
                new("PWL Tokyo Rumble"),
                new("AHW Friday Night Clash"),
                new("DNA XGEN Elite"),
                new("DNA SummerSonic"),
                new("DNA King of Kings")
            ]);
    }
}

public sealed class GameShellDesignData : GameShellViewModel
{
    public GameShellDesignData() : base("Designer", NewsDesignData.Preview(), () => { }) { }
}
