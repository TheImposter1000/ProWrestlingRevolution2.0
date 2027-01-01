using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels
{
    public sealed class AvatarStatRow
    {
        public string Label { get; set; } = string.Empty;
        public int Value { get; set; }
        public Brush ValueBrush { get; set; } = Brushes.White;
    }

    public sealed class PopularityAreaGroup
    {
        public string AreaName { get; set; } = string.Empty;
        public List<AvatarStatRow> Regions { get; set; } = new();
    }

    public class AvatarSelectionViewModel : ViewModelBase
    {
        private static readonly Brush CyanBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x5B, 0xC0, 0xF8)));
        private static readonly Brush GreenBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80)));
        private static readonly Brush LimeBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x9B, 0xE0, 0x40)));
        private static readonly Brush GoldBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE6, 0xB8, 0x4C)));
        private static readonly Brush OrangeBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xF0, 0x8A, 0x38)));
        private static readonly Brush RedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xD9, 0x4B, 0x4B)));
        private static readonly Brush MutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xAE, 0xB6, 0xC2)));

        private static readonly (string Area, string[] Regions, int StartIndex)[] PopularityLayout =
        {
            ("UNITED STATES", new[]
            {
                "Great Lakes", "Mid Atlantic", "Mid South", "Mid West", "New England",
                "North West", "South East", "South West", "Tri State", "Puerto Rico", "Hawaii"
            }, 0),
            ("CANADA", new[]
            {
                "Alberta", "British Columbia", "Manitoba", "Ontario",
                "Quebec", "Saskatchewan", "The Maritimes"
            }, 11),
            ("MEXICO", new[]
            {
                "Centro", "Noreste", "Noroccidente", "Occidente", "Sur", "Sureste"
            }, 18),
            ("BRITISH ISLES", new[]
            {
                "Midlands", "Northern England", "Southern England", "Ireland", "Scotland", "Wales"
            }, 24),
            ("JAPAN", new[]
            {
                "Chubu", "Chugoku", "Hokkaido", "Kansai", "Kanto", "Kyushu", "Shikoku", "Tohoku"
            }, 30),
            ("EUROPE", new[]
            {
                "Central Europe", "Eastern Europe", "Eastern-Central Europe", "Iberia",
                "Northern Europe", "Southern Europe", "Southern Mediterranean", "Western Europe"
            }, 38),
            ("OCEANIA", new[]
            {
                "New South Wales", "New Zealand", "Queensland", "South Australia",
                "Tasmania", "Victoria", "Western Australia"
            }, 46),
            ("INDIA", new[]
            {
                "Eastern India", "Northern India", "Southern India", "Western India"
            }, 53),
            ("SOUTH AMERICA", new[]
            {
                "Northern South America", "Andean Region", "Brazil", "Southern Cone", "Other South America"
            }, 57),
            ("AFRICA", new[]
            {
                "North Africa", "West Africa", "Central Africa", "East Africa", "Southern Africa"
            }, 62),
            ("CONTINENTAL ASIA", new[]
            {
                "China", "Korea", "Southeast Asia", "Central Asia", "Western Asia"
            }, 67)
        };

        private readonly NewGameSession _session;
        private readonly Action _onBack;
        private readonly Action<NewGameSession, AvatarWorkerData, string> _onAvatarChosen;
        private readonly List<AvatarWorkerData> _allWorkers;

        private PicturePack? _picturePack;
        private bool _picturePackResolved;

        private string _searchText = string.Empty;
        private bool _avatarsOnly = true;
        private string _activeTab = "Status";
        private AvatarWorkerData? _selectedWorker;
        private string _password = string.Empty;
        private ImageSource? _selectedPortrait;

        public ObservableCollection<AvatarWorkerData> FilteredWorkers { get; } = new();

        public ObservableCollection<AvatarStatRow> PrimaryMentalSkills { get; } = new();
        public ObservableCollection<AvatarStatRow> FundamentalPhysicalSkills { get; } = new();
        public ObservableCollection<AvatarStatRow> PerformanceSkills { get; } = new();
        public ObservableCollection<AvatarStatRow> OtherSkills { get; } = new();

        public ObservableCollection<PopularityAreaGroup> PopCol1Areas { get; } = new();
        public ObservableCollection<PopularityAreaGroup> PopCol2Areas { get; } = new();
        public ObservableCollection<PopularityAreaGroup> PopCol3Areas { get; } = new();
        public ObservableCollection<PopularityAreaGroup> PopCol4Areas { get; } = new();

        public ObservableCollection<string> SelectedAttributes { get; } = new();

        public ICommand SelectStatusTabCommand { get; }
        public ICommand SelectSkillsTabCommand { get; }
        public ICommand SelectPopularityTabCommand { get; }
        public ICommand SelectAttributesTabCommand { get; }
        public ICommand ToggleAvatarsOnlyCommand { get; }
        public ICommand SearchCommand { get; }
        public ICommand PreferencesCommand { get; }
        public ICommand BackCommand { get; }
        public ICommand PlayAsCharacterCommand { get; }
        public ICommand TrackProgressCommand { get; }
        public ICommand CompareCommand { get; }
        public ICommand ViewInjuryHistoryCommand { get; }

        public AvatarSelectionViewModel(
            NewGameSession session,
            Action onBack,
            Action<NewGameSession, AvatarWorkerData, string> onAvatarChosen)
            : this(session, onBack, onAvatarChosen, LoadSessionWorkers(session))
        {
        }

        // The designer supplies an in-memory roster; the running game still reads the save MDB.
        protected AvatarSelectionViewModel(
            NewGameSession session,
            Action onBack,
            Action<NewGameSession, AvatarWorkerData, string> onAvatarChosen,
            List<AvatarWorkerData> workers)
        {
            _session = session;
            _onBack = onBack;
            _onAvatarChosen = onAvatarChosen;
            _allWorkers = workers;

            // If DB has no flagged user characters, automatically show all workers
            if (!_allWorkers.Any(w => w.IsUserCharacter))
                _avatarsOnly = false;

            SelectStatusTabCommand = new RelayCommand(() => ActiveTab = "Status");
            SelectSkillsTabCommand = new RelayCommand(() => ActiveTab = "Skills");
            SelectPopularityTabCommand = new RelayCommand(() => ActiveTab = "Popularity");
            SelectAttributesTabCommand = new RelayCommand(() => ActiveTab = "Attributes");

            ToggleAvatarsOnlyCommand = new RelayCommand(() =>
            {
                AvatarsOnly = !AvatarsOnly;
            });

            SearchCommand = new RelayCommand(ApplyFilter);

            PreferencesCommand = new RelayCommand(() =>
            {
                PwrMessageBox.ShowMessage("Preferences", "User preferences can be customized after entering the game world.");
            });

            BackCommand = new RelayCommand(() => _onBack());

            PlayAsCharacterCommand = new RelayCommand(() =>
            {
                if (SelectedWorker == null)
                {
                    PwrMessageBox.ShowMessage("Select Avatar", "Please select a character to play as.");
                    return;
                }
                _onAvatarChosen(_session, SelectedWorker, Password ?? string.Empty);
            });

            TrackProgressCommand = new RelayCommand(() =>
            {
                PwrMessageBox.ShowMessage("Track Progress", "Skill progress tracking becomes available once the save game begins.");
            });

            CompareCommand = new RelayCommand(() =>
            {
                PwrMessageBox.ShowMessage("Compare Workers", "Worker comparison will be available from the in-game roster screen.");
            });

            ViewInjuryHistoryCommand = new RelayCommand(() =>
            {
                if (SelectedWorker == null) return;
                string body = SelectedWorker.InjuryHistory.Count > 0
                    ? string.Join(Environment.NewLine, SelectedWorker.InjuryHistory)
                    : $"{SelectedWorker.Name} has no recorded injury history.";
                PwrMessageBox.ShowMessage($"{SelectedWorker.Name} — Injury History", body);
            });

            ApplyFilter();
        }

        private static List<AvatarWorkerData> LoadSessionWorkers(NewGameSession session)
        {
            var databaseFolderName = Path.GetFileName(Path.TrimEndingDirectorySeparator(session.SourceDatabaseFolder));
            return AvatarSelectionService.LoadWorkers(SaveDatabase.ValidateSession(session), databaseFolderName);
        }

        public ImageSource? CurrentBackground =>
            IsStatusTab
                ? SkinAssets.NewGameAvatarSelectionStatusBackground
                : SkinAssets.AvatarSelectionBlankBackground;

        // Active-area full-color flag overlays
        public ImageSource? FlagUsaImage => SkinAssets.GetFlagImage("Flag_USA.png");
        public ImageSource? FlagCanadaImage => SkinAssets.GetFlagImage("Flag_Canada.png");
        public ImageSource? FlagMexicoImage => SkinAssets.GetFlagImage("Flag_Mexico.png");
        public ImageSource? FlagBritishIslesImage => SkinAssets.GetFlagImage("Flag_BritishIsles.png");
        public ImageSource? FlagJapanImage => SkinAssets.GetFlagImage("Flag_Japan.png");
        public ImageSource? FlagEuropeImage => SkinAssets.GetFlagImage("Flag_Europe.png");
        public ImageSource? FlagOceaniaImage => SkinAssets.GetFlagImage("Flag_Oceania.png");
        public ImageSource? FlagIndiaImage => SkinAssets.GetFlagImage("Flag_India.png");
        public ImageSource? FlagSouthAmericaImage => SkinAssets.GetFlagImage("Flag_SouthAmerica.png");
        public ImageSource? FlagAfricaImage => SkinAssets.GetFlagImage("Flag_Africa.png");
        public ImageSource? FlagContinentalAsiaImage => SkinAssets.GetFlagImage("Flag_ContinentalAsia.png");

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (Set(ref _searchText, value))
                    ApplyFilter();
            }
        }

        public bool AvatarsOnly
        {
            get => _avatarsOnly;
            set
            {
                if (Set(ref _avatarsOnly, value))
                {
                    OnPropertyChanged(nameof(AvatarsToggleButtonText));
                    ApplyFilter();
                }
            }
        }

        public string AvatarsToggleButtonText => AvatarsOnly ? "Avatars Only" : "All Characters";

        public string WorkerCountText =>
            AvatarsOnly
                ? $"Showing {FilteredWorkers.Count} avatars"
                : $"Showing {FilteredWorkers.Count} workers";

        public string ActiveTab
        {
            get => _activeTab;
            set
            {
                if (Set(ref _activeTab, value))
                {
                    OnPropertyChanged(nameof(IsStatusTab));
                    OnPropertyChanged(nameof(IsSkillsTab));
                    OnPropertyChanged(nameof(IsPopularityTab));
                    OnPropertyChanged(nameof(IsAttributesTab));
                    OnPropertyChanged(nameof(CurrentBackground));
                }
            }
        }

        public bool IsStatusTab => ActiveTab == "Status";
        public bool IsSkillsTab => ActiveTab == "Skills";
        public bool IsPopularityTab => ActiveTab == "Popularity";
        public bool IsAttributesTab => ActiveTab == "Attributes";

        public string Password
        {
            get => _password;
            set => Set(ref _password, value);
        }

        public ImageSource? SelectedPortrait
        {
            get => _selectedPortrait;
            private set => Set(ref _selectedPortrait, value);
        }

        public AvatarWorkerData? SelectedWorker
        {
            get => _selectedWorker;
            set
            {
                if (Set(ref _selectedWorker, value))
                    RefreshSelectedWorkerDetails();
            }
        }

        // Body Health properties for Skills tab
        public int HeadCondition => SelectedWorker?.HeadCondition ?? 100;
        public int BodyCondition => SelectedWorker?.BodyCondition ?? 100;
        public int ArmsCondition => SelectedWorker?.ArmsCondition ?? 100;
        public int LegsCondition => SelectedWorker?.LegsCondition ?? 100;

        public string HeadConditionText => $"{HeadCondition}%";
        public string BodyConditionText => $"{BodyCondition}%";
        public string ArmsConditionText => $"{ArmsCondition}%";
        public string LegsConditionText => $"{LegsCondition}%";

        public Brush HeadConditionBrush => GetHealthBrush(HeadCondition);
        public Brush BodyConditionBrush => GetHealthBrush(BodyCondition);
        public Brush ArmsConditionBrush => GetHealthBrush(ArmsCondition);
        public Brush LegsConditionBrush => GetHealthBrush(LegsCondition);

        public ImageSource? HeadHealthImage => SkinAssets.GetBodyHealthPartImage("Head", GetHealthColorName(HeadCondition));
        public ImageSource? BodyHealthImage => SkinAssets.GetBodyHealthPartImage("Body", GetHealthColorName(BodyCondition));
        public ImageSource? ArmsHealthImage => SkinAssets.GetBodyHealthPartImage("Arms", GetHealthColorName(ArmsCondition));
        public ImageSource? LegsHealthImage => SkinAssets.GetBodyHealthPartImage("Legs", GetHealthColorName(LegsCondition));

        public string HealthSummaryText
        {
            get
            {
                if (SelectedWorker == null) return string.Empty;
                int min = Math.Min(Math.Min(HeadCondition, BodyCondition), Math.Min(ArmsCondition, LegsCondition));
                string poss = SelectedWorker.Gender.Equals("Female", StringComparison.OrdinalIgnoreCase) ? "her" : "his";

                if (min >= 90)
                    return $"{SelectedWorker.Name} is considered to have excellent physical health. It does not have any negative impact upon {poss} ability to perform.";
                if (min >= 75)
                    return $"{SelectedWorker.Name} is in good physical health with only minor wear and tear.";
                if (min >= 55)
                    return $"{SelectedWorker.Name} is showing noticeable physical wear that may gradually affect {poss} performance.";
                return $"{SelectedWorker.Name} has significant physical wear and tear that negatively impacts {poss} in-ring performance.";
            }
        }

        public string FatigueText
        {
            get
            {
                if (SelectedWorker == null) return string.Empty;
                string subj = SelectedWorker.Gender.Equals("Female", StringComparison.OrdinalIgnoreCase) ? "she" : "he";
                return $"At the moment {subj} is not fatigued at all.";
            }
        }

        public string CurrentInjuriesText
        {
            get
            {
                if (SelectedWorker == null) return string.Empty;
                if (SelectedWorker.CurrentInjuries.Count == 0)
                    return $"{SelectedWorker.Name} does not currently have any injuries.";
                return string.Join(Environment.NewLine, SelectedWorker.CurrentInjuries);
            }
        }

        public bool HasAttributes => SelectedAttributes.Count > 0;

        private void ApplyFilter()
        {
            string query = (SearchText ?? string.Empty).Trim();
            IEnumerable<AvatarWorkerData> source = _avatarsOnly
                ? _allWorkers.Where(w => w.IsUserCharacter)
                : _allWorkers;

            if (!string.IsNullOrEmpty(query))
            {
                source = source.Where(w =>
                    w.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    w.PrimaryCompany.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            var list = source.ToList();
            FilteredWorkers.Clear();
            foreach (var w in list)
                FilteredWorkers.Add(w);

            OnPropertyChanged(nameof(WorkerCountText));

            if (SelectedWorker == null || !FilteredWorkers.Contains(SelectedWorker))
                SelectedWorker = FilteredWorkers.FirstOrDefault();
        }

        private void RefreshSelectedWorkerDetails()
        {
            PrimaryMentalSkills.Clear();
            FundamentalPhysicalSkills.Clear();
            PerformanceSkills.Clear();
            OtherSkills.Clear();

            PopCol1Areas.Clear();
            PopCol2Areas.Clear();
            PopCol3Areas.Clear();
            PopCol4Areas.Clear();

            SelectedAttributes.Clear();

            var w = SelectedWorker;
            SelectedPortrait = LoadCompositedPortrait(w);

            if (w != null)
            {
                int S(string key) => w.Skills.TryGetValue(key, out int v) ? v : 0;

                // Card 1: Primary & Mental
                AddSkill(PrimaryMentalSkills, "Brawling", S("Brawling"));
                AddSkill(PrimaryMentalSkills, "Puroresu", S("Puroresu"));
                AddSkill(PrimaryMentalSkills, "Hardcore", S("Hardcore"));
                AddSkill(PrimaryMentalSkills, "Technical", S("Technical"));
                AddSkill(PrimaryMentalSkills, "Aerial", S("Aerial"));
                AddSkill(PrimaryMentalSkills, "Flashiness", S("Flashiness"));
                AddSkill(PrimaryMentalSkills, "Psychology", S("Psychology"));
                AddSkill(PrimaryMentalSkills, "Experience", S("Experience"));
                AddSkill(PrimaryMentalSkills, "Respect", S("Respect"));
                AddSkill(PrimaryMentalSkills, "Reputation", S("Reputation"));

                // Card 2: Fundamental & Physical
                AddSkill(FundamentalPhysicalSkills, "Basics", S("Basics"));
                AddSkill(FundamentalPhysicalSkills, "Selling", S("Selling"));
                AddSkill(FundamentalPhysicalSkills, "Consistency", S("Consistency"));
                AddSkill(FundamentalPhysicalSkills, "Safety", S("Safety"));
                AddSkill(FundamentalPhysicalSkills, "Stamina", S("Stamina"));
                AddSkill(FundamentalPhysicalSkills, "Athleticism", S("Athleticism"));
                AddSkill(FundamentalPhysicalSkills, "Power", S("Power"));
                AddSkill(FundamentalPhysicalSkills, "Toughness", S("Toughness"));
                AddSkill(FundamentalPhysicalSkills, "Resilience", S("Resilience"));

                // Card 3: Performance
                AddSkill(PerformanceSkills, "Charisma", S("Charisma"));
                AddSkill(PerformanceSkills, "Microphone", S("Microphone"));
                AddSkill(PerformanceSkills, "Acting", S("Acting"));
                AddSkill(PerformanceSkills, "Star Quality", S("StarQuality"));
                AddSkill(PerformanceSkills, "Sex Appeal", S("SexAppeal"));
                AddSkill(PerformanceSkills, "Menace", S("Menace"));

                // Card 4: Other
                AddSkill(OtherSkills, "Play By Play", S("Announcing"));
                AddSkill(OtherSkills, "Colour", S("ColorCommentary"));
                AddSkill(OtherSkills, "Refereeing", S("Refereeing"));
                AddSkill(OtherSkills, "Business Reputation", w.BusinessReputation);
                AddSkill(OtherSkills, "Booking Reputation", w.BookingReputation);
                AddSkill(OtherSkills, "Booking Skill", w.BookingSkill);

                // Popularity 4-column layout (matches mockup)
                var groups = PopularityLayout.ToDictionary(
                    x => x.Area,
                    x => new PopularityAreaGroup
                    {
                        AreaName = x.Area,
                        Regions = x.Regions.Select((regionName, offset) =>
                        {
                            int val = (x.StartIndex + offset) < w.Popularity.Length
                                ? w.Popularity[x.StartIndex + offset]
                                : 0;
                            return new AvatarStatRow
                            {
                                Label = regionName,
                                Value = val,
                                ValueBrush = GetPopularityBrush(val)
                            };
                        }).ToList()
                    });

                // Col 1: USA, Canada
                PopCol1Areas.Add(groups["UNITED STATES"]);
                PopCol1Areas.Add(groups["CANADA"]);

                // Col 2: Mexico, British Isles, Europe
                PopCol2Areas.Add(groups["MEXICO"]);
                PopCol2Areas.Add(groups["BRITISH ISLES"]);
                PopCol2Areas.Add(groups["EUROPE"]);

                // Col 3: Japan, India, Oceania
                PopCol3Areas.Add(groups["JAPAN"]);
                PopCol3Areas.Add(groups["INDIA"]);
                PopCol3Areas.Add(groups["OCEANIA"]);

                // Col 4: South America, Africa, Continental Asia
                PopCol4Areas.Add(groups["SOUTH AMERICA"]);
                PopCol4Areas.Add(groups["AFRICA"]);
                PopCol4Areas.Add(groups["CONTINENTAL ASIA"]);

                foreach (var attr in w.Attributes)
                    SelectedAttributes.Add(attr);
            }

            OnPropertyChanged(nameof(HeadCondition));
            OnPropertyChanged(nameof(BodyCondition));
            OnPropertyChanged(nameof(ArmsCondition));
            OnPropertyChanged(nameof(LegsCondition));
            OnPropertyChanged(nameof(HeadConditionText));
            OnPropertyChanged(nameof(BodyConditionText));
            OnPropertyChanged(nameof(ArmsConditionText));
            OnPropertyChanged(nameof(LegsConditionText));
            OnPropertyChanged(nameof(HeadConditionBrush));
            OnPropertyChanged(nameof(BodyConditionBrush));
            OnPropertyChanged(nameof(ArmsConditionBrush));
            OnPropertyChanged(nameof(LegsConditionBrush));
            OnPropertyChanged(nameof(HeadHealthImage));
            OnPropertyChanged(nameof(BodyHealthImage));
            OnPropertyChanged(nameof(ArmsHealthImage));
            OnPropertyChanged(nameof(LegsHealthImage));
            OnPropertyChanged(nameof(HealthSummaryText));
            OnPropertyChanged(nameof(FatigueText));
            OnPropertyChanged(nameof(CurrentInjuriesText));
            OnPropertyChanged(nameof(HasAttributes));
        }

        private PicturePack? ResolvePicturePack(string? portraitPath)
        {
            if (_picturePackResolved)
                return _picturePack;

            _picturePackResolved = true;

            try
            {
                if (_session != null && !string.IsNullOrWhiteSpace(_session.SourceDatabaseFolder))
                {
                    try
                    {
                        _picturePack = PicturePack.ForDatabase(SaveDatabase.ValidateSession(_session));
                        return _picturePack;
                    }
                    catch
                    {
                        var dbFolder = Path.GetFileName(Path.TrimEndingDirectorySeparator(_session.SourceDatabaseFolder));
                        if (!string.IsNullOrWhiteSpace(dbFolder))
                        {
                            _picturePack = new PicturePack(dbFolder);
                            return _picturePack;
                        }
                    }
                }
            }
            catch
            {
                // Designer or unavailable session; fall back to inferring from portrait path.
            }

            if (!string.IsNullOrWhiteSpace(portraitPath))
            {
                try
                {
                    var dir = Path.GetDirectoryName(portraitPath);
                    var packDir = dir != null ? Directory.GetParent(dir) : null;
                    if (packDir != null && !string.IsNullOrWhiteSpace(packDir.Name))
                        _picturePack = new PicturePack(packDir.Name);
                }
                catch
                {
                    _picturePack = null;
                }
            }

            return _picturePack;
        }

        private ImageSource? LoadWorkerBackdrop(AvatarWorkerData? worker)
        {
            var company = worker?.PrimaryCompany?.Trim();
            bool hasCompany = !string.IsNullOrWhiteSpace(company)
                && !company.Equals("Unemployed", StringComparison.OrdinalIgnoreCase)
                && !company.Equals("Free Agent", StringComparison.OrdinalIgnoreCase)
                && !company.Equals("None", StringComparison.OrdinalIgnoreCase)
                && company != "-" && company != "—";

            var pack = ResolvePicturePack(worker?.PictureFullPath);
            if (pack != null && hasCompany)
                return pack.LoadBackdrop(company);

            return SkinAssets.NoBackdrop;
        }

        private ImageSource? LoadCompositedPortrait(AvatarWorkerData? worker)
        {
            var portrait = LoadPortrait(worker?.PictureFullPath);
            var backdrop = LoadWorkerBackdrop(worker);
            return CompositePortraitWithBackdrop(portrait, backdrop);
        }

        private static ImageSource? CompositePortraitWithBackdrop(ImageSource? portrait, ImageSource? backdrop)
        {
            if (portrait is null) return null;
            if (backdrop is null) return portrait;

            try
            {
                const int size = 300;
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    var destRect = new Rect(0, 0, size, size);
                    dc.PushClip(new RectangleGeometry(destRect));

                    var bw = backdrop.Width;
                    var bh = backdrop.Height;
                    if (bw > 0 && bh > 0)
                    {
                        var scale = Math.Max(size / bw, size / bh);
                        var drawW = bw * scale;
                        var drawH = bh * scale;
                        dc.DrawImage(backdrop, new Rect((size - drawW) / 2.0, (size - drawH) / 2.0, drawW, drawH));
                    }
                    else
                    {
                        dc.DrawImage(backdrop, destRect);
                    }

                    var pw = portrait.Width;
                    var ph = portrait.Height;
                    if (pw > 0 && ph > 0)
                    {
                        var scale = Math.Max(size / pw, size / ph);
                        var drawW = pw * scale;
                        var drawH = ph * scale;
                        dc.DrawImage(portrait, new Rect((size - drawW) / 2.0, (size - drawH) / 2.0, drawW, drawH));
                    }
                    else
                    {
                        dc.DrawImage(portrait, destRect);
                    }

                    dc.Pop();
                }

                var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(visual);
                rtb.Freeze();
                return rtb;
            }
            catch
            {
                return portrait;
            }
        }

        private static void AddSkill(ObservableCollection<AvatarStatRow> target, string label, int value)
        {
            target.Add(new AvatarStatRow
            {
                Label = label,
                Value = value,
                ValueBrush = GetSkillBrush(value)
            });
        }

        private static Brush GetSkillBrush(int v)
        {
            if (v >= 80) return CyanBrush;
            if (v >= 65) return GreenBrush;
            if (v >= 45) return GoldBrush;
            if (v >= 25) return OrangeBrush;
            return RedBrush;
        }

        private static Brush GetPopularityBrush(int v)
        {
            if (v >= 75) return CyanBrush;
            if (v >= 50) return GreenBrush;
            if (v >= 36) return GoldBrush;
            return MutedBrush;
        }

        private static string GetHealthColorName(int pct)
        {
            if (pct >= 90) return "Green";
            if (pct >= 75) return "Lime";
            if (pct >= 55) return "Yellow";
            if (pct >= 35) return "Orange";
            if (pct > 0) return "Red";
            return "White";
        }

        private static Brush GetHealthBrush(int pct)
        {
            if (pct >= 90) return GreenBrush;
            if (pct >= 75) return LimeBrush;
            if (pct >= 55) return GoldBrush;
            if (pct >= 35) return OrangeBrush;
            if (pct > 0) return RedBrush;
            return MutedBrush;
        }

        private static ImageSource? LoadPortrait(string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return SkinAssets.Placeholder;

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
                return SkinAssets.Placeholder;
            }
        }

        private static Brush Freeze(SolidColorBrush b)
        {
            b.Freeze();
            return b;
        }
    }
}