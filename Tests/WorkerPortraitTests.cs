using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Services;

namespace PWR.Tests;

[TestClass]
public sealed class WorkerPortraitTests
{
    private const string TinyPng =
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAFklEQVR4nGP8z8DAwMDAxMDAwMDAAAANHQEDasKb6QAAAABJRU5ErkJggg==";

    [TestMethod]
    public void ImportingWorkerPictureCopiesItWithoutOverwritingExistingPortraits()
    {
        string root = Path.Combine(Path.GetTempPath(), "pwr-worker-portrait-" + Guid.NewGuid().ToString("N"));
        try
        {
            string sourceFolder = Path.Combine(root, "Uploads");
            string peopleFolder = Path.Combine(root, "Pictures", "People");
            Directory.CreateDirectory(sourceFolder);
            string source = Path.Combine(sourceFolder, "worker.png");
            File.WriteAllBytes(source, Convert.FromBase64String(TinyPng));

            Assert.AreEqual("worker.png", WorkerPortraitFiles.Import(source, peopleFolder));
            string first = Path.Combine(peopleFolder, "worker.png");
            Assert.IsTrue(File.Exists(first));
            Assert.AreEqual("worker_1.png", WorkerPortraitFiles.Import(source, peopleFolder));
            Assert.IsTrue(File.Exists(Path.Combine(peopleFolder, "worker_1.png")));
            Assert.AreEqual("worker.png", WorkerPortraitFiles.Import(first, peopleFolder));
            CollectionAssert.AreEqual(File.ReadAllBytes(source), File.ReadAllBytes(first));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void WorkerPortraitImporterRejectsUnsupportedOrInvalidPictures()
    {
        string root = Path.Combine(Path.GetTempPath(), "pwr-worker-invalid-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(root);
            string people = Path.Combine(root, "People");
            string unsupported = Path.Combine(root, "portrait.webp");
            File.WriteAllBytes(unsupported, Convert.FromBase64String(TinyPng));
            Assert.ThrowsExactly<InvalidOperationException>(
                () => WorkerPortraitFiles.Import(unsupported, people));
            string invalid = Path.Combine(root, "broken.png");
            File.WriteAllText(invalid, "not a real PNG");
            try
            {
                WorkerPortraitFiles.Import(invalid, people);
                Assert.Fail("An invalid PNG must not be imported.");
            }
            catch (Exception ex) when (ex is not AssertFailedException)
            {
                // The installed WPF decoder determines the precise exception type.
            }
            Assert.IsFalse(Directory.Exists(people));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void AlterEgoPortraitUsesTheExistingSingleClickPickerWithoutAnExtraButton()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "WorkerAlterEgosView.xaml");
        string xaml = File.ReadAllText(path);
        StringAssert.Contains(xaml, "x:Name=\"PortraitPicker\"");
        StringAssert.Contains(xaml, "MouseLeftButtonUp=\"Portrait_Click\"");
        StringAssert.Contains(xaml, "Background=\"Transparent\" Cursor=\"Hand\"");
        StringAssert.Contains(xaml, "Source=\"{Binding AlterEgoPortrait}\"");
        Assert.IsFalse(xaml.Contains("SELECT PICTURE", StringComparison.Ordinal));
    }

    [TestMethod]
    public void WorkerPortraitSlotIsClickableEvenWhenThereIsNoImage()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "WorkerGeneralView.xaml");
        string xaml = File.ReadAllText(path);
        StringAssert.Contains(xaml, "MouseLeftButtonUp=\"Portrait_Click\"");
        StringAssert.Contains(xaml, "Background=\"Transparent\" Cursor=\"Hand\"");
        StringAssert.Contains(xaml, "Source=\"{Binding Portrait}\"");
    }
}
