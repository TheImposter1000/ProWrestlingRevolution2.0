namespace PWR.Validation;

/// <summary>Shared policy for user-editable, free-form descriptive fields.</summary>
public static class DescriptiveTextRules
{
    public const int MaxCharacters = 5000;

    // Count the same UTF-16 code units used by .NET string.Length and the WPF text editor.
    // Null/empty are permitted by this length rule; the owning field retains requiredness.
    public static int CharacterCount(string? value) => value?.Length ?? 0;
    public static bool IsValid(string? value) => CharacterCount(value) <= MaxCharacters;

    // TODO(PWR-TEXT-01): Bind all descriptive editors, import validation and write paths to this
    // exact rule; preserve existing over-limit data for explicit review. Do not silently truncate.
    public static void Validate(string? value, string fieldName)
    {
        if (!IsValid(value))
            throw new ArgumentException("Descriptive text cannot exceed 5,000 characters.", fieldName);
    }
}
