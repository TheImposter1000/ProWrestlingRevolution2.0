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
        return DatabaseClassificationCatalog.WorkerProfile.BasedIn.FirstOrDefault(option =>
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
        if (!_hometown.Available) return;

        if (_hometown.IsCodedSelection)
        {
            // The dropdown displays city labels, but stores region-relative
            // numeric Byte codes. Look up the prior city before changing the
            // option set so region changes can retain that same city if valid.
            var priorCity = _hometown.CodeOptions
                .FirstOrDefault(option => option.Code == _hometown.SelectedCode)?.Label;
            IReadOnlyList<WorkerOption> choices = RegionCode() is int region
                ? DatabaseClassificationCatalog.WorkerProfile.GetHometownCodeOptions(region) : [];

            int? nextCode = null;
            if (!preserveExisting && !string.IsNullOrWhiteSpace(priorCity)
                && !priorCity.StartsWith("Existing value (", StringComparison.Ordinal))
                nextCode = choices.FirstOrDefault(option => option.Label.Equals(
                    priorCity, StringComparison.OrdinalIgnoreCase))?.Code;

            _hometown.UpdateCodeOptions(choices, preserveCurrent: preserveExisting);
            if (!preserveExisting)
                _hometown.SelectedCode = nextCode;
            return;
        }

        if (!_hometown.IsSelection) return;
        IReadOnlyList<string> textChoices = RegionCode() is int code
            ? DatabaseClassificationCatalog.WorkerProfile.GetHometownsForRegion(code) : [];

        if (!preserveExisting && !string.IsNullOrWhiteSpace(_hometown.Text)
            && !textChoices.Contains(_hometown.Text, StringComparer.OrdinalIgnoreCase))
            _hometown.Text = "";

        // String-backed legacy databases retain their original behavior.
        _hometown.UpdateOptions(textChoices, preserveExisting);
    }

    public void Dispose() => _basedIn.PropertyChanged -= BasedInChanged;
}
