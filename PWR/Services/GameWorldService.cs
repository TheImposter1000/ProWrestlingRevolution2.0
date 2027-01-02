using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using PWR.Editor;
using PWR.Gameplay.Popularity;

namespace PWR.Services;

public sealed record GameWorldVenueRecord(
    int Uid,
    string Name,
    int RegionCode,
    string RegionName,
    int Capacity,
    int Importance,
    int HireCost,
    bool IsHotbed)
{
    public string SummaryLine =>
        $"{Name} — Cap: {Capacity:N0} | Imp: {Importance}% | Hire: ${HireCost:N0}{(IsHotbed ? " ★ Hotbed" : "")}";
}

public sealed record GameWorldRegionInfo(
    int Code,
    int AreaUid,
    string Name,
    string Description,
    string KeyLocales,
    string FanBaseText,
    string Languages,
    IReadOnlyList<string> HomeCompanyInitials,
    IReadOnlyList<GameWorldVenueRecord> Venues,
    IReadOnlyList<(string Destination, int Percent)> SpilloverLinks)
{
    public string HomeCompaniesLine
    {
        get
        {
            if (HomeCompanyInitials.Count == 0)
                return "No active companies currently call this region home.";
            if (HomeCompanyInitials.Count == 1)
                return $"This is the home region of {HomeCompanyInitials[0]}.";

            string allButLast = string.Join(", ", HomeCompanyInitials.Take(HomeCompanyInitials.Count - 1));
            return $"This is the home region of {allButLast} and {HomeCompanyInitials[^1]}.";
        }
    }

    public string KeyVenuesLine
    {
        get
        {
            var top = Venues
                .OrderByDescending(v => v.Importance)
                .ThenByDescending(v => v.Capacity)
                .Take(3)
                .Select(v => v.Name)
                .ToList();

            if (top.Count == 0)
                return "Key venues and locations: None recorded";
            if (top.Count == 1)
                return $"Key venues and locations: {top[0]}";

            string allButLast = string.Join(", ", top.Take(top.Count - 1));
            return $"Key venues and locations: {allButLast} and {top[^1]}";
        }
    }

    public string SpilloverSummaryLine
    {
        get
        {
            if (SpilloverLinks.Count == 0)
                return "Popularity spillover: None";

            var groups = SpilloverLinks
                .GroupBy(s => s.Percent)
                .OrderByDescending(g => g.Key)
                .Select(g =>
                {
                    var names = g.Select(x => x.Destination).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    string joined = names.Count == 1
                        ? names[0]
                        : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";
                    return $"{joined} ({g.Key}%)";
                });

            return $"Popularity spillover: {string.Join(", ", groups)}";
        }
    }
}

public sealed record GameWorldAreaInfo(
    int AreaUid,
    string Key,
    string Name,
    string RegionDropdownLabel,
    string LeadParagraph,
    string SecondParagraph,
    bool IsActive,
    int EconomyLevel,
    bool EconomyRising,
    int IndustryLevel,
    bool IndustryRising,
    int ActiveCompanyCount,
    int EligibleWorkersCount,
    int EligibleMenCount,
    int EligibleWomenCount,
    int ActiveDojosCount,
    int MensIndyShows,
    int WomensIndyShows,
    IReadOnlyList<GameWorldRegionInfo> Regions);

public static class GameWorldService
{
    private sealed record AreaBlueprint(
        int AreaUid,
        int MacroCode,
        string Key,
        string WorkerAreaColumn,
        string SpilloverAreaPrefix,
        string Name,
        string RegionDropdownLabel,
        string LeadParagraph,
        string SecondParagraph,
        bool DefaultActive,
        (int Code, string Name, string Locales, string FanBase, string Languages, string Bio)[] Regions);

