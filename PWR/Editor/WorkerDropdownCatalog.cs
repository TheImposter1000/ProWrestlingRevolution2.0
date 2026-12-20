using System;
using System.Collections.Generic;
using System.Linq;

namespace PWR.Editor;

public sealed record WorkerDropdownOption(int Code, string Label);
public enum WorkerHistoryRecordMode { Job, Business }

public sealed record WorkerDropdownDefinition(string Column,int DefaultCode,WorkerDropdownOption[] Options)
{
    public string DefaultLabel=>Options.First(o=>o.Code==DefaultCode).Label;
    public int? Code(string? label)=>Options.FirstOrDefault(o=>o.Label==label)?.Code;
    public string Label(int? code)=>Options.FirstOrDefault(o=>o.Code==code)?.Label??(code.HasValue?$"Invalid stored value ({code})":"Invalid stored value (Null)");
}
public static class WorkerDropdownCatalog
{
    public static readonly IReadOnlyDictionary<string,WorkerDropdownDefinition> Skills=new Dictionary<string,WorkerDropdownDefinition>
    {
        ["Potential.Primary Skills"]=new("PotentialPrimary",0,new WorkerDropdownOption[]{new(0,"Random"),new(1,"Very Low"),new(2,"Low"),new(3,"Below Average"),new(4,"Average"),new(5,"Above Average"),new(6,"High"),new(7,"Very High"),new(8,"Exceptional")}),
        ["Potential.Mental Skills"]=new("PotentialMental",0,new WorkerDropdownOption[]{new(0,"Random"),new(1,"Very Low"),new(2,"Low"),new(3,"Below Average"),new(4,"Average"),new(5,"Above Average"),new(6,"High"),new(7,"Very High"),new(8,"Exceptional")}),
        ["Potential.Performance Skills"]=new("PotentialPerformance",0,new WorkerDropdownOption[]{new(0,"Random"),new(1,"Very Low"),new(2,"Low"),new(3,"Below Average"),new(4,"Average"),new(5,"Above Average"),new(6,"High"),new(7,"Very High"),new(8,"Exceptional")}),
        ["Potential.Fundamental Skills"]=new("PotentialFundamental",0,new WorkerDropdownOption[]{new(0,"Random"),new(1,"Very Low"),new(2,"Low"),new(3,"Below Average"),new(4,"Average"),new(5,"Above Average"),new(6,"High"),new(7,"Very High"),new(8,"Exceptional")}),
        ["Potential.Physical Abilities"]=new("PotentialPhysical",0,new WorkerDropdownOption[]{new(0,"Random"),new(1,"Very Low"),new(2,"Low"),new(3,"Below Average"),new(4,"Average"),new(5,"Above Average"),new(6,"High"),new(7,"Very High"),new(8,"Exceptional")}),
        ["Potential.Play By Play"]=new("PotentialAnnouncing",0,new WorkerDropdownOption[]{new(0,"Random"),new(1,"Very Low"),new(2,"Low"),new(3,"Below Average"),new(4,"Average"),new(5,"Above Average"),new(6,"High"),new(7,"Very High"),new(8,"Exceptional")}),
        ["Potential.Colour"]=new("PotentialColour",0,new WorkerDropdownOption[]{new(0,"Random"),new(1,"Very Low"),new(2,"Low"),new(3,"Below Average"),new(4,"Average"),new(5,"Above Average"),new(6,"High"),new(7,"Very High"),new(8,"Exceptional")}),
        ["Potential.Refereeing"]=new("PotentialRefereeing",0,new WorkerDropdownOption[]{new(0,"Random"),new(1,"Very Low"),new(2,"Low"),new(3,"Below Average"),new(4,"Average"),new(5,"Above Average"),new(6,"High"),new(7,"Very High"),new(8,"Exceptional")}),
        ["Scouting.In Ring"]=new("ScoutingInRing",0,new WorkerDropdownOption[]{new(0,"None"),new(1,"Very Minor"),new(2,"Minor"),new(3,"Medium"),new(4,"Major"),new(5,"Full")}),
        ["Scouting.Physical"]=new("ScoutingPhysical",0,new WorkerDropdownOption[]{new(0,"None"),new(1,"Very Minor"),new(2,"Minor"),new(3,"Medium"),new(4,"Major"),new(5,"Full")}),
        ["Scouting.Entertainment"]=new("ScoutingEntertainment",0,new WorkerDropdownOption[]{new(0,"None"),new(1,"Very Minor"),new(2,"Minor"),new(3,"Medium"),new(4,"Major"),new(5,"Full")}),
        ["Scouting.Broadcasting"]=new("ScoutingBroadcasting",0,new WorkerDropdownOption[]{new(0,"None"),new(1,"Very Minor"),new(2,"Minor"),new(3,"Medium"),new(4,"Major"),new(5,"Full")}),
        ["Scouting.Refereeing"]=new("ScoutingRefereeing",0,new WorkerDropdownOption[]{new(0,"None"),new(1,"Very Minor"),new(2,"Minor"),new(3,"Medium"),new(4,"Major"),new(5,"Full")}),
    };
    public static readonly IReadOnlyDictionary<string,WorkerDropdownDefinition> Business=new Dictionary<string,WorkerDropdownDefinition>
    {
        ["OwnerMinimumAge"]=new("OwnerMinAge",0,new WorkerDropdownOption[]{new(0,"No Limit"),new(25,"25"),new(30,"30"),new(35,"35"),new(40,"40"),new(45,"45"),new(50,"50"),new(55,"55"),new(60,"60"),new(65,"65")}),
        ["OwnerPersonalWealth"]=new("PersonalWealth",4,new WorkerDropdownOption[]{new(0,"Extremely Poor"),new(1,"Very Poor"),new(2,"Poor"),new(3,"Below Average"),new(4,"Normal"),new(5,"Comfortable"),new(6,"Wealthy"),new(7,"Very Wealthy"),new(8,"Extremely Wealthy"),new(9,"Billionaire")}),
        ["OwnerMinCompanySize"]=new("MinCompanySize",1,new WorkerDropdownOption[]{new(1,"Local"),new(2,"Territorial"),new(3,"Regional"),new(4,"National"),new(5,"Continental"),new(6,"International"),new(7,"Global")}),
        ["OwnerMaxCompanySize"]=new("MaxCompanySize",7,new WorkerDropdownOption[]{new(1,"Local"),new(2,"Territorial"),new(3,"Regional"),new(4,"National"),new(5,"Continental"),new(6,"International"),new(7,"Global")}),
        ["OwnerRosterSize"]=new("RosterSize",3,new WorkerDropdownOption[]{new(1,"Very Small"),new(2,"Small"),new(3,"Medium"),new(4,"Large"),new(5,"Very Large")}),
        ["OwnerOtherCompanies"]=new("OtherCompanies",4,new WorkerDropdownOption[]{new(1,"Very Hostile"),new(2,"Hostile"),new(3,"Competitive"),new(4,"Normal"),new(5,"Friendly"),new(6,"Cooperative"),new(7,"Very Cooperative")}),
        ["OwnerPatience"]=new("Patience",3,new WorkerDropdownOption[]{new(1,"Very Low"),new(2,"Low"),new(3,"Medium"),new(4,"High"),new(5,"Very High")}),
        ["OwnerRosterTurnover"]=new("RosterTurnover",3,new WorkerDropdownOption[]{new(1,"Very Low"),new(2,"Low"),new(3,"Medium"),new(4,"High"),new(5,"Very High")}),
        ["OwnerFinance"]=new("Finance",4,new WorkerDropdownOption[]{new(1,"Extremely Frugal"),new(2,"Very Frugal"),new(3,"Frugal"),new(4,"Average"),new(5,"Generous"),new(6,"Very Generous"),new(7,"Extravagant")}),
        ["OwnerStylePreference"]=new("StylePreference",0,new WorkerDropdownOption[]{new(0,"Any"),new(1,"Territorial Wrestling"),new(2,"Golden Age Spectacle"),new(3,"New Generation"),new(4,"Attitude Entertainment"),new(5,"Ruthless Aggression"),new(6,"Family Entertainment"),new(7,"Modern Mainstream"),new(8,"Monday Night Spectacle"),new(9,"Extreme Underground"),new(10,"Pure Wrestling"),new(11,"Modern Alternative"),new(12,"High Impact Wrestling"),new(13,"British Technical Wrestling"),new(14,"Classic Strong Style"),new(15,"King's Road"),new(16,"Modern Puroresu"),new(17,"Classic Joshi"),new(18,"Modern Joshi"),new(19,"Traditional Lucha Libre"),new(20,"Lucha Spectacle"),new(21,"Cinematic Wrestling"),new(22,"Comedy and Variety"),new(23,"Shoot Style Wrestling"),new(24,"Deathmatch Wrestling"),new(25,"Women's Independent Wrestling")}),
        ["OwnerSpecialism"]=new("OwnerSpecialism",0,new WorkerDropdownOption[]{new(0,"None"),new(1,"Men's Wrestling"),new(2,"Women's Wrestling"),new(3,"Financial Management"),new(4,"Talent Acquisition"),new(5,"Talent Development"),new(6,"Marketing and Promotion"),new(7,"Business Negotiations"),new(8,"Broadcasting and Media"),new(9,"Merchandise"),new(10,"Production"),new(11,"International Expansion"),new(12,"Business Relationships")}),
        ["HeadBookerMinimumAge"]=new("BookerMinAge",0,new WorkerDropdownOption[]{new(0,"No Limit"),new(25,"25"),new(30,"30"),new(35,"35"),new(40,"40"),new(45,"45"),new(50,"50"),new(55,"55"),new(60,"60"),new(65,"65")}),
        ["HeadBookerHiringPreference"]=new("HiringPreference",0,new WorkerDropdownOption[]{new(0,"No Bias"),new(1,"Big Athletes"),new(2,"Bigger Workers"),new(3,"Charismatic Talkers"),new(4,"Flashy Flyers"),new(5,"High Fundamental Skills"),new(6,"High Mental Skills"),new(7,"High Performance Skills"),new(8,"High Physical Abilities"),new(9,"High Primary Skills"),new(10,"Impressive Athletes"),new(11,"Impressive Physiques"),new(12,"Legit Tough Guys"),new(13,"Ring Generals"),new(14,"Rugged Veterans"),new(15,"Smaller Workers"),new(16,"Star Quality"),new(17,"Young Raw Talent"),new(18,"Established Stars"),new(19,"High Potential"),new(20,"Local Talent"),new(21,"International Talent"),new(22,"Former Employees"),new(23,"Unknown Talent")}),
        ["HeadBookerFiringPreference"]=new("FiringPreference",0,new WorkerDropdownOption[]{new(0,"No Bias"),new(1,"Older Workers"),new(2,"Inexperienced Workers"),new(3,"Low Potential"),new(4,"Low Primary Skills"),new(5,"Low Mental Skills"),new(6,"Low Performance Skills"),new(7,"Low Fundamental Skills"),new(8,"Low Physical Abilities"),new(9,"Low Star Quality"),new(10,"Poor Physical Appearance"),new(11,"Low Popularity"),new(12,"Expensive Workers"),new(13,"Injury Prone Workers"),new(14,"Problematic Workers"),new(15,"Underperforming Workers"),new(16,"Workers Unsuitable for the Product")}),
        ["HeadBookerTitleReigns"]=new("TitleReigns",0,new WorkerDropdownOption[]{new(0,"Regular"),new(1,"Arch Conservative"),new(2,"Conservative"),new(3,"Modernist"),new(4,"Ultra Modernist"),new(5,"Crash TV")}),
        ["HeadBookerSpecialism"]=new("BookerSpecialism",0,new WorkerDropdownOption[]{new(0,"None"),new(1,"Men's Wrestling"),new(2,"Women's Wrestling"),new(3,"Talent Development"),new(4,"Star Creation"),new(5,"Storytelling"),new(6,"Character Development"),new(7,"Match Booking"),new(8,"Championship Booking"),new(9,"Tag Team Wrestling"),new(10,"Long Term Booking"),new(11,"Television Booking"),new(12,"Event Booking"),new(13,"Gimmick Development"),new(14,"Audience Engagement")}),
    };
    public static readonly WorkerDropdownDefinition[] Quick=
    {
        new("Quick0",4,new WorkerDropdownOption[]{new(0,"Trainee"),new(1,"Rookie"),new(2,"Young"),new(3,"Mid Career"),new(4,"Experienced"),new(5,"Veteran"),new(6,"Retired")}),
        new("Quick1",0,new WorkerDropdownOption[]{new(0,"All Round Wrestler"),new(1,"Entertainer"),new(2,"Comedy Wrestler"),new(3,"Powerhouse"),new(4,"Impactful Wrestler"),new(5,"Striker"),new(6,"Brawler"),new(7,"Hardcore Wrestler"),new(8,"Psychopath"),new(9,"Luchador"),new(10,"High Flyer"),new(11,"Technician"),new(12,"Technician Flyer"),new(13,"Technician Striker"),new(14,"Daredevil"),new(15,"MMA Crossover"),new(16,"Play by Play Announcer"),new(17,"Colour Commentator"),new(18,"Manager"),new(19,"Personality"),new(20,"Referee"),new(21,"Road Agent")}),
        new("Quick2",5,new WorkerDropdownOption[]{new(0,"Whose skills are terrible"),new(1,"Whose skills are poor"),new(2,"Whose skills are below average"),new(3,"Whose skills are average"),new(4,"Whose skills are decent"),new(5,"Whose skills are strong"),new(6,"Whose skills are excellent"),new(7,"Whose skills are exceptional"),new(8,"Whose skills are world class")}),
        new("Quick3",3,new WorkerDropdownOption[]{new(0,"Of terrible athleticism"),new(1,"Of poor athleticism"),new(2,"Of below average athleticism"),new(3,"Of average athleticism"),new(4,"Of above average athleticism"),new(5,"Of good athleticism"),new(6,"Of excellent athleticism"),new(7,"Of exceptional athleticism"),new(8,"Of world class athleticism")}),
        new("Quick4",4,new WorkerDropdownOption[]{new(0,"Who is terrible at entertaining"),new(1,"Who is poor at entertaining"),new(2,"Who is below average at entertaining"),new(3,"Who is moderately entertaining"),new(4,"Who is quite entertaining"),new(5,"Who is very entertaining"),new(6,"Who is exceptionally entertaining"),new(7,"Who is a natural entertainer"),new(8,"Who is a world class entertainer")}),
        new("Quick5",2,new WorkerDropdownOption[]{new(0,"Who has a poor look"),new(1,"Who has a nondescript look"),new(2,"Who looks OK"),new(3,"Who is good looking"),new(4,"Who is very good looking"),new(5,"Who is extremely good looking"),new(6,"Who is very menacing"),new(7,"Who is extremely menacing"),new(8,"Who looks like a star"),new(9,"Who looks like a superstar"),new(10,"Who oozes star quality")}),
    };
    public static readonly WorkerDropdownDefinition JobHistory=new("EmploymentType",1,new WorkerDropdownOption[]{new(1,"Normal"),new(2,"Loan"),new(3,"Trade"),new(4,"Tour"),new(5,"Developmental")});
    public static readonly WorkerDropdownDefinition BusinessHistory=new("EmploymentType",1,new WorkerDropdownOption[]{new(1,"Owner"),new(2,"Head Booker"),new(3,"Owner and Head Booker"),new(4,"Executive"),new(5,"Creative Team Member"),new(6,"Talent Relations")});
    public static WorkerDropdownDefinition History(WorkerHistoryRecordMode mode)=>mode==WorkerHistoryRecordMode.Job?JobHistory:BusinessHistory;
}
