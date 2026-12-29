using System.Collections.Generic;
using System.Windows.Media;
using PWR.Services;
using PWR.ViewModels;

namespace PWR.Views;

public sealed class InsiderMostPopularPageDesignData
{
    public ImageSource? Background => SkinAssets.InsiderSectionBackground("Website_Most_Popular.png");
    public IReadOnlyList<string> PopularityAreaOptions { get; } =
    [
        "Area: Worldwide", "Area: United States", "Area: Canada", "Area: Mexico",
        "Area: British Isles", "Area: Japan", "Area: Europe", "Area: Oceania", "Area: India",
        "Area: South America", "Area: Africa", "Area: Continental Asia"
    ];
    public string SelectedPopularArea { get; set; } = "Area: Worldwide";
    public IReadOnlyList<string> PopularWorkerCategories { get; } = ["All Workers", "Main Eventers", "Signed Only", "Free Agents"];
    public string SelectedPopularCategory { get; set; } = "All Workers";
    public bool IsPopularSearchOpen { get; set; }
    public string PopularSearch { get; set; } = "";
    public string PopularActiveButtonText => "FILTER: ACTIVE";

    public IReadOnlyList<InsiderPopularWorkerRow> PopularWorkerEntries { get; }
    public InsiderPopularWorkerRow SelectedPopularWorker { get; set; }

    public ImageSource? PopularWorkerPortrait => SkinAssets.Placeholder;
    public string PopularWorkerName => "AARON ANDREWS";
    public string PopularWorkerSubtitle => "Dynamic National Alliance (DNA)  •  Main Eventer  •  34 Years Old";
    public string PopularWorkerBio => "Widely regarded as the most recognizable active star on the planet, Aaron Andrews headlines sold-out arenas across North America and draws strong international viewership across the UK, Japan, and Europe.";
    public string PopularWorldRankText => "#1 Overall";
    public string PopularAvgWorldPopText => "74 / 100";
    public string PopularStrongestAreaText => "USA (85 Avg)";
    public string PopularMomentumText => "Red Hot (85)";

    public IReadOnlyList<InsiderRegionPopularity> PopularUnitedStates { get; } =
    [
        new("Great Lakes", 88), new("Mid Atlantic", 91), new("Mid South", 84), new("Mid West", 86),
        new("New England", 90), new("North West", 85), new("South East", 87), new("South West", 83),
        new("Tri State", 94), new("Puerto Rico", 72), new("Hawaii", 70)
    ];
    public IReadOnlyList<InsiderRegionPopularity> PopularCanada { get; } =
    [
        new("Alberta", 79), new("British Columbia", 77), new("Manitoba", 74), new("Ontario", 86),
        new("Quebec", 82), new("Saskatchewan", 73), new("The Maritimes", 75)
    ];
    public IReadOnlyList<InsiderRegionPopularity> PopularMexico { get; } =
    [
        new("Centro", 64), new("Noreste", 58), new("Noroccidente", 55),
        new("Occidente", 60), new("Sur", 54), new("Sureste", 52)
    ];
    public IReadOnlyList<InsiderRegionPopularity> PopularBritishIsles { get; } =
    [
        new("Midlands", 76), new("Northern England", 78), new("Southern England", 81),
        new("Ireland", 74), new("Scotland", 75), new("Wales", 72)
    ];
    public IReadOnlyList<InsiderRegionPopularity> PopularSouthAmerica { get; } =
    [
        new("Northern South America", 51), new("Andean Region", 49), new("Brazil", 62),
        new("Southern Cone", 54), new("Other South America", 46)
    ];
    public IReadOnlyList<InsiderRegionPopularity> PopularJapan { get; } =
    [
        new("Chubu", 68), new("Chugoku", 62), new("Hokkaido", 64), new("Kansai", 72),
        new("Kanto", 78), new("Kyushu", 63), new("Shikoku", 60), new("Tohoku", 65)
    ];
    public IReadOnlyList<InsiderRegionPopularity> PopularEurope { get; } =
    [
        new("Central Europe", 66), new("Eastern Europe", 54), new("East-Central Europe", 56), new("Iberia", 58),
        new("Northern Europe", 61), new("Southern Europe", 60), new("South Mediterranean", 53), new("Western Europe", 69)
    ];
    public IReadOnlyList<InsiderRegionPopularity> PopularIndia { get; } =
    [
        new("Eastern India", 48), new("Northern India", 52), new("Southern India", 50), new("Western India", 54)
    ];
    public IReadOnlyList<InsiderRegionPopularity> PopularOceania { get; } =
    [
        new("New South Wales", 71), new("New Zealand", 67), new("Queensland", 68), new("South Australia", 64),
        new("Tasmania", 60), new("Victoria", 70), new("Western Australia", 63)
    ];
    public IReadOnlyList<InsiderRegionPopularity> PopularAfrica { get; } =
    [
        new("North Africa", 42), new("West Africa", 44), new("Central Africa", 38),
        new("East Africa", 40), new("Southern Africa", 55)
    ];
    public IReadOnlyList<InsiderRegionPopularity> PopularContinentalAsia { get; } =
    [
        new("China", 58), new("Korea", 61), new("Southeast Asia", 54),
        new("Central Asia", 41), new("Western Asia", 52)
    ];