    private static readonly AreaBlueprint[] Blueprints =
    [
        new(1, 1, "USA", "USA", "America", "USA", "US regions",
            "The biggest wrestling market in the world, the USA is so large that it can comfortably sustain a thriving and diverse wrestling scene and its inherent territorial nature will always help the independent scene flourish.",
            "With more major markets than any other area, a company that rules the USA will almost certainly be in position to rule the world, and its easy access to the Canadian and Mexican areas makes expansion far easier than for any other area.",
            true,
            [
                (9, "Great Lakes", "Illinois, Michigan, Indiana, Ohio, Wisconsin", "Very Large (90%)", "English",
                    "Containing major wrestling territories like Chicago and Detroit, the Great Lakes region is not only a powerhouse location in its own right but also offers an excellent access point into the Tri State and Mid Atlantic regions too."),
                (10, "Mid Atlantic", "Virginia, North Carolina, South Carolina, Maryland, West Virginia", "Large (80%)", "English",
                    "Steeped in classic territorial wrestling tradition, the Mid Atlantic boasts passionate fanbases across the Carolinas and Virginia with strong spillover into neighboring East Coast markets."),
                (11, "Mid South", "Texas, Louisiana, Oklahoma, Arkansas, Mississippi", "Large (85%)", "English",
                    "Anchored by powerhouse wrestling cities in Texas and Louisiana, the Mid South is a fiercely loyal territory known for hard-hitting brawls and big stadium crowds."),
                (12, "Mid West", "Missouri, Minnesota, Iowa, Kansas, Nebraska", "Above Average (75%)", "English",
                    "With historic hubs like St. Louis and Minneapolis, the Mid West rewards strong in-ring fundamentals and connects cleanly to Great Lakes and Mid South."),
                (13, "New England", "Massachusetts, Connecticut, Rhode Island, Maine, Vermont, New Hampshire", "Above Average (75%)", "English",
                    "Led by Boston and New England's dense arena circuit, this market is a natural companion to Tri State for any Northeastern promotion."),
                (14, "North West", "Washington, Oregon, Idaho, Montana, Alaska", "Average (65%)", "English",
                    "Centered around Seattle and Portland, the North West supports a dedicated regional scene with direct ties to British Columbia."),
                (15, "South East", "Florida, Georgia, Tennessee, Alabama", "Very Large (90%)", "English",
                    "Home to Atlanta, Orlando, Tampa, and Memphis, the South East is one of America's deepest wrestling hotbeds for both mainstream spectacles and southern territories."),
                (16, "South West", "California, Nevada, Arizona, New Mexico, Utah, Colorado", "Very Large (90%)", "English, Spanish",
                    "Fueled by Los Angeles, Las Vegas, and Phoenix, the South West combines massive mainstream appeal with strong lucha libre crossover."),
                (17, "Tri State", "New York, New Jersey, Pennsylvania, Delaware", "Huge (100%)", "English",
                    "The traditional epicenter of North American wrestling, the Tri State region combines New York City and Philadelphia into the single most influential market in the USA."),
                (18, "Puerto Rico", "San Juan, Ponce, Bayamón", "Average (60%)", "Spanish, English",
                    "A passionate island territory with a storied history of fiery rivalries and intense crowd atmosphere."),
                (19, "Hawaii", "Honolulu, Maui", "Below Average (45%)", "English",
                    "A scenic destination territory bridging American and Pacific wrestling influences.")
            ]),
        new(2, 2, "Canada", "Canada", "Canada", "Canada", "Canadian regions",
            "Canada has one of the richest wrestling heritages in the world, producing generations of elite technical wrestlers and fiercely loyal fans from coast to coast.",
            "Strong spillover into the northern United States gives top Canadian companies a natural springboard into North American dominance.",
            true,
            [
                (20, "Alberta", "Calgary, Edmonton", "Above Average (75%)", "English", "The heartland of Canadian technical wrestling, anchored by Calgary's legendary training culture."),
                (21, "British Columbia", "Vancouver, Victoria", "Average (65%)", "English", "A lively Pacific Northwest hub closely linked with the US North West."),
                (22, "Manitoba", "Winnipeg", "Average (60%)", "English", "Centered on Winnipeg, a proud wrestling city that punches well above its population size."),
                (23, "Ontario", "Toronto, Ottawa, Hamilton", "Very Large (90%)", "English", "Canada's largest commercial market, with Toronto acting as a premier stadium city with strong spillover into Great Lakes and Tri State."),
                (24, "Quebec", "Montreal, Quebec City", "Large (80%)", "French, English", "Montreal is one of wrestling's most iconic and vocal cities, rewarding dramatic storytelling and hometown heroes."),
                (25, "Saskatchewan", "Regina, Saskatoon", "Below Average (50%)", "English", "A traditional prairie territory with loyal touring crowds."),
                (26, "The Maritimes", "Halifax, Moncton, St. John's", "Below Average (50%)", "English", "An Atlantic circuit built on grassroots touring and tight-knit wrestling communities.")
            ]),
        new(3, 3, "Mexico", "Mexico", "Mexico", "Mexico", "Mexican regions",
            "Mexico is the home of lucha libre, where wrestling is woven directly into mainstream culture and masked legends draw multigenerational crowds.",
            "With dense metropolitan arenas and crossover reach into the American South West, Mexico offers a vibrant and fiercely competitive landscape.",
            true,
            [
                (27, "Centro", "Mexico City, Puebla, Toluca", "Huge (100%)", "Spanish", "The beating heart of lucha libre, home to historic arenas and Mexico's biggest crowds."),
                (28, "Noreste", "Monterrey, Saltillo, Tampico", "Large (80%)", "Spanish", "Anchored by Monterrey, a major industrial hub with a passionate lucha audience."),
                (29, "Noroccidente", "Tijuana, Mexicali, Hermosillo", "Above Average (70%)", "Spanish", "Border cities like Tijuana drive high-energy lucha libre with direct spillover into Southern California."),
                (30, "Occidente", "Guadalajara, León", "Large (80%)", "Spanish", "Guadalajara stands as one of Mexico's strongest traditional wrestling strongholds."),
                (31, "Sur", "Acapulco, Oaxaca, Veracruz", "Average (60%)", "Spanish", "A touring stronghold with strong local lucha traditions."),
                (32, "Sureste", "Mérida, Cancún", "Average (55%)", "Spanish", "A growing southeastern circuit blending tourist hubs with loyal regional fans.")
            ]),
        new(4, 4, "BritishIsles", "UK", "British Isles", "British Isles", "British Isles regions",
            "The British Isles boast a proud wrestling tradition stretching from classic catch-as-catch-can roots to a booming modern independent scene.",
            "Compact geography makes touring across the entire area fast and cost-effective for ambitious promotions.",
            true,
            [
                (33, "Midlands", "Birmingham, Nottingham, Coventry", "Above Average (75%)", "English", "A central touring hub connecting Northern and Southern England."),
                (34, "Northern England", "Manchester, Liverpool, Leeds, Newcastle", "Large (85%)", "English", "Famous for loud, passionate crowds and a rich history of hard-hitting British wrestling."),
                (35, "Southern England", "London, Brighton, Bristol", "Very Large (95%)", "English", "Anchored by London, the premier commercial and stadium market in the British Isles."),
                (36, "Ireland", "Dublin, Belfast, Cork", "Above Average (70%)", "English", "A vocal, growing market centered around Dublin and Belfast."),
                (37, "Scotland", "Glasgow, Edinburgh", "Large (80%)", "English", "Glasgow's electric crowds have made Scotland one of the hottest wrestling territories in Europe."),
                (38, "Wales", "Cardiff, Swansea", "Average (60%)", "English, Welsh", "Cardiff provides a major stadium venue and a dedicated regional fanbase.")
            ]),
        new(6, 6, "Japan", "Japan", "Japan", "Japan", "Japanese regions",
            "Japan is one of the world's premier wrestling powerhouses, celebrated for athletic prestige, touring schedules, and devoted fans who treat pro wrestling as a major sport.",
            "Strong dojo systems and iconic Tokyo venues give Japanese promotions unmatched prestige and depth.",
            true,
            [
                (47, "Chubu", "Nagoya, Shizuoka", "Large (80%)", "Japanese", "A vital central touring region anchored by Nagoya."),
                (48, "Chugoku", "Hiroshima, Okayama", "Average (65%)", "Japanese", "A reliable western Honshu touring stop."),
                (49, "Hokkaido", "Sapporo", "Above Average (70%)", "Japanese", "Sapporo serves as a key northern destination for major tours."),
                (50, "Kansai", "Osaka, Kyoto, Kobe", "Very Large (90%)", "Japanese", "Osaka's famously vocal crowds make Kansai Japan's second-biggest wrestling powerhouse."),
                (51, "Kanto", "Tokyo, Yokohama, Saitama", "Huge (100%)", "Japanese", "Home to Tokyo's legendary arenas and domes, Kanto is the epicenter of Japanese pro wrestling."),
                (52, "Kyushu", "Fukuoka, Kumamoto", "Above Average (75%)", "Japanese", "Fukuoka anchors a passionate southern touring circuit."),
                (53, "Shikoku", "Matsuyama, Takamatsu", "Below Average (50%)", "Japanese", "A compact island region suited for regular touring dates."),
                (54, "Tohoku", "Sendai, Morioka", "Average (65%)", "Japanese", "Sendai leads a resilient northern region with devoted wrestling fans.")
            ]),
        new(5, 5, "Europe", "Europe", "Europe", "Europe", "European regions",
            "Continental Europe spans a wide mix of languages and traditions, from Germany's dedicated independent scene to emerging wrestling markets across the continent.",
            "Promotions that master cross-border touring can tap into massive untapped metropolitan populations.",
            true,
            [
                (39, "Central Europe", "Germany, Austria, Switzerland", "Large (85%)", "German", "Europe's strongest modern wrestling hub, anchored by Germany's thriving arena and independent circuit."),
                (40, "Eastern Europe", "Poland, Czech Republic, Hungary", "Average (60%)", "Polish, Czech, Hungarian", "An emerging market with growing appetite for live events."),
                (41, "Eastern-Central Europe", "Romania, Bulgaria, Balkans", "Below Average (45%)", "Romanian, Serbian, Croatian", "A developing territory with lower touring costs."),
                (42, "Iberia", "Spain, Portugal", "Above Average (70%)", "Spanish, Portuguese", "Madrid, Barcelona, and Lisbon offer strong urban turnout."),
                (43, "Northern Europe", "Sweden, Norway, Denmark, Finland", "Average (60%)", "Swedish, Norwegian, Danish", "A passionate niche scene across Scandinavia."),
                (44, "Southern Europe", "Italy", "Above Average (70%)", "Italian", "Rome and Milan lead a lively market with strong television potential."),
                (45, "Southern Mediterranean", "Greece, Cyprus, Malta", "Below Average (45%)", "Greek", "A smaller regional circuit with passionate local supporters."),
                (46, "Western Europe", "France, Belgium, Netherlands", "Large (85%)", "French, Dutch", "Paris and the Benelux cities provide some of the loudest crowds on the continent.")
            ]),
        new(8, 8, "Oceania", "OZ", "Oceania", "Oceania", "Oceanian regions",
            "Australia and New Zealand have built a fast-rising wrestling scene known for athletic talent and enthusiastic live crowds.",
            "While geographically distant from North America and Europe, Oceania is a fertile breeding ground for breakout stars.",
            true,
            [
                (59, "New South Wales", "Sydney, Newcastle", "Large (80%)", "English", "Sydney anchors Australia's largest metropolitan wrestling market."),
                (60, "New Zealand", "Auckland, Wellington", "Above Average (70%)", "English", "Auckland leads a proud New Zealand scene with strong links to Japan and Australia."),
                (61, "Queensland", "Brisbane, Gold Coast", "Above Average (70%)", "English", "Brisbane provides a dependable East Coast touring hub."),
                (62, "South Australia", "Adelaide", "Average (60%)", "English", "Adelaide supports a tight-knit, loyal wrestling community."),
                (63, "Tasmania", "Hobart", "Small (40%)", "English", "A smaller island stop for regional tours."),
                (64, "Victoria", "Melbourne", "Large (85%)", "English", "Melbourne is widely considered the live-event capital of Australian wrestling."),
                (65, "Western Australia", "Perth", "Average (60%)", "English", "Perth serves as the standalone western hub of the continent.")
            ]),
        new(7, 7, "India", "India", "India", "India", "Indian regions",
            "India represents an enormous population with massive television reach and a rapidly expanding appetite for pro wrestling entertainment.",
            "Companies that establish strong broadcasting deals in India can unlock colossal viewership numbers.",
            true,
            [
                (55, "Eastern India", "Kolkata, Patna", "Above Average (70%)", "Bengali, Hindi, English", "Kolkata leads a densely populated eastern region."),
                (56, "Northern India", "Delhi, Punjab, Chandigarh", "Very Large (90%)", "Hindi, Punjabi, English", "The traditional heartland of Indian wrestling culture, anchored by Delhi and Punjab."),
                (57, "Southern India", "Chennai, Bengaluru, Hyderabad", "Large (80%)", "Tamil, Telugu, Kannada, English", "Major metropolitan hubs with massive broadcast and arena potential."),
                (58, "Western India", "Mumbai, Pune, Ahmedabad", "Very Large (90%)", "Hindi, Marathi, English", "Mumbai serves as India's entertainment and commercial capital.")
            ]),
        new(9, 81, "SouthAmerica", "SouthAmerica", "South America", "South America", "South American regions",
            "South America is an emerging wrestling territory packed with passionate sports fans and energetic live audiences.",
            "Lower operating costs and untapped major cities make it an intriguing frontier for international expansion.",
            false,
            [
                (66, "Northern South America", "Colombia, Venezuela, Ecuador", "Average (60%)", "Spanish", "Bogotá and Caracas anchor the northern circuit."),
                (67, "Andean Region", "Peru, Bolivia", "Below Average (50%)", "Spanish", "Lima leads a growing lucha-influenced market."),
                (68, "Brazil", "São Paulo, Rio de Janeiro", "Large (85%)", "Portuguese", "South America's largest market with massive combat-sports crossover."),
                (69, "Southern Cone", "Argentina, Chile, Uruguay", "Above Average (70%)", "Spanish", "Buenos Aires and Santiago bring famously loud stadium energy."),
                (70, "Other South America", "Paraguay, Guianas", "Small (40%)", "Spanish, English", "A smaller developing touring territory.")
            ]),
        new(11, 83, "ContinentalAsia", "ContinentalAsia", "Continental Asia", "Continental Asia", "Continental Asian regions",
            "Continental Asia encompasses vast emerging markets across East, Southeast, and Western Asia with huge broadcast potential.",
            "International touring events and local partnerships can turn this area into a major commercial frontier.",
            false,
            [
                (76, "China", "Shanghai, Beijing, Shenzhen", "Large (85%)", "Mandarin", "Colossal urban centers with massive commercial upside."),
                (77, "Korea", "Seoul, Busan", "Above Average (70%)", "Korean", "Seoul offers modern arenas and strong media infrastructure."),
                (78, "Southeast Asia", "Singapore, Manila, Bangkok", "Above Average (70%)", "English, Tagalog, Thai", "A fast-growing independent scene centered around Singapore and Manila."),
                (79, "Central Asia", "Almaty, Tashkent", "Below Average (45%)", "Russian, Kazakh", "An emerging market with deep amateur grappling roots."),
                (80, "Western Asia", "Dubai, Riyadh, Doha", "Large (80%)", "Arabic, English", "Major stadium destinations known for hosting high-profile international events.")
            ]),
        new(10, 82, "Africa", "Africa", "Africa", "Africa", "African regions",
            "Africa is a largely untapped wrestling frontier with growing urban audiences and passionate combat-sports traditions.",
            "Pioneering promotions can build loyal regional followings from the ground up.",
            false,
            [
                (71, "North Africa", "Cairo, Casablanca", "Average (55%)", "Arabic, French", "Cairo anchors the northern African market."),
                (72, "West Africa", "Lagos, Accra", "Average (60%)", "English, French", "Lagos provides a huge urban population with strong live-event energy."),
                (73, "Central Africa", "Kinshasa, Yaoundé", "Small (40%)", "French", "A developing regional market."),
                (74, "East Africa", "Nairobi, Addis Ababa", "Below Average (50%)", "English, Swahili", "Nairobi leads a growing East African sports scene."),
                (75, "Southern Africa", "Johannesburg, Cape Town", "Above Average (70%)", "English", "South Africa is the continent's most established pro wrestling market.")
            ])
    ];

