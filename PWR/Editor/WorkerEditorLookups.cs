// PWR WORKER EDITOR LOOKUPS
// Project-owned values. These are NOT TEW import/conversion mappings.
// Based on the PWR Developer Translation Guide and the finalized PWR worker decisions.
// Save as WorkerEditorLookups.cs in the ProWrestlingRevolution project.
// This file does not alter any Microsoft Access database schema or data.
// Field names in GetOptions are matched to the uploaded PRWDefault(1).mdb snapshot.
// GameStatus and InRingStatus are planned NEW fields, not yet present in that snapshot.

using System;
using System.Collections.Generic;
using System.Linq;

namespace PWR.Editor;

public sealed class WorkerOption
{
    // Nullable so that Mask = null means No Mask.
    public int? Code { get; }
    public string Label { get; }

    public WorkerOption(int? code, string label)
    {
        Code = code;
        Label = label ?? throw new ArgumentNullException(nameof(label));
    }

    public override string ToString() => Label;
}

public readonly struct WorkerNumericRange
{
    public int Minimum { get; }
    public int Maximum { get; }

    public WorkerNumericRange(int minimum, int maximum)
    {
        Minimum = minimum;
        Maximum = maximum;
    }
}

public static class WorkerEditorLookups
{

    public static IReadOnlyList<WorkerOption> Gender { get; } = Create(
        (1, "Male"),
        (2, "Transgender Male"),
        (3, "Non-binary AMAB"),
        (4, "Other Male"),
        (5, "Female"),
        (6, "Transgender Female"),
        (7, "Non-binary AFAB"),
        (8, "Other Female")
    );

    public static IReadOnlyList<WorkerOption> Pronouns { get; } = Create(
        (1, "He-Him"),
        (2, "She-Her"),
        (3, "They-Them"),
        (4, "He-Them"),
        (5, "She-Them")
    );

    public static IReadOnlyList<WorkerOption> Sexuality { get; } = Create(
        (1, "Heterosexual"),
        (2, "Homosexual"),
        (3, "Bisexual"),
        (4, "Asexual"),
        (5, "Pansexual")
    );

    public static IReadOnlyList<WorkerOption> CompetesAgainst { get; } = Create(
        (1, "Any"),
        (2, "Men's Division Only"),
        (3, "Women's Division Only"),
        (4, "Primarily Men's Division"),
        (5, "Primarily Women's Division")
    );

    public static IReadOnlyList<WorkerOption> Relationship { get; } = Create(
        (1, "No Relationship"),
        (2, "Dating"),
        (3, "Engaged"),
        (4, "Married")
    );

    // Original eight codes 0..7 plus PWR additions 101..107.
    public static IReadOnlyList<WorkerOption> BodyType { get; } = Create(
        (0, "Average"),
        (1, "Skinny"),
        (2, "Toned"),
        (3, "Muscular"),
        (4, "Ripped"),
        (5, "Flabby"),
        (6, "Bulky"),
        (7, "Obese"),
        (101, "Lean"),
        (102, "Athletic"),
        (103, "Stocky"),
        (104, "Curvy"),
        (105, "Plus Size"),
        (106, "Defined"),
        (107, "Heavyset")
    );

    public static IReadOnlyList<WorkerOption> Race { get; } = Create(
        (1, "White"),
        (2, "Black"),
        (3, "Asian"),
        (4, "Hispanic"),
        (5, "Native American"),
        (6, "Middle Eastern"),
        (7, "South Asian"),
        (8, "Pacific"),
        (9, "Other")
    );

