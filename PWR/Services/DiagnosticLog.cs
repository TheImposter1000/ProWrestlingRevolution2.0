using System.IO;
namespace PWR.Services;
public sealed class DiagnosticLog
{
    private readonly object _gate = new();
    public string DirectoryPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ProWrestlingRevolution", "Logs");

    public void Write(string message, Exception? error = null)
    {
        try
        {
            lock (_gate)
            {
                Directory.CreateDirectory(DirectoryPath);
                // Exception type and stack trace are useful without logging database paths or record contents.
                var details = error is null ? "" : $" | {error.GetType().Name}{Environment.NewLine}{error.StackTrace}";
                File.AppendAllText(Path.Combine(DirectoryPath, "pwr.log"),
                    $"{DateTimeOffset.Now:O} | {message}{details}{Environment.NewLine}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine("PWR could not write its diagnostic log.");
        }
    }
}