    public static IReadOnlyList<GameWorldAreaInfo> LoadGameWorld(string? databasePath)
    {
        var areaStatuses = new Dictionary<int, (bool Active, int Econ, bool EconRising, int Ind, bool IndRising, int MensIndy, int WomensIndy)>();
        var companiesByRegion = new Dictionary<int, List<string>>();
        var companyCountByArea = new Dictionary<int, int>();
        var workersByArea = new Dictionary<int, (int Total, int Men, int Women)>();
        var dojosByArea = new Dictionary<int, int>();
        var venuesByRegion = new Dictionary<int, List<GameWorldVenueRecord>>();

        var regionToArea = new Dictionary<int, int>();
        var regionCodeToName = new Dictionary<int, string>();
        foreach (var bp in Blueprints)
        {
            regionToArea[bp.MacroCode] = bp.AreaUid;
            foreach (var r in bp.Regions)
            {
                regionToArea[r.Code] = bp.AreaUid;
                regionCodeToName[r.Code] = r.Name;
            }
        }

        if (!string.IsNullOrWhiteSpace(databasePath) && File.Exists(databasePath))
        {
            try
            {
                using var conn = OpenConnection(databasePath);
                var tables = GetTableNames(conn);

                LoadAreaStatuses(conn, tables, areaStatuses);
                LoadCompanyStats(conn, tables, regionToArea, companiesByRegion, companyCountByArea);
                LoadWorkerStats(conn, tables, regionToArea, workersByArea);
                LoadDojoStats(conn, tables, regionToArea, dojosByArea);
                LoadVenues(conn, tables, regionCodeToName, venuesByRegion);
            }
            catch
            {
                // Fall back to defaults if DB cannot be read
            }
        }

        var result = new List<GameWorldAreaInfo>();
        foreach (var bp in Blueprints)
        {
            bool hasStatus = areaStatuses.TryGetValue(bp.AreaUid, out var st);
            bool isActive = hasStatus ? st.Active : bp.DefaultActive;
            int econ = hasStatus ? st.Econ : 65;
            bool econRising = hasStatus ? st.EconRising : true;
            int ind = hasStatus ? st.Ind : 65;
            bool indRising = hasStatus ? st.IndRising : true;
            int mensIndy = hasStatus ? st.MensIndy : 2;
            int womensIndy = hasStatus ? st.WomensIndy : 1;

            companyCountByArea.TryGetValue(bp.AreaUid, out int activeCompanies);
            workersByArea.TryGetValue(bp.AreaUid, out var workerCounts);
            dojosByArea.TryGetValue(bp.AreaUid, out int activeDojos);

            var regionModels = new List<GameWorldRegionInfo>();
            foreach (var r in bp.Regions)
            {
                var homeCompanies = companiesByRegion.TryGetValue(r.Code, out var comps)
                    ? comps.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList()
                    : [];

                var venues = venuesByRegion.TryGetValue(r.Code, out var vList)
                    ? vList.OrderByDescending(v => v.Capacity).ThenBy(v => v.Name, StringComparer.CurrentCultureIgnoreCase).ToList()
                    : [];

                var spillover = ResolveStandardSpillover(bp.SpilloverAreaPrefix, r.Name);

                regionModels.Add(new GameWorldRegionInfo(
                    Code: r.Code,
                    AreaUid: bp.AreaUid,
                    Name: r.Name,
                    Description: r.Bio,
                    KeyLocales: r.Locales,
                    FanBaseText: r.FanBase,
                    Languages: r.Languages,
                    HomeCompanyInitials: homeCompanies,
                    Venues: venues,
                    SpilloverLinks: spillover));
            }

            result.Add(new GameWorldAreaInfo(
                AreaUid: bp.AreaUid,
                Key: bp.Key,
                Name: bp.Name,
                RegionDropdownLabel: bp.RegionDropdownLabel,
                LeadParagraph: bp.LeadParagraph,
                SecondParagraph: bp.SecondParagraph,
                IsActive: isActive,
                EconomyLevel: econ,
                EconomyRising: econRising,
                IndustryLevel: ind,
                IndustryRising: indRising,
                ActiveCompanyCount: activeCompanies,
                EligibleWorkersCount: workerCounts.Total,
                EligibleMenCount: workerCounts.Men,
                EligibleWomenCount: workerCounts.Women,
                ActiveDojosCount: activeDojos,
                MensIndyShows: mensIndy,
                WomensIndyShows: womensIndy,
                Regions: regionModels));
        }

        return result;
    }