    public static IReadOnlyList<WorkerOption> Nationality { get; } = Create(
        (1, "Afghan"),
        (2, "Albanian"),
        (3, "Algerian"),
        (4, "American"),
        (5, "American Samoan"),
        (6, "Andorran"),
        (7, "Angolan"),
        (8, "Anguillian"),
        (9, "Antiguan"),
        (10, "Argentinian"),
        (11, "Armenian"),
        (12, "Aruban"),
        (13, "Australian"),
        (14, "Austrian"),
        (15, "Azerbaijani"),
        (16, "Bahamian"),
        (17, "Bahraini"),
        (18, "Bangladeshi"),
        (19, "Barbadian"),
        (20, "Basotho"),
        (21, "Belarusian"),
        (22, "Belgian"),
        (23, "Belizean"),
        (24, "Beninese"),
        (25, "Bhutanese"),
        (26, "Bolivian"),
        (27, "Bosnian"),
        (28, "Brazilian"),
        (29, "Bruneian"),
        (30, "Bulgarian"),
        (31, "Burkinabe"),
        (32, "Burmese"),
        (33, "Burundian"),
        (34, "Cambodian"),
        (35, "Cameroonian"),
        (36, "Canadian"),
        (37, "Cape Verdean"),
        (38, "Caymanian"),
        (39, "Central African"),
        (40, "Chadian"),
        (41, "Chilean"),
        (42, "Chinese"),
        (43, "Colombian"),
        (44, "Congolese"),
        (45, "Cook Islander"),
        (46, "Costa Rican"),
        (47, "Croatian"),
        (48, "Cuban"),
        (49, "Cypriot"),
        (50, "Czech"),
        (51, "Dagestani"),
        (52, "Danish"),
        (53, "Djiboutian"),
        (54, "Dominican"),
        (55, "Dutch"),
        (56, "Ecuadorian"),
        (57, "Egyptian"),
        (58, "Emirati"),
        (59, "English"),
        (60, "Eritrean"),
        (61, "Estonian"),
        (62, "Ethiopian"),
        (63, "Fijian"),
        (64, "Filipino"),
        (65, "Finnish"),
        (66, "French"),
        (67, "Gabonese"),
        (68, "Gambian"),
        (69, "Georgian"),
        (70, "German"),
        (71, "Ghanaian"),
        (72, "Greek"),
        (73, "Grenadian"),
        (74, "Guadeloupean"),
        (75, "Guamanian"),
        (76, "Guatemalan"),
        (77, "Guinean"),
        (78, "Guyanese"),
        (79, "Haitian"),
        (80, "Hawaiian"),
        (81, "Honduran"),
        (82, "Hong Konger"),
        (83, "Hungarian"),
        (84, "Icelandic"),
        (85, "Indian"),
        (86, "Indonesian"),
        (87, "Iranian"),
        (88, "Iraqi"),
        (89, "Irish"),
        (90, "Israeli"),
        (91, "Italian"),
        (92, "Ivorian"),
        (93, "Jamaican"),
        (94, "Japanese"),
        (95, "Jordanian"),
        (96, "Kazakh"),
        (97, "Kenyan"),
        (98, "Kittitian"),
        (99, "Kosovan"),
        (100, "Kuwaiti"),
        (101, "Kyrgyz"),
        (102, "Laotian"),
        (103, "Latvian"),
        (104, "Lebanese"),
        (105, "Liberian"),
        (106, "Libyan"),
        (107, "Liechtensteiner"),
        (108, "Lithuanian"),
        (109, "Luxembourger"),
        (110, "Macedonian"),
        (111, "Malagasy"),
        (112, "Malawian"),
        (113, "Malaysian"),
        (114, "Maldivian"),
        (115, "Malinese"),
        (116, "Maltese"),
        (117, "Martinican"),
        (118, "Mauritian"),
        (119, "Mexican"),
        (120, "Moldovan"),
        (121, "Monegasque"),
        (122, "Mongolian"),
        (123, "Montenegrin"),
        (124, "Montserratian"),
        (125, "Moroccan"),
        (126, "Motswanan"),
        (127, "Mozambican"),
        (128, "Namibian"),
        (129, "Nepalese"),
        (130, "Nevisian"),
        (131, "New Zealander"),
        (132, "Nicaraguan"),
        (133, "Nigerian"),
        (134, "North Korean"),
        (135, "Northern Irish"),
        (136, "Norwegian"),
        (137, "Omani"),
        (138, "Pakistani"),
        (139, "Palestinian"),
        (140, "Panamanian"),
        (141, "Papua New Guinean"),
        (142, "Paraguayan"),
        (143, "Peruvian"),
        (144, "Polish"),
        (145, "Portuguese"),
        (146, "Puerto Rican"),
        (147, "Qatari"),
        (148, "Romanian"),
        (149, "Russian"),
        (150, "Rwandan"),
        (151, "Saint Lucian"),
        (152, "Saint Martiner"),
        (153, "Salvadoran"),
        (154, "Sammarinese"),
        (155, "Samoan"),
        (156, "Saudi"),
        (157, "Scottish"),
        (158, "Senegalese"),
        (159, "Serbian"),
        (160, "Sierra Leonean"),
        (161, "Singaporean"),
        (162, "Slovakian"),
        (163, "Slovenian"),
        (164, "Somali"),
        (165, "South African"),
        (166, "South Korean"),
        (167, "Spanish"),
        (168, "Sri Lankan"),
        (169, "Sudanese"),
        (170, "Surinamese"),
        (171, "Swazi"),
        (172, "Swedish"),
        (173, "Swiss"),
        (174, "Syrian"),
        (175, "Taiwanese"),
        (176, "Tajik"),
        (177, "Tanzanian"),
        (178, "Thai"),
        (179, "Timorese"),
        (180, "Tobagonian"),
        (181, "Togolese"),
        (182, "Tongan"),
        (183, "Trinidadian"),
        (184, "Tunisian"),
        (185, "Turkish"),
        (186, "Turkmen"),
        (187, "Tuvaluan"),
        (188, "Ugandan"),
        (189, "Ukrainian"),
        (190, "Uruguayan"),
        (191, "Uzbek"),
        (192, "Vanuatuan"),
        (193, "Venezuelan"),
        (194, "Vietnamese"),
        (195, "Vincentian"),
        (196, "Virgin Islander"),
        (197, "Welsh"),
        (198, "Yemeni"),
        (199, "Zambian"),
        (200, "Zimbabwean")
    );

