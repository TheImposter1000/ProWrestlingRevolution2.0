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

    public static IReadOnlyList<WorkerOption> Gender { get; } = DatabaseClassificationCatalog.WorkerProfile.Gender;

    public static IReadOnlyList<WorkerOption> Pronouns { get; } = DatabaseClassificationCatalog.WorkerProfile.Pronouns;

    public static IReadOnlyList<WorkerOption> Sexuality { get; } = DatabaseClassificationCatalog.WorkerProfile.Sexuality;

    public static IReadOnlyList<WorkerOption> CompetesAgainst { get; } = DatabaseClassificationCatalog.WorkerProfile.CompetesAgainst;

    public static IReadOnlyList<WorkerOption> Relationship { get; } = DatabaseClassificationCatalog.WorkerProfile.Relationship;

    // Original eight codes 0..7 plus PWR additions 101..107.
    public static IReadOnlyList<WorkerOption> BodyType { get; } = DatabaseClassificationCatalog.WorkerProfile.BodyType;

    public static IReadOnlyList<WorkerOption> Race { get; } = DatabaseClassificationCatalog.WorkerProfile.Race;

    public static IReadOnlyList<WorkerOption> Nationality { get; } = DatabaseClassificationCatalog.WorkerProfile.Nationality;

    public static IReadOnlyList<WorkerOption> BasedIn { get; } = DatabaseClassificationCatalog.WorkerProfile.BasedIn;

    public static IReadOnlyDictionary<int, IReadOnlyList<string>> HometownsByRegion { get; } = DatabaseClassificationCatalog.WorkerProfile.HometownsByRegion;

    public static IReadOnlyList<string> GetHometownsForRegion(int basedInCode) =>
        HometownsByRegion.TryGetValue(basedInCode, out var list) ? list : [];

    // Hometown is a Byte stored relative to the worker's Based In region, not
    // a city name. The ordered city list is the current PWR codebook: first
    // item = 1, second = 2, etc. Never reorder an existing region's entries
    // without migrating previously saved Byte values.
    public static IReadOnlyList<WorkerOption> GetHometownCodeOptions(int basedInCode) =>
        GetHometownsForRegion(basedInCode)
            .Select((city, index) => new WorkerOption(index + 1, city))
            .ToArray();

    public static IReadOnlyList<WorkerOption> Style { get; } = DatabaseClassificationCatalog.WorkerProfile.Style;

    public static IReadOnlyList<WorkerOption> LoyaltyType { get; } = DatabaseClassificationCatalog.WorkerProfile.LoyaltyType;

    public static IReadOnlyList<WorkerOption> GimmickBasis { get; } = DatabaseClassificationCatalog.WorkerProfile.GimmickBasis;

    public static IReadOnlyList<WorkerOption> GameStatus { get; } = DatabaseClassificationCatalog.WorkerProfile.GameStatus;

    public static IReadOnlyList<WorkerOption> InRingStatus { get; } = DatabaseClassificationCatalog.WorkerProfile.InRingStatus;

    public static IReadOnlyList<WorkerOption> LanguageProficiency { get; } = DatabaseClassificationCatalog.WorkerProfile.LanguageProficiency;

    // Mask 0 is New, not No Mask. No Mask is a NULL database value.
    public static IReadOnlyList<WorkerOption> Hair { get; } = DatabaseClassificationCatalog.WorkerProfile.Hair;

    public static IReadOnlyList<WorkerOption> Mask { get; } = DatabaseClassificationCatalog.WorkerProfile.Mask;

    // A single dropdown from 3'0" (36 inches) to 8'0" (96 inches).
    // WorkerHeight stores total inches, NOT a TEW-specific height code.
    public static IReadOnlyList<WorkerOption> WorkerHeight { get; } = DatabaseClassificationCatalog.WorkerProfile.WorkerHeight;

    // 0 = Random, otherwise the Byte stores the actual selected age in years.
    public static IReadOnlyList<WorkerOption> MaturityAges { get; } = DatabaseClassificationCatalog.WorkerProfile.MaturityAges;
    public static IReadOnlyList<WorkerOption> DeclineAges { get; } = DatabaseClassificationCatalog.WorkerProfile.DeclineAges;
    public static IReadOnlyList<WorkerOption> RelevancyAges { get; } = DatabaseClassificationCatalog.WorkerProfile.RelevancyAges;
    public static IReadOnlyList<WorkerOption> RetirementAges { get; } = DatabaseClassificationCatalog.WorkerProfile.RetirementAges;

    // One combined Byte (CareerGoals), not a goal field plus a separate level field.
    // None/Unspecified = 0; Fame level 1=1 ... Leadership level 3=39.
    public static IReadOnlyList<WorkerOption> CareerGoals { get; } = DatabaseClassificationCatalog.WorkerProfile.CareerGoals;

    // PWR Celebrity Status is a Byte-coded category (1..5).
    // Keep the existing Famous field key and UI binding until the PWR
    // database schema specifies otherwise.
    public static IReadOnlyList<WorkerOption> Famous { get; } = DatabaseClassificationCatalog.WorkerProfile.Famous;

    // Access Integer (16-bit) requested for this numerical rating, not Byte.
    public static IReadOnlyDictionary<string, WorkerNumericRange> NumericRanges { get; } = DatabaseClassificationCatalog.WorkerProfile.NumericRanges;

    // Names match the supplied PRWDefault(1).mdb schema. Both new status fields
    // will need adding to tblWorker before binding/saving their values in the MDB.
    public static IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> ByDatabaseField { get; } = DatabaseClassificationCatalog.WorkerProfile.ByDatabaseField;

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








}