    public static bool TrySaveIndyShowSettings(string? databasePath, string areaKey, int mensIndyShows, int womensIndyShows, out string message)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
        {
            message = "No active save database was found.";
            return false;
        }

        try
        {
            using var conn = OpenConnection(databasePath);
            var tables = GetTableNames(conn);
            string? infoTable = FindFirstTable(tables, "tblDatabaseInfo", "tblDatabaseDetails", "tblInfo");
            if (infoTable is null)
            {
                message = "Independent show settings are not stored in this database version.";
                return false;
            }

            string mensCol = $"{areaKey}MensIndyShows";
            string womensCol = $"{areaKey}WomensIndyShows";

            using var checkCmd = new OleDbCommand($"SELECT TOP 1 * FROM [{infoTable}]", conn);
            using var reader = checkCmd.ExecuteReader();
            if (reader is null)
            {
                message = "Could not inspect database settings table.";
                return false;
            }

            var cols = GetColumnSet(reader);
            reader.Close();

            if (!cols.Contains(mensCol) || !cols.Contains(womensCol))
            {
                message = $"This database does not include {mensCol} / {womensCol} columns.";
                return false;
            }

            using var updateCmd = new OleDbCommand($"UPDATE [{infoTable}] SET [{mensCol}] = ?, [{womensCol}] = ?", conn);
            updateCmd.Parameters.AddWithValue("@p1", mensIndyShows);
            updateCmd.Parameters.AddWithValue("@p2", womensIndyShows);
            updateCmd.ExecuteNonQuery();

            message = "Independent show settings updated.";
            return true;
        }
        catch (Exception ex)
        {
            message = $"Could not save settings: {ex.Message}";
            return false;
        }
    }

    private static IReadOnlyList<(string Destination, int Percent)> ResolveStandardSpillover(string areaPrefix, string regionName)
    {
        try
        {
            var map = StandardSpillover.Map;
            string exactKey = $"{areaPrefix}/{regionName}";

            if (!map.TryGetValue(exactKey, out var links))
            {
                string suffix = $"/{regionName}";
                var matchedKey = map.Keys.FirstOrDefault(k => k.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
                if (matchedKey is null || !map.TryGetValue(matchedKey, out links))
                    return [];
            }

            return links
                .Select(l =>
                {
                    int slash = l.Destination.IndexOf('/');
                    string destName = slash >= 0 ? l.Destination[(slash + 1)..] : l.Destination;
                    int pct = (int)Math.Round(l.Rate * 100m, MidpointRounding.AwayFromZero);
                    return (destName, pct);
                })
                .Where(x => x.pct > 0)
                .OrderByDescending(x => x.pct)
                .ThenBy(x => x.destName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    private static void LoadAreaStatuses(
        OleDbConnection conn,
        HashSet<string> tables,
        Dictionary<int, (bool Active, int Econ, bool EconRising, int Ind, bool IndRising, int MensIndy, int WomensIndy)> map)
    {
        if (tables.Contains("tblGameAreaStatus"))
        {
            try
            {
                using var cmd = new OleDbCommand("SELECT * FROM [tblGameAreaStatus]", conn);
                using var reader = cmd.ExecuteReader();
                if (reader is not null)
                {
                    var cols = GetColumnSet(reader);
                    while (reader.Read())
                    {
                        int areaUid = ReadInt(reader, cols, "AreaUID");
                        if (areaUid <= 0) continue;

                        bool active = ReadBool(reader, cols, "ActiveArea", true);
                        int econ = Math.Clamp(ReadInt(reader, cols, "Economy", 65), 0, 100);
                        bool econRising = ReadBool(reader, cols, "EconomyRising", true);
                        int ind = Math.Clamp(ReadInt(reader, cols, "WrestlingIndustry", 65), 0, 100);
                        bool indRising = ReadBool(reader, cols, "IndustryRising", true);
                        map[areaUid] = (active, econ, econRising, ind, indRising, 2, 1);
                    }
                }
            }
            catch
            {
                // Fall back to flat table
            }
        }

        string? infoTable = FindFirstTable(tables, "tblDatabaseInfo", "tblDatabaseDetails", "tblInfo");
        if (infoTable is null)
            return;

        try
        {
            using var cmd = new OleDbCommand($"SELECT TOP 1 * FROM [{infoTable}]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null || !reader.Read())
                return;

            var cols = GetColumnSet(reader);
            foreach (var bp in Blueprints)
            {
                int mensIndy = ReadInt(reader, cols, $"{bp.Key}MensIndyShows", 2);
                int womensIndy = ReadInt(reader, cols, $"{bp.Key}WomensIndyShows", 1);

                if (map.TryGetValue(bp.AreaUid, out var existing))
                {
                    map[bp.AreaUid] = (existing.Active, existing.Econ, existing.EconRising, existing.Ind, existing.IndRising, mensIndy, womensIndy);
                    continue;
                }

                bool active = cols.Contains($"{bp.Key}AreaStatus")
                    ? ReadBool(reader, cols, $"{bp.Key}AreaStatus", bp.DefaultActive)
                    : bp.DefaultActive;

                (int econ, bool econRising) = DecodeMarketCondition(ReadInt(reader, cols, $"{bp.Key}EconomyLevel", 3));
                (int ind, bool indRising) = DecodeMarketCondition(ReadInt(reader, cols, $"{bp.Key}IndustryLevel", 3));

                map[bp.AreaUid] = (active, econ, econRising, ind, indRising, mensIndy, womensIndy);
            }
        }
        catch
        {
            // Ignore optional flat info errors
        }
    }

    private static (int Level, bool Rising) DecodeMarketCondition(int code) => code switch
    {
        1 => (85, true),
        2 => (80, false),
        3 => (60, true),
        4 => (55, false),
        5 => (25, true),
        6 => (20, false),
        > 6 => (Math.Clamp(code, 0, 100), true),
        _ => (65, true)
    };

    private static void LoadCompanyStats(
        OleDbConnection conn,
        HashSet<string> tables,
        Dictionary<int, int> regionToArea,
        Dictionary<int, List<string>> companiesByRegion,
        Dictionary<int, int> companyCountByArea)
    {
        if (!tables.Contains("tblCompany"))
            return;

        try
        {
            using var cmd = new OleDbCommand("SELECT * FROM [tblCompany]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null)
                return;

            var cols = GetColumnSet(reader);
            string? regionCol = FindFirstColumn(cols, "Based_In", "BasedIn", "Region", "HomeRegion", "Location");
            string? closedCol = FindFirstColumn(cols, "CompanyClosed", "Closed", "ClosedDate");

            while (reader.Read())
            {
                if (closedCol is not null && IsCompanyClosed(reader, cols, closedCol))
                    continue;

                int regionCode = regionCol is not null ? ReadInt(reader, cols, regionCol) : 0;
                if (regionCode <= 0 || !regionToArea.TryGetValue(regionCode, out int areaUid))
                    continue;

                companyCountByArea[areaUid] = companyCountByArea.TryGetValue(areaUid, out int count) ? count + 1 : 1;

                string initials = ReadString(reader, cols, "Initials");
                if (string.IsNullOrWhiteSpace(initials))
                    initials = ReadString(reader, cols, "Name");

                if (!string.IsNullOrWhiteSpace(initials))
                {
                    if (!companiesByRegion.TryGetValue(regionCode, out var bucket))
                    {
                        bucket = [];
                        companiesByRegion[regionCode] = bucket;
                    }
                    bucket.Add(initials);
                }
            }
        }
        catch
        {
            // Ignore optional company stats error
        }
    }

    private static bool IsCompanyClosed(IDataRecord r, HashSet<string> cols, string col)
    {
        if (!cols.Contains(col)) return false;
        object? val = r[col];
        if (val is null or DBNull) return false;
        if (val is bool b) return b;
        if (val is DateTime dt) return dt.Year > 1900;

        string s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(s)) return false;
        if (bool.TryParse(s, out bool parsedBool)) return parsedBool;
        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedDate))
            return parsedDate.Year > 1900;
        if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out double num))
            return Math.Abs(num) > 0.0001;

        return false;
    }

    private static void LoadWorkerStats(
        OleDbConnection conn,
        HashSet<string> tables,
        Dictionary<int, int> regionToArea,
        Dictionary<int, (int Total, int Men, int Women)> workersByArea)
    {
        string? workerTable = FindFirstTable(tables, "tblWorker", "tblWorkers");
        if (workerTable is null)
            return;

        // Build Female code set from DatabaseClassificationCatalog.WorkerProfile.Gender
        var femaleCodes = new HashSet<int>();
        try
        {
            foreach (var opt in DatabaseClassificationCatalog.WorkerProfile.Gender)
            {
                if (!opt.Code.HasValue)
                    continue;

                int code = opt.Code.Value;
                string label = opt.Label;
                // use code and label here instead of opt.Code / opt.Name
            }
        }
        catch
        {
            femaleCodes.Add(2);
        }

        try
        {
            using var cmd = new OleDbCommand($"SELECT * FROM [{workerTable}]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null)
                return;

            var cols = GetColumnSet(reader);
            string? basedInCol = FindFirstColumn(cols, "BasedIn", "Based_In", "Region", "Location");
            string? genderCol = FindFirstColumn(cols, "Gender", "Sex");
            string? wrestlerCol = FindFirstColumn(cols, "Wrestler");
            string? partTimeCol = FindFirstColumn(cols, "Part_Time", "PartTime");
            string? nonWrestlerCol = FindFirstColumn(cols, "NonWrestler");
            string? retiredCol = FindFirstColumn(cols, "Retired");

            // Exact tblWorker per-area work eligibility columns (USA, Canada, Mexico, UK, Europe, Japan, India, OZ, SouthAmerica, Africa, ContinentalAsia)
            var areaFlagCols = new Dictionary<int, string>();
            foreach (var bp in Blueprints)
            {
                string? col = FindFirstColumn(cols, bp.WorkerAreaColumn, bp.Key, $"Active{bp.Key}", $"Work{bp.Key}");
                if (col is not null)
                    areaFlagCols[bp.AreaUid] = col;
            }

            while (reader.Read())
            {
                if (IsWorkerUnavailable(reader, cols))
                    continue;

                bool isFemale = IsWorkerFemale(reader, cols, genderCol, femaleCodes);

                bool canWrestle = true;
                if (retiredCol is not null && ReadBool(reader, cols, retiredCol))
                    canWrestle = false;
                if (nonWrestlerCol is not null && ReadBool(reader, cols, nonWrestlerCol))
                    canWrestle = false;
                if (canWrestle && (wrestlerCol is not null || partTimeCol is not null))
                {
                    bool w = wrestlerCol is not null && ReadBool(reader, cols, wrestlerCol);
                    bool pt = partTimeCol is not null && ReadBool(reader, cols, partTimeCol);
                    canWrestle = w || pt;
                }

                bool matchedAnyAreaFlag = false;
                if (areaFlagCols.Count > 0)
                {
                    foreach (var kv in areaFlagCols)
                    {
                        if (ReadBool(reader, cols, kv.Value))
                        {
                            matchedAnyAreaFlag = true;
                            IncrementWorker(workersByArea, kv.Key, isFemale, canWrestle);
                        }
                    }
                }

                if (!matchedAnyAreaFlag && basedInCol is not null)
                {
                    int code = ReadInt(reader, cols, basedInCol);
                    if (code > 0 && regionToArea.TryGetValue(code, out int areaUid))
                        IncrementWorker(workersByArea, areaUid, isFemale, canWrestle);
                }
            }
        }
        catch
        {
            // Ignore optional worker stats error
        }
    }

    private static bool IsWorkerUnavailable(IDataRecord r, HashSet<string> cols)
    {
        if (ReadBool(r, cols, "Deceased") || ReadBool(r, cols, "Dead") || ReadBool(r, cols, "LeftTheBusiness"))
            return true;
        if (ReadDate(r, cols, "Death").HasValue)
            return true;
        if (cols.Contains("Active") && r["Active"] is not null && r["Active"] != DBNull.Value && !ReadBool(r, cols, "Active", true))
            return true;

        return false;
    }

    private static bool IsWorkerFemale(IDataRecord r, HashSet<string> cols, string? genderCol, HashSet<int> femaleCodes)
    {
        if (genderCol is null || !cols.Contains(genderCol))
            return false;

        object? val = r[genderCol];
        if (val is null or DBNull)
            return false;

        string s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        if (s.Equals("Female", StringComparison.OrdinalIgnoreCase) || s.Equals("F", StringComparison.OrdinalIgnoreCase))
            return true;

        if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out double d))
            return femaleCodes.Contains((int)Math.Round(d, MidpointRounding.AwayFromZero));

        return false;
    }

    private static void IncrementWorker(Dictionary<int, (int Total, int Men, int Women)> map, int areaUid, bool isFemale, bool canWrestle)
    {
        map.TryGetValue(areaUid, out var cur);
        int menAdd = canWrestle && !isFemale ? 1 : 0;
        int womenAdd = canWrestle && isFemale ? 1 : 0;
        map[areaUid] = (cur.Total + 1, cur.Men + menAdd, cur.Women + womenAdd);
    }

    private static void LoadDojoStats(
        OleDbConnection conn,
        HashSet<string> tables,
        Dictionary<int, int> regionToArea,
        Dictionary<int, int> dojosByArea)
    {
        if (!tables.Contains("tblTrainingFacility"))
            return;

        try
        {
            using var cmd = new OleDbCommand("SELECT [Location], [SetToClose] FROM [tblTrainingFacility]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null)
                return;

            var cols = GetColumnSet(reader);
            while (reader.Read())
            {
                DateTime? closeDate = ReadDate(reader, cols, "SetToClose");
                if (closeDate.HasValue && closeDate.Value < DateTime.Today)
                    continue;

                int loc = ReadInt(reader, cols, "Location");
                if (loc > 0 && regionToArea.TryGetValue(loc, out int areaUid))
                    dojosByArea[areaUid] = dojosByArea.TryGetValue(areaUid, out int c) ? c + 1 : 1;
            }
        }
        catch
        {
            // Ignore optional dojo stats error
        }
    }

    private static void LoadVenues(
        OleDbConnection conn,
        HashSet<string> tables,
        Dictionary<int, string> regionCodeToName,
        Dictionary<int, List<GameWorldVenueRecord>> venuesByRegion)
    {
        if (!tables.Contains("tblVenuesAndLocations"))
            return;

        try
        {
            using var cmd = new OleDbCommand("SELECT * FROM [tblVenuesAndLocations]", conn);
            using var reader = cmd.ExecuteReader();
            if (reader is null)
                return;

            var cols = GetColumnSet(reader);
            while (reader.Read())
            {
                DateTime? closeDate = ReadDate(reader, cols, "SetToClose");
                if (closeDate.HasValue && closeDate.Value < DateTime.Today)
                    continue;

                int regionCode = ReadInt(reader, cols, "Region");
                if (regionCode <= 0)
                    continue;

                int uid = ReadInt(reader, cols, "UID");
                string name = ReadString(reader, cols, "InGameName");
                if (string.IsNullOrWhiteSpace(name))
                    name = ReadString(reader, cols, "RecordName");
                if (string.IsNullOrWhiteSpace(name))
                    continue;

                int capacity = ReadInt(reader, cols, "Capacity");
                int importance = Math.Clamp(ReadInt(reader, cols, "Importance"), 0, 100);
                int hireCost = ReadInt(reader, cols, "HireCost");
                bool isHotbed = ReadBool(reader, cols, "WrestlingHotbed");
                string regionName = regionCodeToName.TryGetValue(regionCode, out var rn) ? rn : $"Region #{regionCode}";

                if (!venuesByRegion.TryGetValue(regionCode, out var bucket))
                {
                    bucket = [];
                    venuesByRegion[regionCode] = bucket;
                }

                bucket.Add(new GameWorldVenueRecord(uid, name, regionCode, regionName, capacity, importance, hireCost, isHotbed));
            }
        }
        catch
        {
            // Ignore optional venue lookup error
        }
    }

    private static OleDbConnection OpenConnection(string databasePath)
    {
        var conn = new OleDbConnection($"Provider=Microsoft.ACE.OLEDB.12.0;Data Source={databasePath};Persist Security Info=False;");
        conn.Open();
        return conn;
    }

    private static HashSet<string> GetTableNames(OleDbConnection conn)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var schema = conn.GetOleDbSchemaTable(OleDbSchemaGuid.Tables, [null, null, null, "TABLE"]);
        if (schema is null) return names;
        foreach (DataRow row in schema.Rows)
        {
            string? name = row["TABLE_NAME"]?.ToString();
            if (!string.IsNullOrWhiteSpace(name))
                names.Add(name);
        }
        return names;
    }

    private static string? FindFirstTable(HashSet<string> tables, params string[] candidates)
    {
        foreach (string c in candidates)
            if (tables.Contains(c)) return c;
        return null;
    }

    private static HashSet<string> GetColumnSet(IDataRecord reader)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < reader.FieldCount; i++)
            set.Add(reader.GetName(i));
        return set;
    }

    private static string? FindFirstColumn(HashSet<string> cols, params string[] candidates)
    {
        foreach (string c in candidates)
            if (cols.Contains(c)) return c;
        return null;
    }

    private static string ReadString(IDataRecord r, HashSet<string> cols, string col)
    {
        if (!cols.Contains(col)) return string.Empty;
        object? val = r[col];
        return val is null or DBNull ? string.Empty : Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
    }

    private static int ReadInt(IDataRecord r, HashSet<string> cols, string col, int fallback = 0)
    {
        if (!cols.Contains(col)) return fallback;
        object? val = r[col];
        if (val is null or DBNull) return fallback;
        if (double.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out double d))
            return (int)Math.Round(d, MidpointRounding.AwayFromZero);
        return fallback;
    }

    private static bool ReadBool(IDataRecord r, HashSet<string> cols, string col, bool fallback = false)
    {
        if (!cols.Contains(col)) return fallback;
        object? val = r[col];
        if (val is null or DBNull) return fallback;
        if (val is bool b) return b;
        string s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        if (bool.TryParse(s, out bool parsed)) return parsed;
        if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out double d))
            return Math.Abs(d) > 0.0001;
        return fallback;
    }

    private static DateTime? ReadDate(IDataRecord r, HashSet<string> cols, string col)
    {
        if (!cols.Contains(col)) return null;
        object? val = r[col];
        if (val is null or DBNull) return null;
        if (val is DateTime dt) return dt.Year > 1900 ? dt : null;
        string s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed) && parsed.Year > 1900)
            return parsed;
        return null;
    }
}