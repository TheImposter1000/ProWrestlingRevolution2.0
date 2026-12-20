using System.ComponentModel;
using System.Globalization;
using PWR.Editor;

namespace PWR.ViewModels;

/// <summary>
/// Keeps the Hometown choices synchronized with Based In without changing the
/// underlying Access schema. Both the runtime editor and XAML Designer use it.
/// </summary>
public sealed class WorkerHometownBinding : IDisposable
{
    private readonly WorkerGeneralField _basedIn;
    private readonly WorkerGeneralField _hometown;
    private int? _previousRegionCode;

    public WorkerHometownBinding(WorkerGeneralField basedIn, WorkerGeneralField hometown)
    {
        _basedIn = basedIn;
        _hometown = hometown;
        _previousRegionCode = RegionCode();
        Refresh(preserveExisting: true);
        _basedIn.PropertyChanged += BasedInChanged;
    }

    private int? RegionCode()
    {
        if (_basedIn.SelectedCode is int code) return code;
        if (int.TryParse(_basedIn.Text, NumberStyles.Integer,
                CultureInfo.InvariantCulture, out code)) return code;
        return WorkerEditorLookups.BasedIn.FirstOrDefault(option =>
            option.Label.Equals(_basedIn.Text, StringComparison.OrdinalIgnoreCase))?.Code;
    }

    private void BasedInChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is not
            (nameof(WorkerGeneralField.SelectedCode) or nameof(WorkerGeneralField.Text)))
            return;

        var currentCode = RegionCode();
        if (currentCode == _previousRegionCode) return;
        _previousRegionCode = currentCode;
        Refresh(preserveExisting: false);
    }

    private void Refresh(bool preserveExisting)
    {
        if (!_hometown.Available || !_hometown.IsSelection) return;

        IReadOnlyList<string> choices = RegionCode() is int code
            ? WorkerEditorLookups.GetHometownsForRegion(code) : [];

        if (!preserveExisting && !string.IsNullOrWhiteSpace(_hometown.Text)
            && !choices.Contains(_hometown.Text, StringComparer.OrdinalIgnoreCase))
            _hometown.Text = "";

        // For existing workers, keep an unlisted or custom hometown as a valid
        // visible choice until the user actually changes the Based In region.
        _hometown.UpdateOptions(choices, preserveExisting);
    }

    public void Dispose() => _basedIn.PropertyChanged -= BasedInChanged;
}
