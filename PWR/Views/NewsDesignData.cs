using System;
using PWR.Services;
using PWR.ViewModels;

namespace PWR.Views;

public class NewsDesignData : NewsViewModel
{
    public NewsDesignData() : base(Preview()) { }

    public static InsiderSnapshot Preview()
    {
        // Design-only illustrative world and edition. Runtime data comes from the save.
        var era = new InsiderEra(new DateTime(2022, 8, 1), 4460, 94, 6, 3);
        var sampleLeader = new InsiderFeaturedWorker(1, "AJ Cassidy",
            "Design preview of the featured Annual Awards winner.", ["DNA"], []);
        var stories = InsiderNewsService.BuildStartingStories(era,
            [new InsiderAwardEdition(2021, [new(InsiderAwardCategory.MaleWrestler, "worker:1", sampleLeader.Name, Worker: sampleLeader)])]);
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
