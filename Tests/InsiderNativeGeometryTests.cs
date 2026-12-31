using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Services;
using PWR.ViewModels;
using PWR.Views;

namespace PWR.Tests;

[TestClass]
public sealed class InsiderNativeGeometryTests
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Designer = "http://schemas.microsoft.com/expression/blend/2008";

    private static XElement Root(string file) =>
        XDocument.Load(Path.Combine(AppContext.BaseDirectory, file + ".xaml")).Root!;

    private static void Rect(XElement element, int left, int top, int width, int height)
    {
        Assert.AreEqual(left.ToString(), (string?)element.Attribute("Canvas.Left"));
        Assert.AreEqual(top.ToString(), (string?)element.Attribute("Canvas.Top"));
        Assert.AreEqual(width.ToString(), (string?)element.Attribute("Width"));
        Assert.AreEqual(height.ToString(), (string?)element.Attribute("Height"));
    }

    [TestMethod]
    public void GameplayFrameImageBindingsResolveToViewModelProperties()
    {
        var images = Root("GameShellView").Elements(Wpf + "Canvas").Single().Elements(Wpf + "Image");
        foreach (var binding in new[] { "TopBackground", "AmBackground", "InformationBackground" })
        {
            Assert.IsTrue(images.Any(i => (string?)i.Attribute("Source") == "{Binding " + binding + "}"), binding);
            Assert.IsNotNull(typeof(GameShellViewModel).GetProperty(binding), binding + " must exist on the view model.");
        }
    }

    [TestMethod]
    public void FrameworkUsesNativeRegionsWithoutAnInnerViewbox()
    {
        var shell = Root("GameShellView");
        Assert.IsFalse(shell.Descendants(Wpf + "Viewbox").Any());
        var canvas = shell.Elements(Wpf + "Canvas").Single();
        Assert.AreEqual("1672", (string?)canvas.Attribute("Width"));
        Assert.AreEqual("941", (string?)canvas.Attribute("Height"));
        var images = canvas.Elements(Wpf + "Image").ToArray();
        Rect(images.Single(i => (string?)i.Attribute("Source") == "{Binding TopBackground}"), 80, 0, 1592, 64);
        Rect(images.Single(i => (string?)i.Attribute("Source") == "{Binding AmBackground}"), 0, 0, 80, 941);
        Rect(images.Single(i => (string?)i.Attribute("Source") == "{Binding InformationBackground}"), 80, 861, 1592, 80);
        Rect(canvas.Elements(Wpf + "ContentControl").Single(), 80, 64, 1592, 797);
        Assert.IsFalse(canvas.Elements(Wpf + "Button").Any(b => ((string?)b.Attribute("ToolTip"))?.Contains("Sound") == true));
        Assert.AreEqual("DownOnly", (string?)Root("MainWindow").Descendants(Wpf + "Viewbox").Single().Attribute("StretchDirection"));
    }

    [TestMethod]
    public void InsiderPagesUseNativeViewportAndKeepAllTenMagazineHotspots()
    {
        foreach (var page in new[] { "NewsView", "InsiderWebsiteView", "InsiderNewsPage", "InsiderDiaryPage",
            "InsiderAwardsPage", "InsiderPower500Page", "InsiderHallPage", "InsiderImmortalsPage",
            "InsiderOnThisDayPage", "InsiderPendingPage" })
        {
            var root = Root(page);
            Assert.AreEqual("1592", (string?)root.Attribute(Designer + "DesignWidth"), page);
            Assert.AreEqual("797", (string?)root.Attribute(Designer + "DesignHeight"), page);
            if (page == "InsiderWebsiteView") continue;
            var canvas = root.Elements(Wpf + "Canvas").Single();
            Assert.AreEqual("1592", (string?)canvas.Attribute("Width"), page);
            Assert.AreEqual("797", (string?)canvas.Attribute("Height"), page);
            var background = canvas.Elements(Wpf + "Image").First();
            Assert.AreEqual("1592", (string?)background.Attribute("Width"), page);
            Assert.AreEqual("797", (string?)background.Attribute("Height"), page);
        }

        var nav = Root("NewsView").Elements(Wpf + "Canvas").Single().Elements(Wpf + "Button")
            .Where(b => ((string?)b.Attribute("Command"))?.StartsWith("{Binding Select", StringComparison.Ordinal) == true)
            .ToArray();
        Assert.AreEqual(10, nav.Length);
        foreach (var button in nav)
        {
            Assert.AreEqual("1390", (string?)button.Attribute("Canvas.Left"));
            Assert.AreEqual("202", (string?)button.Attribute("Width"));
        }
    }

    [STATestMethod]
    public void PrestigePortraitsUseDifferentNativeFrameInteriors()
    {
        var snapshot = NewsDesignData.Preview();
        var news = new NewsViewModel(snapshot);
        var hall = new InsiderWebsitePageViewModel(InsiderSection.HallOfFame, news, snapshot.Archive, () => { });
        Assert.AreEqual(856d, hall.FirstX);
        Assert.AreEqual(180d, hall.PortraitWidth);
        hall.SelectedHall = hall.HallEntries.Single(h => h.IsTag);
        Assert.AreEqual(585d, hall.FirstX);
        Assert.AreEqual(1127d, hall.SecondX);
        var immortals = new InsiderWebsitePageViewModel(InsiderSection.HallOfImmortals, news, snapshot.Archive, () => { });
        Assert.AreEqual(247d, immortals.PortraitWidth);
        Assert.AreEqual(229d, immortals.PortraitHeight);
        immortals.SelectedHall = immortals.HallEntries.Single(h => h.IsTag);
        Assert.AreEqual(610d, immortals.FirstX);
        Assert.AreEqual(1055d, immortals.SecondX);
        Assert.AreEqual(230d, immortals.PortraitWidth);
    }
}
