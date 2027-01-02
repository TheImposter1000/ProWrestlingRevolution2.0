using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PWR.Tests;

[TestClass]
public sealed class TextFieldInsetTests
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    [TestMethod]
    public void SharedInputStylesUseThreePixelHorizontalInsets()
    {
        var styles = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "PwrStyles.xaml"));
        foreach (var key in new[] { "PwrTextField", "PwrMultilineField" })
        {
            var style = styles.Descendants(Wpf + "Style").Single(s => (string?)s.Attribute(X + "Key") == key);
            Assert.AreEqual("3,0", (string?)style.Elements(Wpf + "Setter").Single(s => (string?)s.Attribute("Property") == "Padding").Attribute("Value"));
        }
        var comboText = styles.Descendants(Wpf + "ContentPresenter").Where(c => (string?)c.Attribute(X + "Name") == "ContentSite").ToArray();
        Assert.AreEqual(4, comboText.Length);
        Assert.IsTrue(comboText.All(c => (string?)c.Attribute("Margin") == "3,0"));
        var editable = styles.Descendants(Wpf + "TextBox").Where(c => (string?)c.Attribute(X + "Name") == "PART_EditableTextBox").ToArray();
        Assert.AreEqual(4, editable.Length);
        Assert.IsTrue(editable.All(c => (string?)c.Attribute("Margin") == "3,0"));
    }

    [TestMethod]
    public void AvatarInputsAndCompanySearchDoNotOverrideStandardInsets()
    {
        var avatar = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "AvatarSelectionView.xaml"));
        var inputs = avatar.Descendants(Wpf + "TextBox").ToArray();
        Assert.AreEqual(2, inputs.Length);
        Assert.IsTrue(inputs.All(c => (string?)c.Attribute("Padding") == "3,0"));
        var company = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "CompanySelectionView.xaml"));
        var hint = company.Descendants(Wpf + "TextBlock").Single(c => (string?)c.Attribute("Text") == "Filter company...");
        Assert.AreEqual("3,0", (string?)hint.Attribute("Margin"));
    }
}