    public static IReadOnlyList<WorkerOption> BasedIn { get; } = Create(
        (1, "USA"),
        (2, "Canada"),
        (3, "Mexico"),
        (4, "British Isles"),
        (5, "Europe"),
        (6, "Japan"),
        (7, "India"),
        (8, "Oceania"),
        (9, "Great Lakes"),
        (10, "Mid Atlantic"),
        (11, "Mid South"),
        (12, "Mid West"),
        (13, "New England"),
        (14, "North West"),
        (15, "South East"),
        (16, "South West"),
        (17, "Tri State"),
        (18, "Puerto Rico"),
        (19, "Hawaii"),
        (20, "Alberta"),
        (21, "British Columbia"),
        (22, "Manitoba"),
        (23, "Ontario"),
        (24, "Quebec"),
        (25, "Saskatchewan"),
        (26, "The Maritimes"),
        (27, "Centro"),
        (28, "Noreste"),
        (29, "Noroccidente"),
        (30, "Occidente"),
        (31, "Sur"),
        (32, "Sureste"),
        (33, "Midlands"),
        (34, "Northern England"),
        (35, "Southern England"),
        (36, "Ireland"),
        (37, "Scotland"),
        (38, "Wales"),
        (39, "Central Europe"),
        (40, "Eastern Europe"),
        (41, "Eastern Central Europe"),
        (42, "Iberia"),
        (43, "Northern Europe"),
        (44, "Southern Europe"),
        (45, "Southern Mediterranean"),
        (46, "Western Europe"),
        (47, "Chubu"),
        (48, "Chugoku"),
        (49, "Hokkaido"),
        (50, "Kansai"),
        (51, "Kanto"),
        (52, "Kyushu"),
        (53, "Shikoku"),
        (54, "Tohoku"),
        (55, "Eastern India"),
        (56, "Northern India"),
        (57, "Southern India"),
        (58, "Western India"),
        (59, "New South Wales"),
        (60, "New Zealand"),
        (61, "Queensland"),
        (62, "South Australia"),
        (63, "Tasmania"),
        (64, "Victoria"),
        (65, "Western Australia")
    );

    public static IReadOnlyList<WorkerOption> Style { get; } = Create(
        (1, "Regular"),
        (2, "Entertainer"),
        (3, "Comedy"),
        (4, "Powerhouse"),
        (5, "Impactful"),
        (6, "Striker"),
        (7, "Brawler"),
        (8, "Hardcore"),
        (9, "Psychopath"),
        (10, "Luchador"),
        (11, "High Flyer"),
        (12, "Technician"),
        (13, "Technician Flyer"),
        (14, "Technician Striker"),
        (15, "Daredevil"),
        (16, "MMA Crossover")
    );

    public static IReadOnlyList<WorkerOption> LoyaltyType { get; } = Create(
        (0, "None"),
        (1, "Normal"),
        (2, "True Born"),
        (3, "Professional"),
        (4, "Personal")
    );

    public static IReadOnlyList<WorkerOption> GimmickBasis { get; } = Create(
        (1, "Badass"),
        (2, "Comedy"),
        (3, "Dominant"),
        (4, "Gimmicky"),
        (5, "Legitimate"),
        (6, "Mysterious"),
        (7, "Offbeat"),
        (8, "Realistic"),
        (9, "Standard"),
        (10, "Swagger"),
        (11, "Weasely"),
        (12, "Cartoonish"),
        (13, "Occult"),
        (14, "Unstable"),
        (15, "Underdog")
    );

