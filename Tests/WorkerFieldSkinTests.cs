using System;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Services;

namespace PWR.Tests;

[TestClass]
public sealed class WorkerFieldSkinTests
{
    [TestMethod]
    public void WorkerScreensUseTheApprovedPwrFieldAndButtonAssets()
    {
        var baseFolder = AppContext.BaseDirectory;
        var skills = File.ReadAllText(Path.Combine(baseFolder, "WorkerSkillsView.xaml"));
        var popularity = File.ReadAllText(Path.Combine(baseFolder, "WorkerPopularityView.xaml"));
        var numberField = File.ReadAllText(Path.Combine(baseFolder, "WorkerNumberField.xaml"));
        var styles = File.ReadAllText(Path.Combine(baseFolder, "PwrStyles.xaml"));

        Assert.AreEqual(28, Regex.Matches(skills, @"<local:WorkerNumberField\b").Count);
        Assert.AreEqual(72, Regex.Matches(popularity, @"<local:WorkerNumberField\b").Count);
        Assert.AreEqual(13, Regex.Matches(skills, @"Style=""\{StaticResource PwrFieldCombo\}""").Count);

        foreach (var screen in new[] { skills, popularity })
        {
            // Three footer actions, the Worker Sections trigger, and the
            // reusable button template for all nine section destinations.
            Assert.AreEqual(5,
                Regex.Matches(screen, @"Style=""\{StaticResource PwrMenuButton\}""").Count);
            Assert.IsFalse(screen.Contains("DedicatedRating", StringComparison.Ordinal));
            Assert.IsFalse(screen.Contains("DedicatedCombo", StringComparison.Ordinal));
        }

        StringAssert.Contains(numberField, "SkinAssets.IncrementGlyph");
        StringAssert.Contains(numberField, "SkinAssets.DecrementGlyph");
        StringAssert.Contains(styles, "SkinAssets.DropdownGlyph");
        StringAssert.Contains(styles, "SkinAssets.MediumNormal");
        StringAssert.Contains(styles, "SkinAssets.MediumHover");
        StringAssert.Contains(styles, "SkinAssets.MediumSelected");
        StringAssert.Contains(styles, "SkinAssets.MediumDisabled");
    }
}
