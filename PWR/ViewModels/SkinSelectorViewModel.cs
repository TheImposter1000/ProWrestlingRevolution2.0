using PWR.Services;
using PWR.Views;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PWR.ViewModels;

public sealed class SkinPaletteSwatch
{
    public string Label { get; }
    public string Hex { get; }
    public Brush SwatchBrush { get; }

    public SkinPaletteSwatch(string label, string hex)
    {
        Label = label;
        Hex = hex;
        SwatchBrush = ParseBrush(hex);
    }

    private static Brush ParseBrush(string hex)
    {
        try
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }
        catch
        {
            return Brushes.DarkRed;
        }
    }
}

public sealed class SkinPackItem : ViewModelBase
{
    private bool _isActive;

    public string Name { get; }
    public string Author { get; }
    public string Version { get; }
    public string FolderPath { get; }
    public string FolderDisplay { get; }
    public string TargetResolution { get; }
    public string ShortResolution { get; }
    public string Description { get; }
    public Brush PrimaryAccentBrush { get; }
    public IReadOnlyList<SkinPaletteSwatch> Palette { get; }
    public string StatusLine1 { get; }
    public string StatusLine2 { get; }

    public string CardSubtitle => $"v{Version}  •  {Author}  •  {ShortResolution}";

    public bool IsActive
    {
        get => _isActive;
        set => Set(ref _isActive, value);
    }

    public SkinPackItem(
        string name,
        string author,
        string version,
        string folderPath,
        string folderDisplay,
        string targetResolution,
        string shortResolution,
        string description,
        string primaryAccentHex,
        IReadOnlyList<SkinPaletteSwatch> palette,
        string statusLine1,
        string statusLine2,
        bool isActive)
    {
        Name = name;
        Author = author;
        Version = version;
        FolderPath = folderPath;
        FolderDisplay = folderDisplay;
        TargetResolution = targetResolution;
        ShortResolution = shortResolution;
        Description = description;
        Palette = palette;
        StatusLine1 = statusLine1;
        StatusLine2 = statusLine2;
        _isActive = isActive;

        try
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(primaryAccentHex));
            b.Freeze();
            PrimaryAccentBrush = b;
        }
        catch
        {
            PrimaryAccentBrush = Brushes.Crimson;
        }
    }
}

