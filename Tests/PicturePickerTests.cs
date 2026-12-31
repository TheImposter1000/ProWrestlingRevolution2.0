using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Services;
using PWR.Views;

namespace PWR.Tests;

[TestClass]
public sealed class PicturePickerTests
{
    private const string TinyPng =
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAFklEQVR4nGP8z8DAwMDAxMDAwMDAAAANHQEDasKb6QAAAABJRU5ErkJggg==";

    [TestMethod]
    public void PickerUsesOnlyTheActivePackAndRequestedCategory()
    {
        var root = Path.Combine(Path.GetTempPath(), "pwr-picker-" + Guid.NewGuid().ToString("N"));
        try
        {
            var active = new PicturePack(root, "Universe");
            var defaults = new PicturePack(root, "Default");
            AddPicture(active, "People", "alpha.png");
            AddPicture(active, "People", "zeta.png");
            AddPicture(active, "Logos", "logo.png");
            AddPicture(defaults, "People", "other.png");
            AddPicture(defaults, "Belts", "default-belt.png");
            File.WriteAllText(Path.Combine(active.DirectoryFor("People"), "notes.txt"), "not a picture");

            var picker = new PwrPicturePickerViewModel("People", "zeta", active);
            CollectionAssert.AreEqual(new[] { "alpha.png", "zeta.png" },
                picker.FilteredFiles.Select(f => f.FileName).ToArray());
            Assert.AreEqual("zeta.png", picker.SelectedFile?.FileName);
            Assert.AreEqual(active.Resolve("zeta", "People"), picker.SelectedFile?.FullPath);
            picker.SearchText = "ALPHA";
            Assert.AreEqual("alpha.png", picker.SelectedFile?.FileName);
            picker.SearchText = "missing";
            Assert.IsFalse(picker.HasSelectedFile);

            var missingCategory = new PwrPicturePickerViewModel("Belts", null, active);
            Assert.AreEqual(0, missingCategory.FilteredFiles.Count);
            Assert.IsFalse(missingCategory.HasSelectedFile);
            Assert.IsFalse(Directory.Exists(active.DirectoryFor("Belts")));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void ContractPortraitRemainsInItsExistingImageFrameAndHasAPickerHandler()
    {
        var xaml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WorkerContractEditorView.xaml"));
        StringAssert.Contains(xaml, "MouseLeftButtonUp=\"ContractPicture_Click\"");
        StringAssert.Contains(xaml, "Binding CanPickContractPicture");
        StringAssert.Contains(xaml, "Binding ContractWorkerPortrait");
    }

    private static void AddPicture(PicturePack pictures, string category, string filename)
    {
        var directory = pictures.DirectoryFor(category);
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, filename), Convert.FromBase64String(TinyPng));
    }
}
