using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PWR.Services;

public enum AchievementTier
{
    Bronze = 1,
    Silver = 2,
    Gold = 3,
    Platinum = 4
}

public sealed record AchievementDefinition(
    string Id,
    string Title,
    string Requirement,
    string Category,
    AchievementTier Tier,
    int TargetCount = 1,
    string ProgressUnit = "",
    string LockedTag = "Milestone")
{
    public int Points => Tier switch
    {
        AchievementTier.Bronze => 25,
        AchievementTier.Silver => 50,
        AchievementTier.Gold => 100,
        AchievementTier.Platinum => 250,
        _ => 25
    };
}

public sealed class AchievementProgressRecord
{
    public string Id { get; set; } = string.Empty;
    public int CurrentCount { get; set; }
    public bool IsUnlocked { get; set; }
    public DateTime? UnlockedAtUtc { get; set; }
}

public static class AchievementService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static readonly Dictionary<string, ImageSource?> IconCache = new(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> Categories { get; } =
    [
        "Booking & Shows",
        "Company Growth",
        "Championships",
        "Roster & Talent",
        "Broadcast & Media",
        "Milestones & Legacy"
    ];

    public static IReadOnlyList<AchievementDefinition> Catalog { get; } =
    [
        // ============================================================
        // BOOKING & SHOWS (15: 7 Bronze, 5 Silver, 3 Gold)
        // ============================================================
        new("first_bell", "First Bell", "Successfully run and complete your first booked show.", "Booking & Shows", AchievementTier.Bronze, 1, "", "Milestone"),
        new("tag_team_specialist", "Tag Team Specialist", "Reach 85+ chemistry with a tag team over 10 matches.", "Booking & Shows", AchievementTier.Bronze, 10, "Matches", "Milestone"),
        new("opening_pop", "Hot Opener", "Book an opening match rated 80 or higher on any event.", "Booking & Shows", AchievementTier.Bronze, 1, "", "Booking"),
        new("mic_drop", "Promo Masterclass", "Produce an angle or promo segment rated 85 or higher.", "Booking & Shows", AchievementTier.Bronze, 1, "", "Booking"),
        new("stip_architect", "Stipulation Architect", "Book 10 gimmick or specialty matches across your events.", "Booking & Shows", AchievementTier.Bronze, 10, "Matches", "Booking"),
        new("clean_sweep", "Clean Finish", "Run a full card where every match ends with a decisive winner.", "Booking & Shows", AchievementTier.Bronze, 1, "", "Booking"),
        new("card_composer", "Steady Hand", "Book and complete 25 total shows in a single save.", "Booking & Shows", AchievementTier.Bronze, 25, "Shows", "Milestone"),

        new("road_warrior", "Road Warrior", "Run live events in 10 different game regions.", "Booking & Shows", AchievementTier.Silver, 10, "Regions", "Touring"),
        new("sold_out_arena", "Sold-Out Arena", "Sell out a venue with at least 15,000 attendees.", "Booking & Shows", AchievementTier.Silver, 1, "", "Attendance"),
        new("show_stealer", "Show Stealer", "Have a non-main-event match rated 90 or higher on a PPV.", "Booking & Shows", AchievementTier.Silver, 1, "", "Booking"),
        new("iron_streak", "Hot Streak", "Deliver 5 consecutive shows rated 80 or higher.", "Booking & Shows", AchievementTier.Silver, 5, "Shows", "Streak"),
        new("story_payoff", "Peak Storytelling", "Conclude a storyline with a heat rating of 90 or higher.", "Booking & Shows", AchievementTier.Silver, 1, "", "Creative"),

        new("five_star_main_event", "Five-Star Main Event", "Book a match rated 95 or higher on a Pay-Per-View.", "Booking & Shows", AchievementTier.Gold, 1, "", "Prestige"),
        new("stadium_spectacle", "Stadium Spectacle", "Draw 50,000 or more fans to a single flagship event.", "Booking & Shows", AchievementTier.Gold, 1, "", "Attendance"),
        new("show_of_the_year", "Event of the Year", "Win the End of Year Show of the Year award.", "Booking & Shows", AchievementTier.Gold, 1, "", "Award"),

        // ============================================================
        // COMPANY GROWTH (12: 5 Bronze, 4 Silver, 2 Gold, 1 Platinum)
        // ============================================================
        new("in_the_black", "In The Black", "Finish a calendar month with a net financial profit.", "Company Growth", AchievementTier.Bronze, 1, "", "Finance"),
        new("first_promotion", "Moving On Up", "Grow your company to the next size tier.", "Company Growth", AchievementTier.Bronze, 1, "", "Growth"),
        new("merch_machine", "Merchandise Mover", "Generate $100,000 in monthly merchandise revenue.", "Company Growth", AchievementTier.Bronze, 1, "", "Finance"),
        new("brand_sponsor", "Sponsor Ready", "Sign your first active company sponsorship deal.", "Company Growth", AchievementTier.Bronze, 1, "", "Business"),
        new("production_upgrade", "Production Polish", "Upgrade at least 3 company production categories.", "Company Growth", AchievementTier.Bronze, 3, "Upgrades", "Operations"),

        new("million_dollar_gate", "Million-Dollar Gate", "Gross $1,000,000 or more in ticket sales on a single show.", "Company Growth", AchievementTier.Silver, 1, "", "Finance"),
        new("profit_year", "Fiscal Discipline", "Record 12 consecutive profitable months.", "Company Growth", AchievementTier.Silver, 12, "Months", "Finance"),
        new("brand_split", "Dual Brands", "Successfully operate 2 active brands simultaneously.", "Company Growth", AchievementTier.Silver, 2, "Brands", "Operations"),
        new("training_grounds", "Future Factory", "Open or acquire a company training facility or dojo.", "Company Growth", AchievementTier.Silver, 1, "", "Infrastructure"),

        new("top_promotion", "Industry Leader", "Reach the #1 spot in the Global Company Rankings.", "Company Growth", AchievementTier.Gold, 1, "", "Prestige"),
        new("war_chest", "War Chest", "Accumulate $50,000,000 in available company cash reserves.", "Company Growth", AchievementTier.Gold, 1, "", "Finance"),

        new("global_empire", "Global Empire", "Reach Titanic size with active broadcasts worldwide.", "Company Growth", AchievementTier.Platinum, 1, "", "Prestige"),

        // ============================================================
        // CHAMPIONSHIPS (10: 4 Bronze, 4 Silver, 2 Gold)
        // ============================================================
        new("new_champion", "And New...", "Crown a new champion in a sanctioned title match.", "Championships", AchievementTier.Bronze, 1, "", "Title"),
        new("first_defense", "Fighting Champion", "Have a titleholder make 3 successful defenses in one reign.", "Championships", AchievementTier.Bronze, 3, "Defenses", "Title"),
        new("tag_gold", "Tag Team Gold", "Crown new Tag Team Champions on a major show.", "Championships", AchievementTier.Bronze, 1, "", "Title"),
        new("tournament_crown", "Tournament Victor", "Complete a tournament to award a title or trophy.", "Championships", AchievementTier.Bronze, 1, "", "Title"),

        new("year_long_reign", "Year of the Champ", "Keep a championship on one worker for 365 consecutive days.", "Championships", AchievementTier.Silver, 365, "Days", "Title"),
        new("prestige_builder", "Golden Prestige", "Raise a championship's prestige to 90 or higher.", "Championships", AchievementTier.Silver, 1, "", "Title"),
        new("ten_defenses", "Workhorse Reign", "Complete 10 successful title defenses in a single reign.", "Championships", AchievementTier.Silver, 10, "Defenses", "Title"),
        new("grand_slam", "Grand Slam Lineage", "Have a worker hold 3 different titles in your company.", "Championships", AchievementTier.Silver, 3, "Titles", "Milestone"),

        new("double_champion", "Double Champion", "Have a single worker hold two active titles at once.", "Championships", AchievementTier.Gold, 1, "", "Prestige"),
        new("immortal_reign", "Untouchable Reign", "Hold a primary championship for 20 successful defenses.", "Championships", AchievementTier.Gold, 20, "Defenses", "Prestige"),

        // ============================================================
        // ROSTER & TALENT (10: 5 Bronze, 3 Silver, 2 Gold)
        // ============================================================
        new("first_signing", "Ink on Paper", "Sign a new worker to a written or handshake contract.", "Roster & Talent", AchievementTier.Bronze, 1, "", "Roster"),
        new("locker_room_harmony", "Happy Locker Room", "Maintain 85%+ backstage morale across 5 straight shows.", "Roster & Talent", AchievementTier.Bronze, 5, "Shows", "Backstage"),
        new("gimmick_gold", "Over Like Rover", "Debut a new gimmick rated Great or Legendary.", "Roster & Talent", AchievementTier.Bronze, 1, "", "Creative"),
        new("faction_formed", "Strength in Numbers", "Create an active stable with at least 4 members.", "Roster & Talent", AchievementTier.Bronze, 4, "Members", "Roster"),
        new("rookie_callup", "Fresh Blood", "Graduate or call up 5 young talents to your main roster.", "Roster & Talent", AchievementTier.Bronze, 5, "Workers", "Development"),

        new("exclusive_star", "Franchise Signing", "Sign a Major Star to an exclusive written contract.", "Roster & Talent", AchievementTier.Silver, 1, "", "Roster"),
        new("homegrown_main", "Homegrown Hero", "Develop a worker under 25 into a Major Star.", "Roster & Talent", AchievementTier.Silver, 1, "", "Development"),
        new("zero_drama", "Drama-Free Quarter", "Go 90 consecutive days without a backstage incident.", "Roster & Talent", AchievementTier.Silver, 90, "Days", "Backstage"),

        new("power500_top", "Top of the World", "Place one of your workers at #1 in the annual Power 500.", "Roster & Talent", AchievementTier.Gold, 1, "", "Award"),
        new("dream_roster", "All-Star Locker Room", "Have 10 Major Stars on your active roster at once.", "Roster & Talent", AchievementTier.Gold, 10, "Stars", "Roster"),

        // ============================================================
        // BROADCAST & MEDIA (8: 3 Bronze, 3 Silver, 2 Gold)
        // ============================================================
        new("first_airtime", "On The Air", "Negotiate your first television or streaming broadcast deal.", "Broadcast & Media", AchievementTier.Bronze, 1, "", "Media"),
        new("ppv_debut", "Pay-Per-View Ready", "Secure a Pay-Per-View carrier for your monthly events.", "Broadcast & Media", AchievementTier.Bronze, 1, "", "Media"),
        new("podcast_buzz", "Buzzworthy", "Have your company featured positively in media coverage.", "Broadcast & Media", AchievementTier.Bronze, 1, "", "Media"),

        new("broadcast_deal_maker", "Broadcast Deal Maker", "Sign a weekly TV deal covering 3 or more game areas.", "Broadcast & Media", AchievementTier.Silver, 3, "Areas", "Media"),
        new("ratings_milestone", "Prime Time Draw", "Achieve a 5.0+ TV rating or 2,000,000+ viewers on a show.", "Broadcast & Media", AchievementTier.Silver, 1, "", "Ratings"),
        new("ppv_buyrate", "Box Office Hit", "Sell 500,000 or more PPV buys on a single event.", "Broadcast & Media", AchievementTier.Silver, 1, "", "Ratings"),

        new("own_network", "Own The Signal", "Launch your own company-owned broadcaster or network.", "Broadcast & Media", AchievementTier.Gold, 1, "", "Infrastructure"),
        new("global_broadcast", "Worldwide Coverage", "Hold active broadcasting coverage in at least 8 game areas.", "Broadcast & Media", AchievementTier.Gold, 8, "Areas", "Media"),

        // ============================================================
        // MILESTONES & LEGACY (5: 1 Bronze, 1 Silver, 1 Gold, 2 Platinum)
        // ============================================================
        new("year_one", "First Anniversary", "Complete one full in-game year as head booker.", "Milestones & Legacy", AchievementTier.Bronze, 1, "", "Milestone"),
        new("century_shows", "Century Club", "Book and complete 100 total shows across your career.", "Milestones & Legacy", AchievementTier.Silver, 100, "Shows", "Milestone"),
        new("hall_of_immortals", "Hall of Immortals Inductee", "Induct a homegrown star into the Hall of Immortals.", "Milestones & Legacy", AchievementTier.Gold, 1, "", "Milestone"),
        new("dynasty_builder", "Dynasty Builder", "Hold the #1 Global Company rank for 5 straight years.", "Milestones & Legacy", AchievementTier.Platinum, 5, "Years", "Prestige"),
        new("revolutionary_icon", "Revolutionary Icon", "Unlock 45 or more achievements across Pro Wrestling Revolution.", "Milestones & Legacy", AchievementTier.Platinum, 45, "Achievements", "Prestige")
    ];

    public static string StorageFilePath => Path.Combine(GamePaths.System, "achievements.json");

    public static Dictionary<string, AchievementProgressRecord> LoadProgress()
    {
        var map = new Dictionary<string, AchievementProgressRecord>(StringComparer.OrdinalIgnoreCase);

        try
        {
            if (File.Exists(StorageFilePath))
            {
                string json = File.ReadAllText(StorageFilePath);
                var records = JsonSerializer.Deserialize<List<AchievementProgressRecord>>(json, JsonOptions);
                if (records != null)
                {
                    foreach (var rec in records)
                    {
                        if (!string.IsNullOrWhiteSpace(rec.Id))
                        {
                            map[rec.Id] = rec;
                        }
                    }
                }
            }
        }
        catch
        {
            // Keep empty progress map if file is unreadable or corrupt.
        }

        return map;
    }

    public static void SaveProgress(Dictionary<string, AchievementProgressRecord> progressMap)
    {
        try
        {
            Directory.CreateDirectory(GamePaths.System);
            var ordered = progressMap.Values.OrderBy(r => r.Id, StringComparer.OrdinalIgnoreCase).ToList();
            string json = JsonSerializer.Serialize(ordered, JsonOptions);
            File.WriteAllText(StorageFilePath, json);
        }
        catch
        {
            // Ignore write errors on read-only paths.
        }
    }

    public static bool Unlock(string achievementId)
    {
        var def = Catalog.FirstOrDefault(a => string.Equals(a.Id, achievementId, StringComparison.OrdinalIgnoreCase));
        if (def is null)
        {
            return false;
        }

        return SetProgress(achievementId, def.TargetCount);
    }

    public static bool IncrementProgress(string achievementId, int delta = 1)
    {
        var map = LoadProgress();
        int current = map.TryGetValue(achievementId, out var existing) ? existing.CurrentCount : 0;
        return SetProgress(achievementId, current + delta);
    }

    public static bool SetProgress(string achievementId, int value)
    {
        var def = Catalog.FirstOrDefault(a => string.Equals(a.Id, achievementId, StringComparison.OrdinalIgnoreCase));
        if (def is null)
        {
            return false;
        }

        var map = LoadProgress();
        if (!map.TryGetValue(def.Id, out var record))
        {
            record = new AchievementProgressRecord { Id = def.Id };
            map[def.Id] = record;
        }

        int clamped = Math.Clamp(value, 0, Math.Max(1, def.TargetCount));
        bool newlyUnlocked = false;

        if (clamped > record.CurrentCount)
        {
            record.CurrentCount = clamped;
        }

        if (!record.IsUnlocked && record.CurrentCount >= def.TargetCount)
        {
            record.IsUnlocked = true;
            record.UnlockedAtUtc = DateTime.UtcNow;
            newlyUnlocked = true;
        }

        // Update meta-achievement ("Revolutionary Icon")
        if (!string.Equals(def.Id, "revolutionary_icon", StringComparison.OrdinalIgnoreCase))
        {
            int unlockedOthers = map.Values.Count(r =>
                r.IsUnlocked &&
                !string.Equals(r.Id, "revolutionary_icon", StringComparison.OrdinalIgnoreCase));

            if (!map.TryGetValue("revolutionary_icon", out var meta))
            {
                meta = new AchievementProgressRecord { Id = "revolutionary_icon" };
                map["revolutionary_icon"] = meta;
            }

            meta.CurrentCount = Math.Min(45, unlockedOthers);
            if (!meta.IsUnlocked && unlockedOthers >= 45)
            {
                meta.IsUnlocked = true;
                meta.UnlockedAtUtc = DateTime.UtcNow;
            }
        }

        SaveProgress(map);
        return newlyUnlocked;
    }

    public static void ClearIconCache() => IconCache.Clear();

    public static ImageSource? LoadBadgeIcon(AchievementTier tier, bool isUnlocked)
    {
        string fileName = !isUnlocked
            ? "PWR_Achievement_Locked.png"
            : tier switch
            {
                AchievementTier.Bronze => "PWR_Achievement_Bronze.png",
                AchievementTier.Silver => "PWR_Achievement_Silver.png",
                AchievementTier.Gold => "PWR_Achievement_Gold.png",
                AchievementTier.Platinum => "PWR_Achievement_Platinum.png",
                _ => "PWR_Achievement_Locked.png"
            };

        string cacheKey = $"{SkinAssets.ActiveSkinFolder}|{fileName}";
        if (IconCache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        string[] roots = [SkinAssets.ActiveSkinFolder, GamePaths.DefaultSkin];
        string[] subFolders = ["Graphics", "Icons", "Buttons", ""];

        foreach (string root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(root))
            {
                continue;
            }

            foreach (string sub in subFolders)
            {
                string path = string.IsNullOrEmpty(sub)
                    ? Path.Combine(root, fileName)
                    : Path.Combine(root, sub, fileName);

                if (File.Exists(path))
                {
                    var img = LoadFrozenBitmap(path);
                    IconCache[cacheKey] = img;
                    return img;
                }
            }
        }

        IconCache[cacheKey] = null;
        return null;
    }

    private static ImageSource? LoadFrozenBitmap(string path)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }
}