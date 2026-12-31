using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PWR.Services;

namespace PWR.Views;

public partial class PwrPicturePickerWindow : Window
{
    private readonly PwrPicturePickerViewModel _vm;

    public string? SelectedFileName { get; private set; }
    public bool ClearedPicture { get; private set; }

    public PwrPicturePickerWindow(string categoryFolder, string? currentFileName = null, string? pictureFolder = null)
    {
        InitializeComponent();
        _vm = new PwrPicturePickerViewModel(categoryFolder, currentFileName, pictureFolder);
        DataContext = _vm;

        Loaded += (_, _) =>
        {
            if (_vm.SelectedFile is not null)
                FilesListBox.ScrollIntoView(_vm.SelectedFile);
        };
    }

    /// <summary>
    /// Universal picture picker for Editor & Office screens.
    /// Returns (true, "File.png") when a picture is chosen,
    /// (true, "") when "USE NO PICTURE" is clicked,
    /// or (false, null) when cancelled/closed.
    /// </summary>
    public static (bool Confirmed, string? FileName) ShowPicker(
        string categoryFolder,
        string? currentFileName = null,
        string? pictureFolder = null,
        Window? owner = null)
    {
        var dialog = new PwrPicturePickerWindow(categoryFolder, currentFileName, pictureFolder);
        var resolvedOwner = owner ?? Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                            ?? Application.Current?.MainWindow;
        if (resolvedOwner is not null && resolvedOwner != dialog)
            dialog.Owner = resolvedOwner;
        else
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var ok = dialog.ShowDialog() == true;
        if (!ok)
            return (false, null);

        return (true, dialog.ClearedPicture ? string.Empty : (dialog.SelectedFileName ?? string.Empty));
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
            DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        _vm.ApplyFilter();
        SearchBox.Focus();
    }

    private void UsePictureButton_Click(object sender, RoutedEventArgs e)
    {
        ConfirmSelectedPicture();
    }

    private void UseNoPictureButton_Click(object sender, RoutedEventArgs e)
    {
        ClearedPicture = true;
        SelectedFileName = string.Empty;
        DialogResult = true;
        Close();
    }

    private void FilesListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.HasSelectedFile)
            ConfirmSelectedPicture();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && SearchBox.IsKeyboardFocused)
        {
            _vm.ApplyFilter();
            e.Handled = true;
        }
    }

    private void ConfirmSelectedPicture()
    {
        if (_vm.SelectedFile is null)
            return;

        ClearedPicture = false;
        SelectedFileName = _vm.SelectedFile.FileName;
        DialogResult = true;
        Close();
    }
}

public sealed class PictureFileEntry
{
    public string FileName { get; init; } = string.Empty;
    public string FullPath { get; init; } = string.Empty;
}

public class PwrPicturePickerViewModel : INotifyPropertyChanged
{
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp"];

    private readonly List<PictureFileEntry> _allFiles = [];
    private string _searchText = string.Empty;
    private PictureFileEntry? _selectedFile;
    private ImageSource? _previewImage;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ImageSource? BackgroundImage => SkinAssets.PicturePickerBackground;
    public string LookingInText { get; protected set; } = "Looking In Pictures \\ Default \\ Logos";
    public ObservableCollection<PictureFileEntry> FilteredFiles { get; } = [];

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value) return;
            _searchText = value;
            OnPropertyChanged();
            ApplyFilter();
        }
    }

    public PictureFileEntry? SelectedFile
    {
        get => _selectedFile;
        set
        {
            if (ReferenceEquals(_selectedFile, value)) return;
            _selectedFile = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasSelectedFile));
            LoadPreview(value?.FullPath);
        }
    }

    public bool HasSelectedFile => SelectedFile is not null;

    public ImageSource? PreviewImage
    {
        get => _previewImage;
        protected set
        {
            _previewImage = value;
            OnPropertyChanged();
        }
    }

    protected PwrPicturePickerViewModel()
    {
    }

    public PwrPicturePickerViewModel(string categoryFolder, string? currentFileName, string? pictureFolder)
    {
        var packName = string.IsNullOrWhiteSpace(pictureFolder) ? "Default" : pictureFolder.Trim();
        var category = string.IsNullOrWhiteSpace(categoryFolder) ? "People" : categoryFolder.Trim();

        LookingInText = $"Looking In Pictures \\ {packName} \\ {category}";

        var resolvedDir = ResolvePictureDirectory(packName, category);
        if (resolvedDir is not null && Directory.Exists(resolvedDir))
        {
            foreach (var file in Directory.EnumerateFiles(resolvedDir)
                         .Where(f => ImageExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                         .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase))
            {
                _allFiles.Add(new PictureFileEntry
                {
                    FileName = Path.GetFileName(file),
                    FullPath = file
                });
            }
        }

        ApplyFilter();

        if (!string.IsNullOrWhiteSpace(currentFileName))
        {
            var match = FilteredFiles.FirstOrDefault(f =>
                string.Equals(f.FileName, currentFileName.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                SelectedFile = match;
        }

        if (SelectedFile is null && FilteredFiles.Count > 0)
            SelectedFile = FilteredFiles[0];
    }

    public void ApplyFilter()
    {
        var query = (SearchText ?? string.Empty).Trim();
        var prevName = SelectedFile?.FileName;

        FilteredFiles.Clear();
        foreach (var item in _allFiles)
        {
            if (string.IsNullOrEmpty(query) ||
                item.FileName.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                FilteredFiles.Add(item);
            }
        }

        if (!string.IsNullOrEmpty(prevName))
        {
            var keep = FilteredFiles.FirstOrDefault(f =>
                string.Equals(f.FileName, prevName, StringComparison.OrdinalIgnoreCase));
            if (keep is not null)
            {
                SelectedFile = keep;
                return;
            }
        }

        SelectedFile = FilteredFiles.FirstOrDefault();
    }

    private void LoadPreview(string? fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
        {
            PreviewImage = null;
            return;
        }

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(fullPath, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            PreviewImage = bmp;
        }
        catch
        {
            PreviewImage = null;
        }
    }

    private static string? ResolvePictureDirectory(string packName, string category)
    {
        var baseDir = AppContext.BaseDirectory;
        var candidates = new List<string>
        {
            Path.Combine(baseDir, "Pictures", packName, category),
            Path.Combine(baseDir, "Pictures", "Default", category)
        };

        var dir = new DirectoryInfo(baseDir);
        for (var i = 0; i < 6 && dir is not null; i++)
        {
            candidates.Add(Path.Combine(dir.FullName, "Pictures", packName, category));
            candidates.Add(Path.Combine(dir.FullName, "Pictures", "Default", category));
            dir = dir.Parent;
        }

        return candidates.FirstOrDefault(Directory.Exists);
    }

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class PwrPicturePickerDesignData : PwrPicturePickerViewModel
{
    public PwrPicturePickerDesignData()
    {
        LookingInText = "Looking In Pictures \\ Default \\ Logos";
        string[] samples =
        [
            "1KI.jpg", "21CW.jpg", "4C.jpg", "4L.jpg", "5SSW.jpg",
            "AAA.jpg", "AAFW.jpg", "ACCW.jpg", "ACPW.jpg", "ACPW_alt1.jpg",
            "ACW.jpg", "AE.jpg", "ALF.jpg", "APW.jpg", "APWA.jpg"
        ];
        foreach (var s in samples)
            FilteredFiles.Add(new PictureFileEntry { FileName = s, FullPath = s });

        SelectedFile = FilteredFiles[0];
    }
}