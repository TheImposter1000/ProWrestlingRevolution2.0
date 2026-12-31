using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using PWR.Editor;
using PWR.Gameplay.Contracts;
using PWR.Services;

namespace PWR.Views;

public partial class PwrContractOfferWindow : Window
{
    public ContractTerms? Offer { get; private set; }

    public PwrContractOfferWindow(string worker,ContractNegotiationContext context)
    {
        InitializeComponent();
        WorkerHeading.Text = worker.ToUpperInvariant();
        InterestText.Text = context.InitialInterest;
        MarketText.Text = $"Market value: {context.AppearanceMarket:C0} per appearance  |  {context.MonthlyMarket:C0} monthly";
        if (context.Offer is { } previous)
            OfferStatus.Text = previous.Response == OfferResponse.Pending
                ? $"Offer under consideration until {previous.DueDate:dd MMM yyyy}."
                : previous.Feedback;
        var t = context.Offer is { Response: OfferResponse.Pending or OfferResponse.Counteroffer or OfferResponse.Rejected } existing
            ? existing.Terms : context.Current.Terms;
        Select(Kind,DatabaseClassificationCatalog.Contract.ContractTypeOptions,(int)t.Kind);
        Select(Duration,DatabaseClassificationCatalog.Contract.ExpiresInOptions.Where(o=>o.Code!=0),t.Months);
        Select(Pay,DatabaseClassificationCatalog.Contract.PayOptions,(int)t.Pay);
        Select(Appearances,DatabaseClassificationCatalog.Contract.AppearancesLeftOptions,t.Appearances??0);
        Select(BonusType,DatabaseClassificationCatalog.Contract.BonusTypeOptions,(int)t.Bonus);
        Select(Merchandise,DatabaseClassificationCatalog.Contract.MerchandiseCutOptions,t.MerchandiseCut);
        Select(Usage,DatabaseClassificationCatalog.Contract.RosterUsageOptions,t.RosterUsage);
        Select(Intended,DatabaseClassificationCatalog.Contract.IntendedRoleOptions,t.IntendedRole);
        Select(Shows,DatabaseClassificationCatalog.Contract.ShowsControlOptions.Where(o=>o.Code<=3),ContractRules.ToLegacyShows(t.Shows));
        Wage.Text = Format(t.Wage); Downside.Text = Format(t.Downside);
        SigningBonus.Text = Format(t.SigningBonus); BonusAmount.Text = Format(t.BonusAmount);
        Exclusive.IsChecked=t.Exclusive; IronClad.IsChecked=t.IronClad; Creative.IsChecked=t.CreativeControl;
        Veto.IsChecked=t.HiringVeto; Matching.IsChecked=t.WageMatching; Travel.IsChecked=t.TravelCover; Touring.IsChecked=t.Touring;
        Kind.SelectionChanged += (_,_)=>UpdateDuration();
        Pay.SelectionChanged += (_,_)=>UpdatePay();
        BonusType.SelectionChanged += (_,_)=>UpdateBonus();
        UpdateDuration(); UpdatePay(); UpdateBonus();
    }
    private static string Format(decimal value) => value.ToString("0.##",CultureInfo.InvariantCulture);
    private static void Select(ComboBox box,IEnumerable<WorkerOption> options,int code)
    { box.ItemsSource=options.ToArray(); box.SelectedValue=code; }
    private static int Code(ComboBox box) => box.SelectedValue is int code ? code : throw new ArgumentException("Select every contract classification.");
    private static decimal D(TextBox box)
    {
        if (!decimal.TryParse(box.Text,NumberStyles.Number,CultureInfo.InvariantCulture,out var amount) || amount<0)
            throw new ArgumentException("Enter a nonnegative numeric amount in each compensation field.");
        return amount;
    }
    private void UpdateDuration()
    {
        bool ongoing = Kind.SelectedValue is 2;
        Duration.IsEnabled = !ongoing;
        if (ongoing) Duration.SelectedValue = -1;
        else if (Duration.SelectedValue is -1) Duration.SelectedValue = 12;
    }
    private void UpdatePay()
    { Downside.IsEnabled = Pay.SelectedValue is 1; if (!Downside.IsEnabled) Downside.Text="0"; }
    private void UpdateBonus()
    { BonusAmount.IsEnabled = BonusType.SelectedValue is not 0; if (!BonusAmount.IsEnabled) BonusAmount.Text="0"; }
    private void Submit_Click(object sender,RoutedEventArgs e)
    {
        try
        {
            var appearances=Code(Appearances);
            Offer=new((ContractKind)Code(Kind),(ContractPay)Code(Pay),D(Wage),Code(Duration),Exclusive.IsChecked==true,
                appearances==0?null:appearances,D(Downside),(ContractBonus)Code(BonusType),D(BonusAmount),
                Code(Merchandise),Code(Usage),Code(Intended),ContractRules.FromLegacyShows(Code(Shows)),IronClad.IsChecked==true,
                Creative.IsChecked==true,Veto.IsChecked==true,Matching.IsChecked==true,Travel.IsChecked==true,
                D(SigningBonus),Touring.IsChecked==true);
            ContractRules.Validate(Offer);
            DialogResult=true;
        }
        catch (ArgumentException ex) { ErrorText.Text=ex.Message; }
        catch (InvalidOperationException ex) { ErrorText.Text=ex.Message; }
    }
}