    public static IReadOnlyList<WorkerOption> GameStatus { get; } = Create(
        (1, "Active"),
        (2, "Left the Business"),
        (3, "Deceased")
    );

    public static IReadOnlyList<WorkerOption> InRingStatus { get; } = Create(
        (1, "Active"),
        (2, "Retired"),
        (3, "Not a Wrestler")
    );

    public static IReadOnlyList<WorkerOption> LanguageProficiency { get; } = Create(
        (0, "No Proficiency"),
        (1, "Basic"),
        (2, "Conversational"),
        (3, "Intermediate"),
        (4, "Fluent"),
        (5, "Native")
    );

    // Mask 0 is New, not No Mask. No Mask is a NULL database value.
    public static IReadOnlyList<WorkerOption> Hair { get; } = Create((0,"No"),(1,"Yes"));

    public static IReadOnlyList<WorkerOption> Mask { get; } = Array.AsReadOnly(new[]
    {
        new WorkerOption(null, "No Mask"),
        new WorkerOption(0, "New"),
        new WorkerOption(1, "Weak"),
        new WorkerOption(2, "Medium"),
        new WorkerOption(3, "Great"),
        new WorkerOption(4, "Legendary")
    });

    // A single dropdown from 3'0" (36 inches) to 8'0" (96 inches).
    // WorkerHeight stores total inches, NOT a TEW-specific height code.
    public static IReadOnlyList<WorkerOption> WorkerHeight { get; } = HeightRange(36, 96);

    // 0 = Random, otherwise the Byte stores the actual selected age in years.
    public static IReadOnlyList<WorkerOption> MaturityAges { get; } = AgeRange(16, 35);
    public static IReadOnlyList<WorkerOption> DeclineAges { get; } = AgeRange(30, 65);
    public static IReadOnlyList<WorkerOption> RelevancyAges { get; } = AgeRange(35, 75);
    public static IReadOnlyList<WorkerOption> RetirementAges { get; } = AgeRange(30, 80);

    // One combined Byte (CareerGoals), not a goal field plus a separate level field.
    // None/Unspecified = 0; Fame level 1=1 ... Leadership level 3=39.
    public static IReadOnlyList<WorkerOption> CareerGoals { get; } = MakeCareerGoals();

    // PWR Celebrity Status is a Byte-coded category (1..5).
    // Keep the existing Famous field key and UI binding until the PWR
    // database schema specifies otherwise.
    public static IReadOnlyList<WorkerOption> Famous { get; } = Create(
        (1, "No Celebrity"),
        (2, "D-List"),
        (3, "C-List"),
        (4, "B-List"),
        (5, "A-List")
    );

    // Access Integer (16-bit) requested for this numerical rating, not Byte.
    public static IReadOnlyDictionary<string, WorkerNumericRange> NumericRanges { get; }
        = new Dictionary<string, WorkerNumericRange>(StringComparer.OrdinalIgnoreCase)
        {
            ["LoyalStrength"] = new WorkerNumericRange(0, 100),
            ["HeadCondition"] = new WorkerNumericRange(0, 100),
            ["BodyCondition"] = new WorkerNumericRange(0, 100),
            ["ArmsCondition"] = new WorkerNumericRange(0, 100),
            ["LegsCondition"] = new WorkerNumericRange(0, 100),
            ["WorkerHeight"] = new WorkerNumericRange(36, 96)
        };

