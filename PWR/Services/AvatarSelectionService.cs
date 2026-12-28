using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.IO;
using System.Linq;
using PWR.Database;

namespace PWR.Services
{
    public sealed class AvatarWorkerData
    {
        public int WorkerUid { get; set; }
        public bool IsUserCharacter { get; set; }
        public string Name { get; set; } = string.Empty;
        public string ShortName { get; set; } = string.Empty;
        public string Picture { get; set; } = string.Empty;
        public string PictureFullPath { get; set; } = string.Empty;
        public string Bio { get; set; } = string.Empty;

        public int Age { get; set; }
        public string Gender { get; set; } = "Male";
        public string Nationality { get; set; } = string.Empty;
        public string BasedIn { get; set; } = string.Empty;
        public string Height { get; set; } = string.Empty;
        public string Weight { get; set; } = string.Empty;
        public string Style { get; set; } = string.Empty;
        public int ExperienceYears { get; set; }
        public string Personality { get; set; } = "Professional";

        // Roles
        public bool IsWrestler { get; set; }
        public bool IsOccasional { get; set; }
        public bool IsManager { get; set; }
        public bool IsReferee { get; set; }
        public bool IsPlayByPlay { get; set; }
        public bool IsColour { get; set; }
        public bool IsPersonality { get; set; }
        public bool IsRoadAgent { get; set; }

        // Active Working Areas (11)
        public bool ActiveUsa { get; set; }
        public bool ActiveCanada { get; set; }
        public bool ActiveMexico { get; set; }
        public bool ActiveBritishIsles { get; set; }
        public bool ActiveJapan { get; set; }
        public bool ActiveEurope { get; set; }
        public bool ActiveOceania { get; set; }
        public bool ActiveIndia { get; set; }
        public bool ActiveSouthAmerica { get; set; }
        public bool ActiveAfrica { get; set; }
        public bool ActiveContinentalAsia { get; set; }

        // Business / Booking
        public int BusinessReputation { get; set; }
        public int BookingReputation { get; set; }
        public int BookingSkill { get; set; }

        // Employment / Status / Honours
        public string PrimaryCompany { get; set; } = "Free Agent";
        public string PrimaryRoleLabel { get; set; } = "Wrestler";
        public string AvailabilityText { get; set; } = "Currently available to work (not injured or absent)";
        public string EmploymentStatusText { get; set; } = "Currently a free agent";
        public string HonoursText { get; set; } = "None";

        // Physical Health (0-100)
        public int HeadCondition { get; set; } = 100;
        public int BodyCondition { get; set; } = 100;
        public int ArmsCondition { get; set; } = 100;
        public int LegsCondition { get; set; } = 100;
        public List<string> CurrentInjuries { get; set; } = new();
        public List<string> InjuryHistory { get; set; } = new();