public sealed class SkinSelectorViewModel : ViewModelBase
{
    private static readonly HashSet<string> ReservedAssetFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Backgrounds", "Buttons", "SideBars", "TopBars", "LowerBars", "Graphics", "Popups"
    };

    private readonly DiagnosticLog _log;
    private List<SkinPackItem> _allSkins = new();
    private IReadOnlyList<SkinPackItem> _filteredSkins = Array.Empty<SkinPackItem>();
    private SkinPackItem? _selectedSkin;
    private string _searchText = "";
    private string _previewMode = "Editor";
    private BitmapSource? _previewImage;

    public IReadOnlyList<SkinPackItem> FilteredSkins
    {
        get => _filteredSkins;
        private set => Set(ref _filteredSkins, value);
    }

    public SkinPackItem? SelectedSkin
    {
        get => _selectedSkin;
        set
        {
            if (Set(ref _selectedSkin, value))
            {
                OnPropertyChanged(nameof(HasSelection));
                UpdatePreviewImage();
            }
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value ?? ""))
                ApplyFilter();
        }
    }

    public string PreviewMode
    {
        get => _previewMode;
        private set
        {
            if (Set(ref _previewMode, value))
            {
                OnPropertyChanged(nameof(IsEditorPreview));
                OnPropertyChanged(nameof(IsSelectionPreview));
                OnPropertyChanged(nameof(IsPopupPreview));
                UpdatePreviewImage();
            }
        }
    }

    public bool IsEditorPreview => string.Equals(_previewMode, "Editor", StringComparison.OrdinalIgnoreCase);
    public bool IsSelectionPreview => string.Equals(_previewMode, "Selection", StringComparison.OrdinalIgnoreCase);
    public bool IsPopupPreview => string.Equals(_previewMode, "Popup", StringComparison.OrdinalIgnoreCase);
    public bool HasSelection => _selectedSkin is not null;

    public BitmapSource? PreviewImage
    {
        get => _previewImage;
        private set => Set(ref _previewImage, value);
    }

    public string SkinCountText =>
        $"Showing {_filteredSkins.Count} installed skin{(_filteredSkins.Count == 1 ? "" : "s")}  •  Folder: \\Skins";

    public ICommand BackCommand { get; }
    public ICommand OpenSkinsFolderCommand { get; }
    public ICommand RefreshListCommand { get; }
    public ICommand ApplySkinCommand { get; }
    public ICommand ShowEditorPreviewCommand { get; }
    public ICommand ShowSelectionPreviewCommand { get; }
    public ICommand ShowPopupPreviewCommand { get; }

    public Action<bool>? RequestClosePopup { get; set; }

    public SkinSelectorViewModel(ICommand backCommand, DiagnosticLog log)
    {
        _log = log;
        BackCommand = backCommand;
        OpenSkinsFolderCommand = new RelayCommand(OpenSkinsFolder);
        RefreshListCommand = new RelayCommand(() => Refresh());
        ApplySkinCommand = new RelayCommand(ApplySelectedSkin);
        ShowEditorPreviewCommand = new RelayCommand(() => PreviewMode = "Editor");
        ShowSelectionPreviewCommand = new RelayCommand(() => PreviewMode = "Selection");
        ShowPopupPreviewCommand = new RelayCommand(() => PreviewMode = "Popup");
    }

    public void Refresh(string? preferredFolder = null)
    {
        preferredFolder ??= _selectedSkin?.FolderPath;
        var activeFolder = Path.GetFullPath(SkinAssets.ActiveSkinFolder);
        var skinsRoot = Path.GetFullPath(GamePaths.Skins);

        var items = new List<SkinPackItem>();
        var defaultFolder = Path.GetFullPath(GamePaths.DefaultSkin);
        if (Directory.Exists(defaultFolder))
            items.Add(BuildSkinPack(defaultFolder, isDefaultRoot: true,
                isActive: string.Equals(defaultFolder, activeFolder, StringComparison.OrdinalIgnoreCase)));

        if (Directory.Exists(skinsRoot))
        {
            foreach (var dir in Directory.EnumerateDirectories(skinsRoot).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                var folderName = Path.GetFileName(dir);
                if (folderName.Equals("Default", StringComparison.OrdinalIgnoreCase) || ReservedAssetFolders.Contains(folderName) || folderName.StartsWith('.'))
                    continue;

                var hasAssets = Directory.Exists(Path.Combine(dir, "Backgrounds")) ||
                                File.Exists(Path.Combine(dir, "skin.json"));
                if (!hasAssets) continue;

                var fullDir = Path.GetFullPath(dir);
                items.Add(BuildSkinPack(
                    fullDir,
                    isDefaultRoot: false,
                    isActive: string.Equals(fullDir, activeFolder, StringComparison.OrdinalIgnoreCase)));
            }
        }

        _allSkins = items;
        ApplyFilter(preferredFolder);
    }

    private void ApplyFilter(string? preferredFolder = null)
    {
        var q = _searchText.Trim();
        var filtered = string.IsNullOrEmpty(q)
            ? _allSkins.ToArray()
            : _allSkins.Where(s =>
                s.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Author.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.FolderDisplay.Contains(q, StringComparison.OrdinalIgnoreCase)).ToArray();

        FilteredSkins = filtered;
        OnPropertyChanged(nameof(SkinCountText));

        var target = preferredFolder ?? _selectedSkin?.FolderPath ?? Path.GetFullPath(SkinAssets.ActiveSkinFolder);
        SelectedSkin = filtered.FirstOrDefault(s =>
            string.Equals(s.FolderPath, target, StringComparison.OrdinalIgnoreCase))
            ?? filtered.FirstOrDefault();
    }

    private void UpdatePreviewImage()
    {
        if (_selectedSkin is null)
        {
            PreviewImage = null;
            return;
        }

        string[] candidates = _previewMode switch
        {
            "Selection" => new[] { "Selection Screen.png", "DatabaseSelector_FullScreen.png", "Options.png" },
            "Popup" => new[] { "DatabaseSelector_Popup.png", "Generic_Popup#2.png", "Generic_Popup#1.png" },
            _ => new[] { "DatabaseDetails_Editor.png", "Database_Editor.png", "Worker_Editor.png", "Title_Screen.png" }
        };

        BitmapSource? found = null;
        foreach (var file in candidates)
        {
            found = SkinAssets.LoadFromFolder(_selectedSkin.FolderPath, "Backgrounds", file);
            if (found is not null) break;
        }

        if (found is null)
        {
            foreach (var file in candidates)
            {
                found = SkinAssets.LoadFromFolder(GamePaths.DefaultSkin, "Backgrounds", file);
                if (found is not null) break;
            }
        }

        PreviewImage = found;
    }

    private void OpenSkinsFolder()
    {
        try
        {
            Directory.CreateDirectory(GamePaths.Skins);
            Process.Start(new ProcessStartInfo { FileName = GamePaths.Skins, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _log.Write("Unable to open Skins folder", ex);
            PwrMessageBox.ShowError("Unable to open Skins folder.\n\n" + ex.Message, "Skin Selector");
        }
    }

    private void ApplySelectedSkin()
    {
        if (_selectedSkin is null) return;

        try { SkinAssets.ActiveSkinFolder = _selectedSkin.FolderPath; }
        catch (Exception ex)
        {
            _log.Write("Unable to save active skin", ex);
            PwrMessageBox.ShowError("Unable to save active skin in PWRSettings.mdb.\n\n" + ex.Message, "Skin Selector");
            return;
        }
        foreach (var item in _allSkins)
            item.IsActive = string.Equals(item.FolderPath, _selectedSkin.FolderPath, StringComparison.OrdinalIgnoreCase);

        if (RequestClosePopup is not null)
        {
            RequestClosePopup(true);
        }
        else
        {
            PwrMessageBox.ShowMessage(
                $"Active skin set to '{_selectedSkin.Name}'.\n\nScreens will load artwork from '{_selectedSkin.FolderDisplay}' (with automatic fallback to Default for any missing files).",
                "Skin Selector");
        }
    }

    private static SkinPackItem BuildSkinPack(string folderPath, bool isDefaultRoot, bool isActive)
    {
        var folderName = Path.GetFileName(folderPath);
        var name = isDefaultRoot ? "PWR Default — Crimson Dark" : folderName.Replace('_', ' ');
        var author = isDefaultRoot ? "PWR Dev Team" : "Community";
        var version = isDefaultRoot ? "2.0.0" : "1.0.0";
        var targetRes = "1672 × 941 (16:9)";
        var shortRes = "1672×941";
        var description = isDefaultRoot
            ? "Official dark-mode Pro Wrestling Revolution 2.0 skin featuring signature crimson corner accents, modular nine-slice containers, dedicated footer strips, and high-contrast typography engineered for long booking sessions across every editor, selection screen, and modal popup."
            : $"Custom Pro Wrestling Revolution skin loaded from Skins\\{folderName}. Any screens or controls not included in this pack automatically fall back to the default PWR artwork.";

        var primaryAccent = "#DF1623";
        var mutedAccent = "#741B24";
        var baseSurface = "#141519";
        var fieldSurface = "#111216";
        var primaryText = "#F0F1F3";

        var manifestPath = Path.Combine(folderPath, "skin.json");
        if (File.Exists(manifestPath))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                var root = doc.RootElement;
                string GetStr(string prop, string fallback) =>
                    root.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(el.GetString())
                        ? el.GetString()!.Trim()
                        : fallback;

                name = GetStr("name", name);
                author = GetStr("author", author);
                version = GetStr("version", version);
                targetRes = GetStr("targetResolution", targetRes);
                shortRes = GetStr("shortResolution", shortRes);
                description = GetStr("description", description);
                primaryAccent = GetStr("primaryAccent", primaryAccent);
                mutedAccent = GetStr("mutedAccent", mutedAccent);
                baseSurface = GetStr("baseSurface", baseSurface);
                fieldSurface = GetStr("fieldSurface", fieldSurface);
                primaryText = GetStr("primaryText", primaryText);
            }
            catch { }
        }

        var bgDir = Path.Combine(folderPath, "Backgrounds");
        var btnDir = Path.Combine(folderPath, "Buttons");
        var bgCount = Directory.Exists(bgDir) ? Directory.GetFiles(bgDir, "*.png").Length : 0;
        var hasCustomButtons = Directory.Exists(btnDir) && Directory.GetFiles(btnDir, "*.png").Length > 0;

        var status1 = bgCount > 0
            ? $"{bgCount} Editor Screens & Popups Verified"
            : "Uses Default Background Screens";
        var status2 = hasCustomButtons
            ? "Custom Nine-Slice & Controls Included"
            : "Inherits Default FieldPack Controls";

        var palette = new List<SkinPaletteSwatch>
        {
            new("Primary Accent", primaryAccent),
            new("Muted Accent", mutedAccent),
            new("Base Surface", baseSurface),
            new("Field Surface", fieldSurface),
            new("Primary Text", primaryText)
        };

        var folderDisplay = isDefaultRoot ? "Skins\\Default" : $"Skins\\{folderName}";

        return new SkinPackItem(
            name, author, version, folderPath, folderDisplay, targetRes, shortRes,
            description, primaryAccent, palette, status1, status2, isActive);
    }
}