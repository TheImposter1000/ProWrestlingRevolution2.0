using System;
using System.Linq;
using PWR.Services;
using PWR.ViewModels;

namespace PWR.Views;

// The supplied populated mockup is illustrative only. The running page never uses these rows.
public sealed class CompanyDirectoryDesignData : CompanyDirectoryViewModel
{
    public CompanyDirectoryDesignData() : base(Preview()) { }

    public static CompanyDirectorySnapshot Preview()
    {
        var names = new[] { "1,000 Islands Wrestling", "21st Century Wrestling", "5 Star Supreme Wrestling",
            "All Canada Pro Wrestling", "Angel Athletic Association", "Athletic Empire", "Atlantic Proving Ground",
            "Australian Pro Wrestling", "Back Garden Wrestling", "Baltimore Wild", "Battles Of Hell", "Big Top Wrestling",
            "Black Canvas Grappling", "Blackpool Wrestling X", "Camden Underground", "Canadian Golden Combat",
            "Coastal Zone Championship", "Dynamic National Alliance", "European Wrestling All-Stars", "EXODUS 2010",
            "Fusion Pro Wrestling", "Gateway City Wrestling", "Golden Canvas Grappling", "Pro Wrestling Legends" };
        var dnaUid = 18;
        var companies = names.Select((name, index) =>
        {
            var uid = index + 1;
            if (uid != dnaUid) return new CompanyDirectoryEntry(new CompanySelectionData
            { CompanyUid = uid, Name = name, SizeCode = 1, Size = "Local" }, false, [], []);
            var data = new CompanySelectionData
            {
                CompanyUid = uid,
                Name = name,
                Initials = "DNA",
                Biography = "DNA Wrestling entered 2022 with money, ambition, and no interest in behaving like a new company. Founded by businessman Paxton Grey, DNA has attacked the market with polished production, aggressive recruitment, and a roster blending established stars with overlooked prospects. XGEN Elite has quickly become the company's flagship, while Ignition gives rising stars room to develop. The launch of National On Demand turned DNA into a major player.",
                Founded = "01 January 2022 - Present",
                SizeCode = 3,
                Size = "Regional",
                Ranking = "Ranked #15 in world",
                Finances = "$32,543,914",
                BasedIn = "Ontario",
                Product = "Family Entertainment",
                Prestige = "Very Low Prestige",
                Momentum = "A Lot of Momentum",
                RosterCount = "144 workers",
                TagTeams = "12 tag teams",
                Championships = "8 titles",
                ActiveEvents = "11 active events",
                Personnel = [
                    new("Paxton Grey", "Owner"), new("Paxton Grey", "Booker"),
                    new("AJ Cassidy", "Major Star"), new("Aaron Andrews", "Major Star"),
                    new("Alyssa McKenna", "Major Star"), new("Jayden Cole", "Major Star"),
                    new("Colby Potter", "Major Star"), new("Rex \"All-American\" Riot", "Major Star")
                ],
                Roster = ["AJ Cassidy", "Aaron Andrews", "Alyssa McKenna", "Jayden Cole", "Colby Potter", "Rex \"All-American\" Riot",
                    "Jack Rourke", "Aleksander Skyberg", "Vincent Halstead", "Adrian Calder", "Preston DuPont", "Sabrina Laurent",
                    "Luka Laradeo", "Roxy Vale", "Carson Cade", "Danny Diaz", "Wolf Hawkins", "Scarlett Knox",
                    "Dorian Vale", "Alaric Steele", "Bailey Page", "Brock Larkin", "Caleb Hale"],
                Shows = [new("DNA Ignition", ""), new("DNA XGEN Elite", "")]
            };
            return new CompanyDirectoryEntry(data, true,
                [new("AJ Cassidy Signs Multi-Year Extension With DNA", ""), new("DNA Ignition Draws Strong Summer Viewership", ""),
                    new("Alyssa McKenna Retains Women's Championship", "")],
                [new(uid, 3, "DNA Ignition", new DateTime(2022, 7, 30), 2, 84),
                    new(uid, 2, "DNA XGEN Elite", new DateTime(2022, 7, 27), 2, 87),
                    new(uid, 1, "DNA Ignition", new DateTime(2022, 7, 23), 2, 81)])
            {
                HomeAreaPopularity = [
                    new("The Maritimes", 54), new("Quebec", 61), new("Ontario", 72),
                    new("Alberta", 58), new("Saskatchewan", 52), new("Manitoba", 55), new("British Columbia", 60)
                ]
            };
        }).ToArray();
        return new(companies, dnaUid);
    }
}