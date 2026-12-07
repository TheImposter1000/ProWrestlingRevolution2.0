using Microsoft.Win32;
namespace PWR.Services;
public sealed class FileDialogService
{
    public string? SelectMdb()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Microsoft Access database (*.mdb)|*.mdb",
            CheckFileExists = true,
            Multiselect = false
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