    // Names match the supplied PRWDefault(1).mdb schema. Both new status fields
    // will need adding to tblWorker before binding/saving their values in the MDB.
    public static IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> ByDatabaseField { get; }
        = new Dictionary<string, IReadOnlyList<WorkerOption>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Gender"] = Gender,
            ["Pronouns"] = Pronouns,
            ["Sexuality"] = Sexuality,
            ["CompetesAgainst"] = CompetesAgainst,
            ["Relationship"] = Relationship,
            ["BodyType"] = BodyType,
            ["WorkerHeight"] = WorkerHeight,
            ["Race"] = Race,
            ["Nationality"] = Nationality,
            ["BasedIn"] = BasedIn,
            ["Style"] = Style,
            ["Famous"] = Famous,
            ["LoyaltyType"] = LoyaltyType,
            ["FaceGimmicks_Basis"] = GimmickBasis,
            ["HeelGimmicks_Basis"] = GimmickBasis,
            ["Mask"] = Mask,
            ["Hair"] = Hair,
            ["Age_Matures"] = MaturityAges,
            ["Age_Declines"] = DeclineAges,
            ["Age_Relevant"] = RelevancyAges,
            ["Age_Retirement"] = RetirementAges,
            ["CareerGoals"] = CareerGoals,
            ["GameStatus"] = GameStatus,
            ["InRingStatus"] = InRingStatus,
            ["Speak_English"] = LanguageProficiency,
            ["Speak_Japanese"] = LanguageProficiency,
            ["Speak_French"] = LanguageProficiency,
            ["Speak_Spanish"] = LanguageProficiency,
            ["Speak_Mediterranean"] = LanguageProficiency,
            ["Speak_Germanic"] = LanguageProficiency,
            ["Speak_Slavic"] = LanguageProficiency,
            ["Speaks_Hindi"] = LanguageProficiency
        };

    public static IReadOnlyList<WorkerOption> GetOptions(string databaseFieldName)
    {
        if (!ByDatabaseField.TryGetValue(databaseFieldName, out var options))
        {
            throw new ArgumentException(
                $"No worker dropdown mapping is defined for {databaseFieldName}.",
                nameof(databaseFieldName));
        }

        return options;
    }

    // Useful when converting a stored numeric database value back to a label.
    public static string GetLabel(string databaseFieldName, int? storedCode)
    {
        var option = GetOptions(databaseFieldName)
            .FirstOrDefault(o => o.Code == storedCode);

        if (option == null)
        {
            throw new ArgumentOutOfRangeException(nameof(storedCode),
                $"Unknown code {storedCode} for {databaseFieldName}.");
        }

        return option.Label;
    }

    public static string FormatHeight(int totalInches)
    {
        if (totalInches < 36 || totalInches > 96)
        {
            throw new ArgumentOutOfRangeException(nameof(totalInches));
        }

        return $"{totalInches / 12}'{totalInches % 12}\"";
    }

    // Call ONLY on new-save initialization. Persist the generated result in the
    // saved-game MaskRespect column; do not regenerate when loading a saved game.
    // The default-database mask field remains the nullable Byte category.
    public static int? GenerateInitialMaskRespect(int? maskCategory, Random random)
    {
        if (random == null) throw new ArgumentNullException(nameof(random));

        switch (maskCategory)
        {
            case null: return null;
            case 0: return 0;
            case 1: return random.Next(1, 25);
            case 2: return random.Next(25, 65);
            case 3: return random.Next(65, 90);
            case 4: return random.Next(90, 101);
            default: throw new ArgumentOutOfRangeException(nameof(maskCategory));
        }
    }

    private static IReadOnlyList<WorkerOption> Create(params (int Code, string Label)[] values)
    {
        return Array.AsReadOnly(values
            .Select(v => new WorkerOption(v.Code, v.Label)).ToArray());
    }

    private static IReadOnlyList<WorkerOption> HeightRange(int firstInches, int lastInches)
    {
        var result = Enumerable.Range(firstInches, lastInches - firstInches + 1)
            .Select(inches => new WorkerOption(
                inches, $"{inches / 12}'{inches % 12}\"")).ToArray();
        return Array.AsReadOnly(result);
    }

    private static IReadOnlyList<WorkerOption> AgeRange(int firstAge, int lastAge)
    {
        var result = new List<WorkerOption> { new WorkerOption(0, "Random") };
        result.AddRange(Enumerable.Range(firstAge, lastAge - firstAge + 1)
            .Select(age => new WorkerOption(age, age.ToString())));
        return result.AsReadOnly();
    }

    private static IReadOnlyList<WorkerOption> MakeCareerGoals()
    {
        var names = new[]
        {
            "Fame", "Wealth", "Championship Success", "In-Ring Excellence",
            "Entertainment", "Creative Freedom", "Stability", "Exploration",
            "Independence", "Work-Life Balance", "Legacy", "Mentorship",
            "Leadership"
        };

        var result = new List<WorkerOption> { new WorkerOption(0, "None / Unspecified") };
        for (int goalIndex = 0; goalIndex < names.Length; goalIndex++)
        {
            for (int level = 1; level <= 3; level++)
            {
                int code = 1 + goalIndex * 3 + level - 1;
                result.Add(new WorkerOption(code, $"{names[goalIndex]} (Level {level})"));
            }
        }
        return result.AsReadOnly();
    }
}