        // Skills (0-100)
        public Dictionary<string, int> Skills { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        // Popularity (Over1..Over72)
        public int[] Popularity { get; set; } = new int[72];

        // Attributes
        public List<string> Attributes { get; set; } = new();

        public string ListSubtitle => $"{PrimaryCompany} • {PrimaryRoleLabel}";

        public string BuildText
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(Height) && !string.IsNullOrWhiteSpace(Weight))
                    return $"{Height}, {Weight}";
                if (!string.IsNullOrWhiteSpace(Height))
                    return Height;
                if (!string.IsNullOrWhiteSpace(Weight))
                    return Weight;
                return "Standard";
            }
        }

        public string ExperienceText => ExperienceYears > 0 ? $"{ExperienceYears} years" : "Rookie";

        public string HeadlineText
        {
            get
            {
                string agePart = Age > 0 ? $"{Age} year old " : string.Empty;
                string genderPart = !string.IsNullOrWhiteSpace(Gender) ? $"{Gender.ToLowerInvariant()} " : string.Empty;
                string natPart = (!string.IsNullOrWhiteSpace(Nationality) && !int.TryParse(Nationality, out _))
                    ? $"{Nationality} "
                    : string.Empty;
                string rolePart = IsWrestler ? "wrestler" : "non-wrestler";
                return $"{Name} is a {agePart}{genderPart}{natPart}{rolePart}".Replace("  ", " ").Trim();
            }
        }

        public string DisplayBio
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(Bio))
                    return Bio;

                string genderWord = Gender.Equals("Female", StringComparison.OrdinalIgnoreCase) ? "female" : "male";
                string roleDesc = IsWrestler ? "wrestler" : "non-wrestler";
                return $"{Name} is a {genderWord} {roleDesc}. {EmploymentStatusText}.";
            }
        }
    }

    public static class AvatarSelectionService
    {
        public static List<AvatarWorkerData> LoadWorkers(string mdbPath, string databaseFolderName)
        {
            AccessDatabaseService.ValidateMdbPath(mdbPath);

            var workers = new Dictionary<int, AvatarWorkerData>();
            var companyNames = new Dictionary<int, string>();
            var companyInitials = new Dictionary<int, string>();
            var injuryNames = new Dictionary<int, string>();

            string connStr = $"Provider=Microsoft.ACE.OLEDB.12.0;Data Source={mdbPath};Persist Security Info=False;";

            using var conn = new OleDbConnection(connStr);
            conn.Open();

            DateTime gameStartDate = ReadGameStartDate(conn);

            // 1. Companies lookup
            TryReadTable(conn, "SELECT FedUID, Name, Initals FROM tblCompany", r =>
            {
                int fedUid = SafeInt(r, "FedUID");
                string name = SafeString(r, "Name");
                string initials = SafeString(r, "Initals");
                if (fedUid > 0)
                {
                    companyNames[fedUid] = string.IsNullOrWhiteSpace(name) ? initials : name;
                    companyInitials[fedUid] = string.IsNullOrWhiteSpace(initials) ? name : initials;
                }
            });

            // 2. Injuries lookup
            TryReadTable(conn, "SELECT UID, InjuryName FROM tblInjury", r =>
            {
                int uid = SafeInt(r, "UID");
                string name = SafeString(r, "InjuryName");
                if (uid > 0 && !string.IsNullOrWhiteSpace(name))
                    injuryNames[uid] = name;
            });

            // 3. Workers (tblWorker)
            TryReadTable(conn, "SELECT * FROM tblWorker", r =>
            {
                if (SafeBool(r, "Deceased"))
                    return;

                int uid = SafeInt(r, "WorkerUID");
                string name = SafeString(r, "Name");
                if (uid <= 0 || string.IsNullOrWhiteSpace(name))
                    return;

                var w = new AvatarWorkerData
                {
                    WorkerUid = uid,
                    IsUserCharacter = SafeBool(r, "User"),
                    Name = name,
                    ShortName = SafeString(r, "Short Name"),
                    Picture = SafeString(r, "Picture"),
                    Gender = MapGender(SafeString(r, "Gender")),
                    Nationality = CleanLookupValue(SafeString(r, "Nationality")),
                    BasedIn = CleanLookupValue(SafeString(r, "BasedIn")),
                    Height = SafeString(r, "WorkerHeight"),
                    Weight = SafeString(r, "WorkerWeight"),
                    Style = CleanLookupValue(SafeString(r, "Style")),
                    IsWrestler = SafeBool(r, "Wrestler"),
                    IsOccasional = SafeBool(r, "Part_Time"),
                    IsManager = SafeBool(r, "Manager"),
                    IsReferee = SafeBool(r, "Referee"),
                    IsPlayByPlay = SafeBool(r, "PlayByPlay"),
                    IsColour = SafeBool(r, "Color"),
                    IsPersonality = SafeBool(r, "Personality"),
                    IsRoadAgent = SafeBool(r, "Producer"),
                    ActiveUsa = SafeBool(r, "USA"),
                    ActiveCanada = SafeBool(r, "Canada"),
                    ActiveMexico = SafeBool(r, "Mexico"),
                    ActiveBritishIsles = SafeBool(r, "UK"),
                    ActiveJapan = SafeBool(r, "Japan"),
                    ActiveEurope = SafeBool(r, "Europe"),
                    ActiveOceania = SafeBool(r, "OZ"),
                    ActiveIndia = SafeBool(r, "India"),
                    ActiveSouthAmerica = SafeBool(r, "SouthAmerica"),
                    ActiveAfrica = SafeBool(r, "Africa"),
                    ActiveContinentalAsia = SafeBool(r, "ContinentalAsia")
                };

                DateTime? born = SafeDate(r, "Born");
                if (born.HasValue && born.Value.Year > 1900)
                    w.Age = Math.Max(16, CalculateYears(born.Value, gameStartDate));

                DateTime? debut = SafeDate(r, "Debut");
                if (debut.HasValue && debut.Value.Year > 1900)
                    w.ExperienceYears = Math.Max(0, CalculateYears(debut.Value, gameStartDate));

                w.PrimaryRoleLabel = ResolvePrimaryRole(w);
                w.PictureFullPath = ResolveWorkerPicturePath(w.Picture, databaseFolderName);
                workers[uid] = w;
            });

            // 4. Bios (tblWorkerBio)
            TryReadTable(conn, "SELECT WorkerUID, Profile FROM tblWorkerBio", r =>
            {
                int uid = SafeInt(r, "WorkerUID");
                if (workers.TryGetValue(uid, out var w))
                    w.Bio = SafeString(r, "Profile");
            });

            // 5. Business & Booking Skills (tblWorkerBusinessSkills)
            TryReadTable(conn, "SELECT WorkerUID, BusinessReputation, BookingReputation, BookingSkill FROM tblWorkerBusinessSkills", r =>
            {
                int uid = SafeInt(r, "WorkerUID");
                if (workers.TryGetValue(uid, out var w))
                {
                    w.BusinessReputation = SafeInt(r, "BusinessReputation");
                    w.BookingReputation = SafeInt(r, "BookingReputation");
                    w.BookingSkill = SafeInt(r, "BookingSkill");
                }
            });

            // 6. Skills (tblWorkerSkills)
            TryReadTable(conn, "SELECT * FROM tblWorkerSkills", r =>
            {
                int uid = SafeInt(r, "WorkerUID");
                if (!workers.TryGetValue(uid, out var w))
                    return;

                string[] cols =
                {
                    "Brawling", "Puroresu", "Hardcore", "Technical", "Aerial", "Flashiness",
                    "Basics", "Psychology", "Safety", "Consistency", "Selling", "Stamina",
                    "Athleticism", "Charisma", "Microphone", "Acting", "StarQuality",
                    "SexAppeal", "Menace", "Announcing", "ColorCommentary", "Refereeing",
                    "Experience", "Reputation", "Respect", "Power", "Toughness", "Resilience"
                };

                foreach (var c in cols)
                    w.Skills[c] = ClampStat(SafeInt(r, c));
            });

            // 7. Physical Health (tblWorkerHealth)
            TryReadTable(conn, "SELECT WorkerUID, HeadCondition, BodyCondition, ArmsCondition, LegsCondition FROM tblWorkerHealth", r =>
            {
                int uid = SafeInt(r, "WorkerUID");
                if (!workers.TryGetValue(uid, out var w))
                    return;

                w.HeadCondition = ClampStat(SafeInt(r, "HeadCondition", 100));
                w.BodyCondition = ClampStat(SafeInt(r, "BodyCondition", 100));
                w.ArmsCondition = ClampStat(SafeInt(r, "ArmsCondition", 100));
                w.LegsCondition = ClampStat(SafeInt(r, "LegsCondition", 100));
            });

            // 8. Popularity (tblWorkerPopularity: Over1..Over72)
            TryReadTable(conn, "SELECT * FROM tblWorkerPopularity", r =>
            {
                int uid = SafeInt(r, "WorkerUID");
                if (!workers.TryGetValue(uid, out var w))
                    return;

                for (int i = 0; i < 72; i++)
                    w.Popularity[i] = ClampStat(SafeInt(r, $"Over{i + 1}"));
            });

            // 9. Attributes (tblAttributes / tblAttribute)
            var attrQuery = TableExists(conn, "tblAttributes")
                ? "SELECT WorkerUID, [Attribute Name], Attribute, Hidden FROM tblAttributes"
                : "SELECT WorkerUID, [Attribute Name], Attribute, Hidden FROM tblAttribute";

            TryReadTable(conn, attrQuery, r =>
            {
                int uid = SafeInt(r, "WorkerUID");
                if (!workers.TryGetValue(uid, out var w))
                    return;

                if (SafeBool(r, "Hidden"))
                    return;

                string attrName = SafeString(r, "Attribute Name");
                if (string.IsNullOrWhiteSpace(attrName))
                    attrName = SafeString(r, "Attribute");

                if (!string.IsNullOrWhiteSpace(attrName) && !w.Attributes.Contains(attrName))
                    w.Attributes.Add(attrName);
            });

            // 10. Contracts (tblContract)
            var contractsByWorker = new Dictionary<int, List<string>>();
            TryReadTable(conn, "SELECT Employee, Employer, ContractType, Exclusive, Touring FROM tblContract", r =>
            {
                int workerUid = SafeInt(r, "Employee");
                int fedUid = SafeInt(r, "Employer");
                if (!workers.TryGetValue(workerUid, out var w) || fedUid <= 0)
                    return;

                string comp = companyInitials.TryGetValue(fedUid, out var init) ? init : $"Company #{fedUid}";
                string cType = MapContractType(SafeString(r, "ContractType"), SafeBool(r, "Exclusive"), SafeBool(r, "Touring"));

                if (!contractsByWorker.TryGetValue(workerUid, out var list))
                {
                    list = new List<string>();
                    contractsByWorker[workerUid] = list;
                }

                list.Add($"{comp} ({cType})");
                if (w.PrimaryCompany == "Free Agent")
                    w.PrimaryCompany = comp;
            });

            foreach (var kv in contractsByWorker)
            {
                if (workers.TryGetValue(kv.Key, out var w))
                    w.EmploymentStatusText = $"Currently employed by {string.Join(", ", kv.Value)}";
            }

            // 11. Company Power Honours (Owner / Head Booker)
            var honoursByWorker = new Dictionary<int, List<string>>();
            TryReadTable(conn, "SELECT FedUID, Owner, HeadBooker FROM tblCompanyPower", r =>
            {
                int fedUid = SafeInt(r, "FedUID");
                int ownerUid = SafeInt(r, "Owner");
                int bookerUid = SafeInt(r, "HeadBooker");
                string comp = companyInitials.TryGetValue(fedUid, out var init) ? init : $"Company #{fedUid}";

                if (ownerUid > 0 && ownerUid == bookerUid)
                    AddHonour(honoursByWorker, ownerUid, $"{comp} (Owner, Booker)");
                else
                {
                    if (ownerUid > 0) AddHonour(honoursByWorker, ownerUid, $"{comp} (Owner)");
                    if (bookerUid > 0) AddHonour(honoursByWorker, bookerUid, $"{comp} (Booker)");
                }
            });

            // 12. Title Holders (tblTitleBelt)
            TryReadTable(conn, "SELECT TitleName, FedUID, Holder1, Holder2, Holder3 FROM tblTitleBelt", r =>
            {
                string title = SafeString(r, "TitleName");
                if (string.IsNullOrWhiteSpace(title)) return;

                foreach (var col in new[] { "Holder1", "Holder2", "Holder3" })
                {
                    int holderUid = SafeInt(r, col);
                    if (holderUid > 0)
                        AddHonour(honoursByWorker, holderUid, title);
                }
            });

            foreach (var kv in honoursByWorker)
            {
                if (workers.TryGetValue(kv.Key, out var w))
                    w.HonoursText = string.Join(" • ", kv.Value.Distinct());
            }

            // 13. Starting Absences (tblStartAway)
            TryReadTable(conn, "SELECT WorkerUID, [Reason Name] FROM tblStartAway", r =>
            {
                int uid = SafeInt(r, "WorkerUID");
                if (workers.TryGetValue(uid, out var w))
                {
                    string reason = SafeString(r, "Reason Name");
                    w.AvailabilityText = string.IsNullOrWhiteSpace(reason)
                        ? "Currently unavailable (absent)"
                        : $"Currently unavailable ({reason})";
                }
            });

            // 14. Starting Injuries (tblStartInjury)
            TryReadTable(conn, "SELECT WorkerUID, InjuryUID, [Record Name], ExpiryDate FROM tblStartInjury", r =>
            {
                int uid = SafeInt(r, "WorkerUID");
                if (!workers.TryGetValue(uid, out var w))
                    return;

                int injuryUid = SafeInt(r, "InjuryUID");
                string injName = injuryNames.TryGetValue(injuryUid, out var mapped)
                    ? mapped
                    : SafeString(r, "Record Name");
                if (string.IsNullOrWhiteSpace(injName))
                    injName = "Active Injury";

                DateTime? expiry = SafeDate(r, "ExpiryDate");
                string line = expiry.HasValue && expiry.Value.Year > 1900
                    ? $"{injName} (until {expiry.Value:dd MMM yyyy})"
                    : injName;

                w.CurrentInjuries.Add(line);
                w.AvailabilityText = $"Currently injured ({injName})";
            });

            // 15. Injury History (tblInjuryHistory)
            TryReadTable(conn, "SELECT WorkerUID, InjuryUID, [Record Name], InjuryDate FROM tblInjuryHistory", r =>
            {
                int uid = SafeInt(r, "WorkerUID");
                if (!workers.TryGetValue(uid, out var w))
                    return;

                int injuryUid = SafeInt(r, "InjuryUID");
                string injName = injuryNames.TryGetValue(injuryUid, out var mapped)
                    ? mapped
                    : SafeString(r, "Record Name");
                if (string.IsNullOrWhiteSpace(injName))
                    injName = "Injury";

                DateTime? dt = SafeDate(r, "InjuryDate");
                string entry = dt.HasValue && dt.Value.Year > 1900
                    ? $"{dt.Value:MMM yyyy} — {injName}"
                    : injName;

                w.InjuryHistory.Add(entry);
            });

            return workers.Values
                .OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static void AddHonour(Dictionary<int, List<string>> map, int uid, string text)
        {
            if (!map.TryGetValue(uid, out var list))
            {
                list = new List<string>();
                map[uid] = list;
            }
            list.Add(text);
        }

        private static DateTime ReadGameStartDate(OleDbConnection conn)
        {
            DateTime fallback = new(2026, 1, 1);
            TryReadTable(conn, "SELECT TOP 1 * FROM tblDatabaseInfo", r =>
            {
                for (int i = 0; i < r.FieldCount; i++)
                {
                    string col = r.GetName(i);
                    if (col.IndexOf("Start", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        col.IndexOf("Date", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var dt = SafeDate(r, col);
                        if (dt.HasValue && dt.Value.Year > 1900)
                            fallback = dt.Value;
                    }
                }
            });
            return fallback;
        }

        internal static string ResolveWorkerPicturePath(string pictureName, string dbFolder)
        {
            if (string.IsNullOrWhiteSpace(pictureName))
                return string.Empty;

            string[] exts = Path.HasExtension(pictureName)
                ? new[] { string.Empty }
                : new[] { ".png", ".jpg", ".jpeg", ".gif" };

            string[] bases =
            {
                Path.Combine(GamePaths.Pictures, dbFolder, "People"),
                Path.Combine(GamePaths.Pictures, "Default", "People"),
                Path.Combine(GamePaths.Pictures, "People")
            };

            foreach (var dir in bases)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var ext in exts)
                {
                    string full = Path.Combine(dir, pictureName + ext);
                    if (File.Exists(full))
                        return full;
                }
            }

            return string.Empty;
        }

        private static string ResolvePrimaryRole(AvatarWorkerData w)
        {
            if (w.IsWrestler) return "Wrestler";
            if (w.IsOccasional) return "Occasional Wrestler";
            if (w.IsManager) return "Manager";
            if (w.IsReferee) return "Referee";
            if (w.IsPlayByPlay) return "Play-By-Play";
            if (w.IsColour) return "Colour Commentator";
            if (w.IsRoadAgent) return "Road Agent";
            if (w.IsPersonality) return "Personality";
            return "Non-Wrestler";
        }

        private static string MapGender(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Male";
            return raw.Trim() switch
            {
                "1" or "M" or "Male" => "Male",
                "2" or "F" or "Female" => "Female",
                _ => int.TryParse(raw, out _) ? "Male" : raw.Trim()
            };
        }

        private static string MapContractType(string raw, bool exclusive, bool touring)
        {
            if (!string.IsNullOrWhiteSpace(raw) && !int.TryParse(raw, out _))
                return raw.Trim();

            if (touring) return "Touring";
            if (exclusive) return "Exclusive Written";
            return raw.Trim() switch
            {
                "1" => "Written",
                "2" => "Handshake, Ongoing",
                "3" => "Pay-Per-Appearance",
                _ => "Contracted"
            };
        }

        private static string CleanLookupValue(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "—";
            return int.TryParse(raw.Trim(), out _) ? "—" : raw.Trim();
        }

        private static int CalculateYears(DateTime from, DateTime to)
        {
            int years = to.Year - from.Year;
            if (to.Month < from.Month || (to.Month == from.Month && to.Day < from.Day))
                years--;
            return years;
        }

        private static int ClampStat(int value) => Math.Max(0, Math.Min(100, value));

        private static bool TableExists(OleDbConnection conn, string tableName)
        {
            try
            {
                using var cmd = new OleDbCommand($"SELECT TOP 1 * FROM [{tableName}]", conn);
                using var r = cmd.ExecuteReader();
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void TryReadTable(OleDbConnection conn, string sql, Action<OleDbDataReader> onRow)
        {
            try
            {
                using var cmd = new OleDbCommand(sql, conn);
                using var reader = cmd.ExecuteReader();
                if (reader == null) return;
                while (reader.Read())
                    onRow(reader);
            }
            catch (Exception ex)
            {
                new DiagnosticLog().Write($"AvatarSelectionService query skipped ({sql})", ex);
            }
        }

        private static int GetOrdinalSafe(OleDbDataReader r, string name)
        {
            try { return r.GetOrdinal(name); }
            catch { return -1; }
        }

        private static string SafeString(OleDbDataReader r, string col)
        {
            int idx = GetOrdinalSafe(r, col);
            if (idx < 0 || r.IsDBNull(idx)) return string.Empty;
            return Convert.ToString(r.GetValue(idx))?.Trim() ?? string.Empty;
        }

        private static int SafeInt(OleDbDataReader r, string col, int defaultValue = 0)
        {
            int idx = GetOrdinalSafe(r, col);
            if (idx < 0 || r.IsDBNull(idx)) return defaultValue;
            try { return Convert.ToInt32(r.GetValue(idx)); }
            catch { return defaultValue; }
        }

        private static bool SafeBool(OleDbDataReader r, string col)
        {
            int idx = GetOrdinalSafe(r, col);
            if (idx < 0 || r.IsDBNull(idx)) return false;
            object val = r.GetValue(idx);
            if (val is bool b) return b;
            if (int.TryParse(Convert.ToString(val), out int n)) return n != 0;
            return string.Equals(Convert.ToString(val), "Yes", StringComparison.OrdinalIgnoreCase)
                || string.Equals(Convert.ToString(val), "True", StringComparison.OrdinalIgnoreCase);
        }

        private static DateTime? SafeDate(OleDbDataReader r, string col)
        {
            int idx = GetOrdinalSafe(r, col);
            if (idx < 0 || r.IsDBNull(idx)) return null;
            object val = r.GetValue(idx);
            if (val is DateTime dt) return dt;
            if (DateTime.TryParse(Convert.ToString(val), out var parsed)) return parsed;
            return null;
        }
    }
}