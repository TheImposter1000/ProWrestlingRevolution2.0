using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using PWR.Editor;
using PWR.Services;

namespace PWR.ViewModels;

public enum CompanyFieldKind
{
    Text,
    MultilineText,
    Number,
    Decimal,
    Date,
    Boolean,
    CodedSelection
}

public sealed class CompanyEditableField : ViewModelBase
{
    private string _text = "";
    private string _initialText = "";
    private int _selectedCode;
    private int _initialCode;
    private bool _checked;
    private bool _initialChecked;
    private DateTime? _date;
    private DateTime? _initialDate;

    public string Column { get; }
    public string Label { get; }
    public CompanyFieldKind Kind { get; }
    public IReadOnlyList<WorkerOption> Options { get; }

    public bool IsText => Kind == CompanyFieldKind.Text;
    public bool IsMultilineText => Kind == CompanyFieldKind.MultilineText;
    public bool IsNumber => Kind is CompanyFieldKind.Number or CompanyFieldKind.Decimal;
    public bool IsDate => Kind == CompanyFieldKind.Date;
    public bool IsBoolean => Kind == CompanyFieldKind.Boolean;
    public bool IsCodedSelection => Kind == CompanyFieldKind.CodedSelection;

    public string Text
    {
        get => _text;
        set { if (Set(ref _text, value ?? "")) OnPropertyChanged(nameof(IsDirty)); }
    }

    public int SelectedCode
    {
        get => _selectedCode;
        set { if (Set(ref _selectedCode, value)) OnPropertyChanged(nameof(IsDirty)); }
    }

    public bool Checked
    {
        get => _checked;
        set { if (Set(ref _checked, value)) OnPropertyChanged(nameof(IsDirty)); }
    }

    public DateTime? Date
    {
        get => _date;
        set { if (Set(ref _date, value)) OnPropertyChanged(nameof(IsDirty)); }
    }

    public bool IsDirty => Kind switch
    {
        CompanyFieldKind.CodedSelection => _selectedCode != _initialCode,
        CompanyFieldKind.Boolean => _checked != _initialChecked,
        CompanyFieldKind.Date => _date != _initialDate,
        _ => !string.Equals(_text, _initialText, StringComparison.Ordinal)
    };

    public CompanyEditableField(
        string column, string label, CompanyFieldKind kind,
        object? initialValue, IReadOnlyList<WorkerOption>? options = null,
        int defaultCode = 0)
    {
        Column = column;
        Label = label;
        Kind = kind;

        if (kind == CompanyFieldKind.CodedSelection)
        {
            var code = initialValue is null || initialValue == DBNull.Value
                ? defaultCode
                : ParseInt(initialValue, defaultCode);
            var list = (options ?? [new WorkerOption(0, "None")]).ToList();
            if (list.All(o => o.Code != code))
                list.Add(new WorkerOption(code, $"Existing value ({code})"));
            Options = list;
            _selectedCode = code;
            _initialCode = code;
        }
        else if (kind == CompanyFieldKind.Boolean)
        {
            Options = [];
            _checked = ParseBool(initialValue);
            _initialChecked = _checked;
        }
        else if (kind == CompanyFieldKind.Date)
        {
            Options = [];
            _date = ParseDate(initialValue);
            _initialDate = _date;
        }
        else if (kind == CompanyFieldKind.Number)
        {
            Options = [];
            _text = ParseInt(initialValue, defaultCode).ToString(CultureInfo.InvariantCulture);
            _initialText = _text;
        }
        else if (kind == CompanyFieldKind.Decimal)
        {
            Options = [];
            _text = ParseDecimal(initialValue).ToString("0.##", CultureInfo.InvariantCulture);
            _initialText = _text;
        }
        else
        {
            Options = [];
            _text = initialValue is null || initialValue == DBNull.Value
                ? ""
                : Convert.ToString(initialValue, CultureInfo.InvariantCulture) ?? "";
            _initialText = _text;
        }
    }

    public object? ToDatabaseValue() => Kind switch
    {
        CompanyFieldKind.CodedSelection => _selectedCode,
        CompanyFieldKind.Boolean => _checked,
        CompanyFieldKind.Date => _date,
        CompanyFieldKind.Number => int.TryParse(_text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : 0,
        CompanyFieldKind.Decimal => decimal.TryParse(_text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : 0m,
        _ => _text
    };

    public void MarkClean()
    {
        _initialText = _text;
        _initialCode = _selectedCode;
        _initialChecked = _checked;
        _initialDate = _date;
        OnPropertyChanged(nameof(IsDirty));
    }

    public static int ParseInt(object? value, int fallback = 0)
    {
        if (value is null || value == DBNull.Value) return fallback;
        try { return Convert.ToInt32(value, CultureInfo.InvariantCulture); } catch { return fallback; }
    }

    public static decimal ParseDecimal(object? value)
    {
        if (value is null || value == DBNull.Value) return 0m;
        try { return Convert.ToDecimal(value, CultureInfo.InvariantCulture); } catch { return 0m; }
    }

    public static bool ParseBool(object? value)
    {
        if (value is null || value == DBNull.Value) return false;
        try { return Convert.ToBoolean(value, CultureInfo.InvariantCulture); } catch { return false; }
    }

    public static DateTime? ParseDate(object? value)
    {
        if (value is null || value == DBNull.Value) return null;
        if (value is DateTime dt) return dt;
        return DateTime.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out var parsed) ? parsed : null;
    }

    public static BitmapSource? TryLoadPicture(string? filename, params string[] subfolders)
    {
        if (string.IsNullOrWhiteSpace(filename)) return null;
        var name = Path.GetFileName(filename.Trim());
        if (string.IsNullOrWhiteSpace(name)) return null;

        foreach (var sub in subfolders)
        {
            var path = Path.Combine(GamePaths.Pictures, sub, name);
            if (!File.Exists(path)) continue;
            try
            {
                using var stream = File.OpenRead(path);
                var bmp = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                bmp.Freeze();
                return bmp;
            }
            catch (Exception) { }
        }
        return null;
    }
}

public sealed record CompanyRecordPanel(string Title, IReadOnlyList<CompanyEditableField> Fields);