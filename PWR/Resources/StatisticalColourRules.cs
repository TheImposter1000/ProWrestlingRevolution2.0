namespace PWR.Resources;

// Presentation only. Gameplay and AI must never use these classifications as modifiers.
public sealed record StatisticalColourBand(int Minimum,int Maximum,string ReferenceClassification,string ColourName,string Hex);
public static class StatisticalColourRules
{
    // TODO(PWR-CP-08): Verify proposed shades on actual WPF backgrounds; use one shared presentation service.
    // Finalize conversion of non-integer displayed ratings in the relevant display formatter.
    public static IReadOnlyList<StatisticalColourBand> Bands {get;}=Array.AsReadOnly(new StatisticalColourBand[]
    {
        new(0,19,"Essentially Unskilled","Red","#C0392B"),
        new(20,39,"Weak","Orange","#E67E22"),
        new(40,54,"Below Average / Developing","Yellow","#EAC54F"),
        new(55,64,"Competent","Light Green","#A4C65A"),
        new(65,74,"Good","Green","#579F48"),
        new(75,84,"Very Good","Teal","#348D82"),
        new(85,89,"Excellent","Light Blue","#3498DB"),
        new(90,94,"Elite / World Class","Royal Blue","#4059BE"),
        new(95,99,"Exceptional / Generational","Purple","#8055C5"),
        new(100,100,"Pinnacle","Gold","#F5D547")
    });
    public static StatisticalColourBand ForScore(int displayedScore)
    {
        if(displayedScore is <0 or >100)throw new ArgumentOutOfRangeException(nameof(displayedScore));
        return Bands.Single(b=>displayedScore>=b.Minimum&&displayedScore<=b.Maximum);
    }
}
