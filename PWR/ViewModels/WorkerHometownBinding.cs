using System;
using System.Linq;
using PWR.Editor;

namespace PWR.ViewModels;

/// <summary>
/// Populates Hometown with the complete global city list independently of Based In.
/// Changing Based In never filters or clears Hometown.
/// </summary>
public sealed class WorkerHometownBinding : IDisposable
{
    public WorkerHometownBinding(WorkerGeneralField basedIn, WorkerGeneralField hometown)
    {
        _ = basedIn;
        if (!hometown.Available) return;

        if (hometown.IsCodedSelection)
        {
            hometown.UpdateCodeOptions(DatabaseClassificationCatalog.WorkerProfile.AllHometowns, preserveCurrent: true);
            return;
        }

        if (hometown.IsSelection)
        {
            hometown.UpdateOptions(
                DatabaseClassificationCatalog.WorkerProfile.AllHometowns
                    .Where(o => o.Code is > 0)
                    .Select(o => o.Label),
                preserveCurrent: true);
        }
    }

    public void Dispose() { }
}