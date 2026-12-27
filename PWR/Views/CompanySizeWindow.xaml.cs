using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Editor;
using PWR.ViewModels;

namespace PWR.Views;

public partial class CompanySizeWindow : Window
{
    private readonly IReadOnlyDictionary<string, int> _ratings;
    private readonly int _limitSize;

    public CompanySizeWindow(
        string companyName,
        string? homeLocation,
        IReadOnlyDictionary<string, int> ratings,
        int limitSize = 0)
    {
        InitializeComponent();

        _ratings = ratings;
        _limitSize = limitSize;

        var regions = DatabaseClassificationCatalog.WorkerProfile.BasedIn
            .Where(o => o.Code is >= 9 and <= 80)
            .Select(o => o.Label)
            .ToArray();

        BaseRegionCombo.ItemsSource = regions;

        var initial = regions.FirstOrDefault(r =>
            !string.IsNullOrWhiteSpace(homeLocation) &&
            r.Equals(homeLocation.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? regions.FirstOrDefault();

        BaseRegionCombo.SelectedItem = initial;
        RefreshForRegion(initial);
    }

    public static void ShowFor(
        string companyName,
        string? homeLocation,
        IReadOnlyDictionary<string, int> ratings,
        int limitSize = 0)
    {
        var dialog = new CompanySizeWindow(companyName, homeLocation, ratings, limitSize);

        var owner = Application.Current?.Windows
            .OfType<Window>()
            .FirstOrDefault(w => w.IsActive && w.IsVisible)
            ?? Application.Current?.MainWindow;

        if (owner is not null && owner != dialog && owner.IsVisible)
        {
            dialog.Owner = owner;
            dialog.Width = Math.Min(1380, owner.ActualWidth * 0.92);
            dialog.Height = dialog.Width * (941.0 / 1672.0);
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            dialog.Width = Math.Min(1380, SystemParameters.WorkArea.Width * 0.9);
            dialog.Height = dialog.Width * (941.0 / 1672.0);
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        dialog.ShowDialog();
    }

    private void BaseRegionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        RefreshForRegion(BaseRegionCombo.SelectedItem as string);
    }

    private void RefreshForRegion(string? region)
    {
        var info = CompanySizeEngine.GetMarketInfo(region);
        var uncapped = CompanySizeEngine.Calculate(region, _ratings, 0);
        var finalSize = CompanySizeEngine.Calculate(region, _ratings, _limitSize);

        var regionName = info?.Region ?? "your home region";
        var marketLabel = info?.MarketLabel ?? "your home market";
        var marketUpper = marketLabel.ToUpperInvariant();
        var required = info?.Required ?? 1;
        var total = info?.TotalRegions ?? 1;
        var continent = info?.Continent ?? "your home continent";
        var expansionList = info is not null ? FormatOrList(info.ExpansionRegions) : "an adjacent expansion region";

        var continentalDesc = info is { HasOtherDomesticMarket: true }
            ? $"CONTINENTAL REACH: Achieve 75 popularity in {regionName}, {required} {marketLabel} regions, and {expansionList}, plus 50 throughout any other {continent} market."
            : $"CONTINENTAL REACH: Achieve 75 popularity throughout all {total} {marketLabel} regions.";

        (string Name, RosterCompanySize Tier, string Description)[] defs =
        [
            ("LOCAL", RosterCompanySize.Local,
                "STARTING OUT: This is the smallest size possible and is achieved simply by being active."),
            ("TERRITORIAL", RosterCompanySize.Territorial,
                $"LAYING THE FOUNDATION: Achieve 20 popularity in your home region of {regionName}."),
            ("REGIONAL", RosterCompanySize.Regional,
                $"EXPANSION: Achieve 40 popularity in your home region of {regionName}, plus 20 in {expansionList}."),
            ("NATIONAL", RosterCompanySize.National,
                $"TAKING {marketUpper}: Achieve 60 popularity in {regionName}, plus 40 in at least {required} {marketLabel} regions including {expansionList}."),
            ("CONTINENTAL", RosterCompanySize.Continental,
                continentalDesc),
            ("INTERNATIONAL", RosterCompanySize.International,
                "INTERNATIONAL EXPANSION: Achieve Continental size and also 65 throughout every region of any overseas market."),
            ("GLOBAL", RosterCompanySize.Global,
                $"GLOBAL DOMINATION: Achieve International size, 80 throughout {marketLabel}, and 80 throughout every region of at least 4 continents.")
        ];

        TextBlock[] tierBlocks = [Row1Tier, Row2Tier, Row3Tier, Row4Tier, Row5Tier, Row6Tier, Row7Tier];
        TextBlock[] descBlocks = [Row1Description, Row2Description, Row3Description, Row4Description, Row5Description, Row6Description, Row7Description];
        TextBlock[] statusBlocks = [Row1Status, Row2Status, Row3Status, Row4Status, Row5Status, Row6Status, Row7Status];

        for (var i = 0; i < 7; i++)
        {
            var d = defs[i];
            var isCurrent = d.Tier == finalSize;
            var isMet = (int)d.Tier <= (int)uncapped;
            var isCapped = isMet && _limitSize is >= 1 and <= 7 && (int)d.Tier > _limitSize;

            string statusText;
            string statusHex;
            string tierHex;

            if (isCurrent)
            {
                statusText = "CURRENT TIER";
                statusHex = "#F2D06B";
                tierHex = "#F2D06B";
            }
            else if (isCapped)
            {
                statusText = "CAPPED";
                statusHex = "#F2A65A";
                tierHex = "#D49B6A";
            }
            else if (isMet)
            {
                statusText = "MET";
                statusHex = "#6CD984";
                tierHex = "#6CD984";
            }
            else
            {
                statusText = "NOT MET";
                statusHex = "#8A8F9E";
                tierHex = "#F2D06B";
            }

            tierBlocks[i].Text = d.Name;
            tierBlocks[i].Foreground = BrushFrom(tierHex);
            descBlocks[i].Text = d.Description;
            statusBlocks[i].Text = statusText;
            statusBlocks[i].Foreground = BrushFrom(statusHex);
        }
    }

    private static string FormatOrList(string[] items) => items.Length switch
    {
        0 => "an adjacent region",
        1 => items[0],
        2 => $"either {items[0]} or {items[1]}",
        _ => $"either {string.Join(", ", items[..^1])}, or {items[^1]}"
    };

    private static SolidColorBrush BrushFrom(string hex) =>
        new((Color)ColorConverter.ConvertFromString(hex));

    private void DragArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            Close();
    }
}