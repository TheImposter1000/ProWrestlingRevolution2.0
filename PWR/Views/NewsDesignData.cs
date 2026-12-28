using PWR.Services;
using PWR.ViewModels;

namespace PWR.Views;

public class NewsDesignData : NewsViewModel
{
    public NewsDesignData() : base(Preview()) { }

    public static InsiderSnapshot Preview() => new(
        "Monday 01 August 2022 (Afternoon)",
        [
            new("Your #1 Wrestling Resource",
                "Welcome to PWR Insider, the most comprehensive online wrestling news network in the world. Stay up to date with breaking headlines, full show results, championship lineages, and global company rankings across 4,460 active workers and 94 active promotions — including rising internet favorite AJ Cassidy (left). Click a worker's portrait at any time to view their full profile.",
                "AJ CASSIDY", "DNA SUPERSTAR"),
            new("Booker Search For IBW", "Design view example: booker search headline."),
            new("AJ Cassidy Signs Multi-Year Extension", "Design view example: contract extension headline.", "AJ CASSIDY", "DNA SUPERSTAR"),
            new("DNA XGEN Elite Preview & Card", "Design view example: featured show preview."),
            new("PWL Announces Autumn Grand Prix", "Design view example: upcoming event headline."),
            new("Global Industry Outlook: August 2022", "Design view example: industry outlook headline.")
        ],
        [
            new("DNA Ignition"),
            new("PWL Tokyo Rumble"),
            new("AHW Friday Night Clash"),
            new("DNA XGEN Elite"),
            new("DNA SummerSonic"),
            new("DNA King of Kings")
        ]);
}

public sealed class GameShellDesignData : GameShellViewModel
{
    public GameShellDesignData() : base("Designer", NewsDesignData.Preview(), () => { }) { }
}
