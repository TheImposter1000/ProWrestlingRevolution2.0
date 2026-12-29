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
        var partner = new InsiderFeaturedWorker(2, "Aaron Andrews", "Design preview.", ["DNA"], []);
        var award = new InsiderAwardEdition(2021, [new(InsiderAwardCategory.MaleWrestler, "worker:1", sampleLeader.Name, Worker: sampleLeader),
            new(InsiderAwardCategory.Company, "company:1", "Dynamic National Alliance"),
            new(InsiderAwardCategory.MaleTagTeam, "team:1:2", "AJ Cassidy and Aaron Andrews")]);
        var archive = new InsiderWebsiteArchive(era.Date, [award],
            [new(2021, 1, sampleLeader), new(2021, 2, partner), new(2020, 3, sampleLeader), new(2020, 1, partner)],
            [new(1, new DateTime(2021, 12, 20), "AJ Cassidy defeated Aaron Andrews", "DNA XGEN Elite", 95, 1, 1, [new(1, 1), new(2, 2)]),
             new(2, new DateTime(2021, 11, 8), "Aaron Andrews defeated AJ Cassidy", "DNA Ignition", 89, 1, 2, [new(1, 1), new(2, 2)])],
            [new(1, "AJ Cassidy", "Dynamic National Alliance Hall of Fame", new DateTime(2022, 1, 1), false, false, sampleLeader, null, ["Major Champion: 4", "Headliner: 18"]),
             new(2, "The Northbound Express", "Dynamic National Alliance Hall of Fame", new DateTime(2022, 1, 1), false, true, sampleLeader, partner, ["Major Champion: 2"]),
             new(3, "AJ Cassidy", "Hall of Immortals", new DateTime(2022, 1, 1), true, false, sampleLeader, null, ["Epic Champion: 4"]),
             new(4, "The Northbound Express", "Hall of Immortals", new DateTime(2022, 1, 1), true, true, sampleLeader, partner, ["Show Stealer: 12"])],
            [new("DNA Ignition", "Dynamic National Alliance  •  Television", new DateTime(2022, 8, 1)),
             new("DNA Aces High", "Dynamic National Alliance  •  Event", new DateTime(2022, 8, 27))],
            [new(InsiderAnniversaryCategory.Birthdays, "AJ Cassidy", "Turns 28 today (Born 01 August 1994)", new DateTime(1994, 8, 1)),
             new(InsiderAnniversaryCategory.LegendaryMatches, "AJ Cassidy vs. Aaron Andrews", "DNA Dominion  •  Match rating 96", new DateTime(2021, 8, 1))]);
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
            ]) { Archive = archive, Companies = CompanyDirectoryDesignData.Preview() };
    }
}

public sealed class GameShellDesignData : GameShellViewModel
{
    public GameShellDesignData() : base("Designer", NewsDesignData.Preview(), () => { }, () => { }) { }
}

// Separate design-time contexts keep each screen usable in Visual Studio's designer.
public abstract class InsiderPageDesignData : InsiderWebsitePageViewModel
{
    protected InsiderPageDesignData(InsiderSection section) : this(section, NewsDesignData.Preview()) { }
    private InsiderPageDesignData(InsiderSection section, InsiderSnapshot snapshot)
        : base(section, new NewsViewModel(snapshot), snapshot.Archive, () => { }) { }
}
public sealed class InsiderNewsPageDesignData : InsiderPageDesignData { public InsiderNewsPageDesignData() : base(InsiderSection.News) { } }
public sealed class InsiderDiaryPageDesignData : InsiderPageDesignData { public InsiderDiaryPageDesignData() : base(InsiderSection.Diary) { } }
public sealed class InsiderAwardsPageDesignData : InsiderPageDesignData { public InsiderAwardsPageDesignData() : base(InsiderSection.AnnualAwards) { } }
public sealed class InsiderPower500PageDesignData : InsiderPageDesignData { public InsiderPower500PageDesignData() : base(InsiderSection.Power500) { } }
public sealed class InsiderHallPageDesignData : InsiderPageDesignData { public InsiderHallPageDesignData() : base(InsiderSection.HallOfFame) { } }
public sealed class InsiderOnThisDayPageDesignData : InsiderPageDesignData { public InsiderOnThisDayPageDesignData() : base(InsiderSection.OnThisDay) { } }
public sealed class InsiderPendingPageDesignData : InsiderPageDesignData { public InsiderPendingPageDesignData() : base(InsiderSection.Ranking) { } }
public sealed class InsiderImmortalsPageDesignData : InsiderPageDesignData { public InsiderImmortalsPageDesignData() : base(InsiderSection.HallOfImmortals) { } }