    public InsiderMostPopularPageDesignData()
    {
        string[] names =
        [
            "Aaron Andrews", "AJ Cassidy", "Tommy Cornell", "Nicky Champion", "Rocky Golden", "Wolf Hawkins",
            "Alicia Strong", "Rich Money", "Remo Richardson", "Scythe", "Brooke Tyler", "Sean McFly",
            "Champagne Lover", "El Leon", "Emerald Angel", "Matthew Keith", "Jay Chord", "Alyssa McKenna",
            "Jack Bruce", "Christian Faith", "Valiant", "Ernest Forthdyke", "Magnum Kobe", "Sensational Dragon"
        ];
        var rows = new List<InsiderPopularWorkerRow>();
        for (int i = 0; i < names.Length; i++)
            rows.Add(new InsiderPopularWorkerRow(i + 1, new InsiderPopularWorker(i + 1, names[i], "Dynamic National Alliance (DNA)", "Main Eventer", 34, "", 85, "Red Hot", "", true, true, false, [])));
        PopularWorkerEntries = rows;
        SelectedPopularWorker = rows[0];
    }
}

public sealed class InsiderRankingPageDesignData
{
    public ImageSource? Background => SkinAssets.InsiderSectionBackground("Website_Ranking.png");
    public IReadOnlyList<string> PopularityAreaOptions { get; } =
    [
        "Area: Worldwide", "Area: United States", "Area: Canada", "Area: Mexico",
        "Area: British Isles", "Area: Japan", "Area: Europe", "Area: Oceania", "Area: India",
        "Area: South America", "Area: Africa", "Area: Continental Asia"
    ];
    public string SelectedCompanyArea { get; set; } = "Area: Worldwide";
    public IReadOnlyList<string> CompanySizeOptions { get; } = ["All Sizes", "Global", "International", "Continental", "National", "Regional", "Territorial", "Local"];
    public string SelectedCompanySize { get; set; } = "All Sizes";
    public bool IsCompanySearchOpen { get; set; }
    public string CompanySearch { get; set; } = "";
    public string CompanySortButtonText => "SORT: WORLD RANK";

    public IReadOnlyList<InsiderCompanyRankingRow> CompanyRankingEntries { get; }
    public InsiderCompanyRankingRow SelectedCompany { get; set; }

    public ImageSource? SelectedCompanyLogo => SkinAssets.Placeholder;
    public string CompanyName => "UNITED STATES PRO WRESTLING (USPW)";
    public string CompanySubtitle => "Ranked #1 in the World  •  Global Size  •  Based in South East, USA";
    public string CompanyBio => "The undisputed global juggernaut in professional wrestling. Backed by massive television and streaming distribution, USPW dominates North American ratings and maintains top-tier brand awareness worldwide.";
    public string CompanyWorldRankText => "#1 Company";
    public string CompanySizePrestigeText => "Global / Extremely Prestigious";
    public string CompanyMomentumText => "Huge Momentum";
    public string CompanyHomeAreaText => "USA (90 Avg)";

