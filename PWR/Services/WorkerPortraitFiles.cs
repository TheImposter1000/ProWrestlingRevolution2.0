using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media.Imaging;

namespace PWR.Services;

/// <summary>
/// Imports a supported worker portrait into the selected picture pack category
/// folder. Never overwrites an existing worker image with the same name.
/// </summary>
public static class WorkerPortraitFiles
{
    private static readonly HashSet<string> SupportedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".gif", ".bmp" };

    public static string Import(string selectedPath, string peopleFolder)
    {
        if (string.IsNullOrWhiteSpace(selectedPath))
            throw new ArgumentException("Select a valid picture file.", nameof(selectedPath));
        string source = Path.GetFullPath(selectedPath);
        if (!File.Exists(source))
            throw new FileNotFoundException("The selected portrait no longer exists.", source);

        string extension = Path.GetExtension(source);
        if (!SupportedExtensions.Contains(extension))
            throw new InvalidOperationException("Choose a PNG, JPEG, GIF, or BMP picture.");

        // Check that WPF can actually decode the file before making a copy.
        using (var stream = File.OpenRead(source))
        {
            var decoded = BitmapDecoder.Create(stream,
                BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            if (decoded.Frames.Count == 0)
                throw new InvalidDataException("The selected file contains no usable picture.");
        }

        string folder = Path.GetFullPath(peopleFolder);
        Directory.CreateDirectory(folder);
        string name = Path.GetFileName(source);
        string target = Path.Combine(folder, name);

        if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
            return name;

        string stem = Path.GetFileNameWithoutExtension(name);
        var suffix = 1;
        while (File.Exists(target))
        {
            name = stem + "_" + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + extension;
            target = Path.Combine(folder, name);
            suffix++;
        }
        File.Copy(source, target, overwrite: false);
        return name;
    }
}
