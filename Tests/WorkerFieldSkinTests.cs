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
    public void EntireWorkerEditorUsesTheSharedPwrFieldPack()
    {
        string folder = AppContext.BaseDirectory;
        string general = File.ReadAllText(Path.Combine(folder, "WorkerGeneralView.xaml"));
        string section = File.ReadAllText(Path.Combine(folder, "WorkerSectionView.xaml"));
        string workspace = File.ReadAllText(Path.Combine(folder, "EditorWorkspace.xaml"));
        string shared = File.ReadAllText(Path.Combine(folder, "PwrStyles.xaml"));

        StringAssert.Contains(general, "BasedOn=\"{StaticResource PwrTextField}\"");
        StringAssert.Contains(general, "BasedOn=\"{StaticResource PwrFieldCombo}\"");
        StringAssert.Contains(general, "BasedOn=\"{StaticResource PwrCheckBox}\"");
        StringAssert.Contains(general, "Style=\"{StaticResource PwrMultilineField}\"");
        StringAssert.Contains(general, "local:WorkerNumberField");
        StringAssert.Contains(section, "BasedOn=\"{StaticResource PwrTextField}\"");
        StringAssert.Contains(section, "BasedOn=\"{StaticResource PwrFieldCombo}\"");
        StringAssert.Contains(section, "BasedOn=\"{StaticResource PwrCheckBox}\"");
        StringAssert.Contains(section, "local:WorkerNumberField");
        StringAssert.Contains(workspace, "BasedOn=\"{StaticResource PwrTextField}\"");
        StringAssert.Contains(workspace, "BasedOn=\"{StaticResource PwrFieldCombo}\"");
        StringAssert.Contains(shared, "Style TargetType=\"{x:Type RadioButton}\" BasedOn=\"{StaticResource PwrRadioButton}\"");
        StringAssert.Contains(shared, "Style TargetType=\"{x:Type CheckBox}\" BasedOn=\"{StaticResource PwrCheckBox}\"");
    }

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
            // Both screens now use the same four compact, image-backed footer
            // actions (navigation, save and back) and their popup buttons.
            Assert.AreEqual(4,
                Regex.Matches(screen, @"Style=""\{StaticResource PwrWorkerButton\}""").Count);
            // The shared template owns the sprite, not the individual screens.
            StringAssert.Contains(styles, "SkinAssets.MultilineNormal");
            Assert.IsFalse(screen.Contains("DedicatedRating", StringComparison.Ordinal));
            Assert.IsFalse(screen.Contains("DedicatedCombo", StringComparison.Ordinal));
        }

        // The actual full field sprites now contain their arrow artwork.
        // Testing for only standalone glyphs allowed the old generic borders
        // to pass, so test all of the supplied FieldPack states instead.
        foreach (var state in new[] { "Normal", "Focused", "Disabled" })
        {
            StringAssert.Contains(numberField, "SkinAssets.NumberField" + state);
            StringAssert.Contains(styles, "SkinAssets.Dropdown" + state);
            StringAssert.Contains(styles, "SkinAssets.TextField" + state);
        }
        StringAssert.Contains(styles, "SkinAssets.TextFieldReadonly");
        StringAssert.Contains(styles, "SkinAssets.MultilineNormal");
        StringAssert.Contains(styles, "SkinAssets.MultilineFocused");
        foreach (var state in new[] { "Unchecked", "Checked", "Disabled", "DisabledChecked" })
            StringAssert.Contains(styles, "SkinAssets.Checkbox" + state);
        StringAssert.Contains(styles, "SkinAssets.RadioUnselected");
        StringAssert.Contains(styles, "SkinAssets.RadioSelected");
        StringAssert.Contains(styles, "<Image x:Name=\"Surface\"");
        StringAssert.Contains(styles, "<skin:PwrFieldSurface");
        StringAssert.Contains(styles, "Style x:Key=\"PwrTextField\"");
        StringAssert.Contains(styles, "Style x:Key=\"PwrMultilineField\"");
        StringAssert.Contains(styles, "SkinAssets.MediumNormal");
        StringAssert.Contains(styles, "SkinAssets.MediumHover");
        StringAssert.Contains(styles, "SkinAssets.MediumSelected");
        StringAssert.Contains(styles, "SkinAssets.MediumDisabled");
    }
}