    public IReadOnlyList<InsiderRegionPopularity> CompanyUnitedStates { get; } =
    [
        new("Great Lakes", 92), new("Mid Atlantic", 95), new("Mid South", 88), new("Mid West", 90),
        new("New England", 94), new("North West", 89), new("South East", 91), new("South West", 87),
        new("Tri State", 98), new("Puerto Rico", 76), new("Hawaii", 74)
    ];
    public IReadOnlyList<InsiderRegionPopularity> CompanyCanada { get; } =
    [
        new("Alberta", 83), new("British Columbia", 81), new("Manitoba", 78), new("Ontario", 90),
        new("Quebec", 86), new("Saskatchewan", 77), new("The Maritimes", 79)
    ];
    public IReadOnlyList<InsiderRegionPopularity> CompanyMexico { get; } =
    [
        new("Centro", 68), new("Noreste", 62), new("Noroccidente", 59),
        new("Occidente", 64), new("Sur", 58), new("Sureste", 56)
    ];
    public IReadOnlyList<InsiderRegionPopularity> CompanyBritishIsles { get; } =
    [
        new("Midlands", 80), new("Northern England", 82), new("Southern England", 85),
        new("Ireland", 78), new("Scotland", 79), new("Wales", 76)
    ];
    public IReadOnlyList<InsiderRegionPopularity> CompanySouthAmerica { get; } =
    [
        new("Northern South America", 55), new("Andean Region", 52), new("Brazil", 66),
        new("Southern Cone", 58), new("Other South America", 49)
    ];
    public IReadOnlyList<InsiderRegionPopularity> CompanyJapan { get; } =
    [
        new("Chubu", 72), new("Chugoku", 66), new("Hokkaido", 68), new("Kansai", 76),
        new("Kanto", 82), new("Kyushu", 67), new("Shikoku", 64), new("Tohoku", 69)
    ];
    public IReadOnlyList<InsiderRegionPopularity> CompanyEurope { get; } =
    [
        new("Central Europe", 70), new("Eastern Europe", 58), new("East-Central Europe", 60), new("Iberia", 62),
        new("Northern Europe", 65), new("Southern Europe", 64), new("South Mediterranean", 57), new("Western Europe", 73)
    ];
    public IReadOnlyList<InsiderRegionPopularity> CompanyIndia { get; } =
    [
        new("Eastern India", 52), new("Northern India", 56), new("Southern India", 54), new("Western India", 58)
    ];
    public IReadOnlyList<InsiderRegionPopularity> CompanyOceania { get; } =
    [
        new("New South Wales", 75), new("New Zealand", 71), new("Queensland", 72), new("South Australia", 68),
        new("Tasmania", 64), new("Victoria", 74), new("Western Australia", 67)
    ];
    public IReadOnlyList<InsiderRegionPopularity> CompanyAfrica { get; } =
    [
        new("North Africa", 45), new("West Africa", 48), new("Central Africa", 40),
        new("East Africa", 44), new("Southern Africa", 59)
    ];
    public IReadOnlyList<InsiderRegionPopularity> CompanyContinentalAsia { get; } =
    [
        new("China", 62), new("Korea", 65), new("Southeast Asia", 58),
        new("Central Asia", 44), new("Western Asia", 56)
    ];

    public InsiderRankingPageDesignData()
    {
        string[] companies =
        [
            "USPW", "SWF", "TCW", "BHOTWG", "PGHW", "SOTBPW", "CGC", "NOTBPW", "21CW", "EWA",
            "RAW", "WLW", "5SSW", "OLLIE", "Dynamic National Alliance", "EMLL", "CZCW", "MAW",
            "NYCW", "PSW", "BCG", "GCG", "EXODUS 2010", "ACPW"
        ];
        var rows = new List<InsiderCompanyRankingRow>();
        for (int i = 0; i < companies.Length; i++)
            rows.Add(new InsiderCompanyRankingRow(i + 1, new InsiderCompanyRankingEntry(i + 1, i + 1, companies[i], companies[i], "Global", 7, 92, "Extremely Prestigious", 94, "Huge Momentum", "South East, USA", "United States", "", "", "", [])));
        CompanyRankingEntries = rows;
        SelectedCompany = rows[0];
    }
}