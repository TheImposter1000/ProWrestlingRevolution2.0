using System;
using System.Linq;
using System.IO;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Editor;
using PWR.Resources;
using PWR.ViewModels;

namespace PWR.Tests;

[TestClass]
public sealed class HistoricalEditorTests
{
    private static readonly WorkerOption[] Workers =
        [new(0, ""), new(42, "Existing Worker")];

    [TestMethod]
    public void BlankWorkerWithCustomNameStoresMinusOneAndRealWorkerKeepsItsUid()
    {
        Assert.IsTrue(HistoricalWorkerReference.TryAppearance(0, " Former Wrestler ", Workers, out int uid, out var name));
        Assert.AreEqual(-1, uid);
        Assert.AreEqual("Former Wrestler", name);
        Assert.IsTrue(HistoricalWorkerReference.TryAppearance(0, "Another Wrestler", Workers, out uid, out name));
        Assert.AreEqual(-1, uid);
        Assert.AreEqual("Another Wrestler", name);
        Assert.IsTrue(HistoricalWorkerReference.TryAppearance(42, "Ignored", Workers, out uid, out name));
        Assert.AreEqual(42, uid);
        Assert.AreEqual("Existing Worker", name);
        Assert.IsFalse(HistoricalWorkerReference.TryAppearance(0, "", Workers, out _, out _));
        Assert.IsFalse(HistoricalWorkerReference.TryAppearance(43, "Unknown", Workers, out _, out _));
    }

    [TestMethod]
    public void HistoricalResultNotesRoundTripTwoDistinctWorkersSharingMinusOne()
    {
        MatchCompetitorDraft[] competitors =
        [
            new(-1, "Historical A", 1, 1, 80),
            new(-1, "Historical B", 2, 1, 81),
            new(-1, "Historical C", 3, 2, 75),
            new(42, "Existing Worker", 4, 2, 78)
        ];
        var notes = HistoricalWorkerReference.SaveResultNotes("Original notes", competitors[1], competitors[2]);
        Assert.IsTrue(notes.Contains("Historical B", StringComparison.Ordinal));
        Assert.IsTrue(notes.Contains("Historical C", StringComparison.Ordinal));
        Assert.AreEqual("Original notes", HistoricalWorkerReference.UserNotes(notes));
        Assert.AreEqual<int?>(2, HistoricalWorkerReference.RestoreResultOrder(-1, notes, "victor", competitors, 1));
        Assert.AreEqual<int?>(3, HistoricalWorkerReference.RestoreResultOrder(-1, notes, "defeated", competitors, 1));
        Assert.AreEqual<int?>(4, HistoricalWorkerReference.RestoreResultOrder(42, notes, "defeated", competitors, 1));
        Assert.IsNull(HistoricalWorkerReference.RestoreResultOrder(-1, "", "victor", competitors, 1));
        Assert.AreEqual("Original notes", HistoricalWorkerReference.SaveResultNotes(notes, competitors[3], null));
    }

    [TestMethod]
    public void LineageUsesCustomNamesWithoutCreatingWorkerRecords()
    {
        Assert.IsTrue(HistoricalWorkerReference.TryHolder(0, "Historical Champion", Workers, out int uid, out var name));
        Assert.AreEqual(-1, uid);
        Assert.AreEqual("Historical Champion", name);
        Assert.IsTrue(HistoricalWorkerReference.TryHolder(-1, "Tag Partner", Workers, out uid, out name));
        Assert.AreEqual(-1, uid);
        Assert.AreEqual("Tag Partner", name);
        Assert.IsTrue(HistoricalWorkerReference.TryHolder(42, "", Workers, out uid, out name));
        Assert.AreEqual(42, uid);
        Assert.AreEqual("Existing Worker", name);
        Assert.IsTrue(HistoricalWorkerReference.TryHolder(0, "", Workers, out uid, out name));
        Assert.AreEqual(0, uid);
        Assert.IsFalse(HistoricalWorkerReference.TryHolder(-1, "", Workers, out _, out _));
    }

    [TestMethod]
    public void TelevisionAndEventsCanShareIdsAndShowOnlyUnprefixedCompanyNames()
    {
        HistoricalShowDefinition[] events = [new(1, 5, "Grand Spectacle"), new(2, 6, "Other Event")];
        HistoricalShowDefinition[] television = [new(1, 5, "Prime Time"), new(3, 6, "Other TV")];
        var eventOptions = HistoricalShowLinks.Options(1, 5, events, television);
        var tvOptions = HistoricalShowLinks.Options(2, 5, events, television);
        Assert.AreEqual("Grand Spectacle", eventOptions.Single(o => o.Code == 1).Label);
        Assert.AreEqual("Prime Time", tvOptions.Single(o => o.Code == 1).Label);
        Assert.AreEqual("Prime Time", HistoricalShowLinks.Options(3, 5, events, television).Single(o => o.Code == 1).Label);
        Assert.AreEqual(2, tvOptions.Count);
        Assert.AreEqual(2, eventOptions.Count);
    }

    [TestMethod]
    public void SharedDatePickerUsesEditableTextAndDedicatedCalendarButton()
    {
        var styles = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "PwrStyles.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var date = styles.Descendants(wpf + "Style").Single(s => (string?)s.Attribute(x + "Key") == "PwrDatePicker");
        var text = date.Descendants(wpf + "DatePickerTextBox").Single();
        Assert.AreEqual("PART_TextBox", (string?)text.Attribute(x + "Name"));
        Assert.AreEqual("False", (string?)text.Attribute("IsReadOnly"));
        Assert.AreEqual("True", (string?)text.Attribute("IsHitTestVisible"));
        Assert.IsTrue(date.Descendants(wpf + "Button").Any(b => (string?)b.Attribute(x + "Name") == "CalendarLaunchButton"));
        Assert.IsTrue(PwrDatePickerBehavior.TryParseFlexibleDate("1/1/2010", out var parsed));
        Assert.AreEqual(new DateTime(2010, 1, 1), parsed);
        Assert.IsFalse(PwrDatePickerBehavior.TryParseFlexibleDate("not a date", out _));
    }

    [TestMethod]
    public void ShowHistoryResultDropdownsUseCompetitorsAndShowNameHasPadding()
    {
        var view = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "ShowHistoryEditorView.xaml"));
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        foreach (var property in new[] { "MVictorOrder", "MDefeatedOrder" })
        {
            var combo = view.Descendants(wpf + "ComboBox").Single(c =>
                ((string?)c.Attribute("SelectedValue"))?.Contains(property, StringComparison.Ordinal) == true);
            Assert.AreEqual("{Binding CompetitorResultOptions}", (string?)combo.Attribute("ItemsSource"));
        }
        var showName = view.Descendants(wpf + "TextBox").Single(t =>
            ((string?)t.Attribute("Text"))?.StartsWith("{Binding ShowName,", StringComparison.Ordinal) == true);
        Assert.AreEqual("8,5", (string?)showName.Attribute("Padding"));
        Assert.IsTrue(view.Descendants(wpf + "TextBox").Any(t =>
            ((string?)t.Attribute("Text"))?.Contains("MCompCustomName", StringComparison.Ordinal) == true));
    }
}
