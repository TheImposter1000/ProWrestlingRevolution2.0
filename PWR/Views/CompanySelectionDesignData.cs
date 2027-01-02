using System;
using System.Collections.Generic;
using System.Linq;
using PWR.Services;
using PWR.ViewModels;

namespace PWR.Views;

/// <summary>Mockup-only data. Visual Studio can preview every section without an MDB.</summary>
public sealed class CompanySelectionDesignData : CompanySelectionViewModel
{
    public CompanySelectionDesignData()
        : base(new NewGameSession("Designer", "", "", "", "PWR Preview", [], 1),
            new AvatarWorkerData { WorkerUid = 1, Name = "Paxton Grey" }, "", () => { }, CreateCompanies())
    {
        // The preview uses the same UID-based initial selection as a new game.
    }

    private static IReadOnlyList<CompanySelectionData> CreateCompanies()
    {
        string[] names = [
            "1,000 Islands Wrestling", "21st Century Wrestling", "5 Star Supreme Wrestling",
            "All Canada Pro Wrestling", "American Athletic Association", "Athletic Empire",
            "Australian Pro Wrestling", "Black Canvas Grappling", "Burning Hammer Of The Wrestling Gods",
            "Canadian Golden Combat", "Coastal Zone Championship Wrestling",
            "Dynamic National Alliance", "European Wrestling All-Stars", "EXODUS 2010",
            "FREEDOM Caribbean Wrestling", "Golden Canvas Grappling", "House of Hardcore",
            "Independent Women Wrestling", "Invincible Pro Wrestling", "New Wave Wrestling",
            "Pro Wrestling Revolution", "Ring of Honor Canada"
        ];
        return names.Select((name, i) => i != 11
            ? new CompanySelectionData { CompanyUid = i + 1, Name = name }
            : new CompanySelectionData
            {
                CompanyUid = 12, Name = name, Initials = "DNA", OwnerWorkerUid = 1, HeadBookerWorkerUid = 1,
                Biography = "DNA Wrestling entered 2022 with money, ambition and no interest in behaving like a new company. Founded by businessman Paxton Grey, DNA has attacked the market with the confidence of a promotion that expects to matter immediately, combining polished production, aggressive recruitment and a roster filled with established names and top prospects. XGEN Elite has quickly become the company's flagship, while Ignition showcases rising stars.",
                Founded = "01 Jan 2022 - Present", Size = "Medium", SizeCode = 3,
                Ranking = "Ranked 15th in world", Finances = "$32,543,914",
                BasedIn = "Ontario (Canada)", Product = "Family Friendly",
                Prestige = "Very Low Prestige", Momentum = "Has A Lot Of Momentum",
                RosterCount = "144 workers", TagTeams = "12 tag teams", Championships = "8 titles", ActiveEvents = "11 active events",
                Personnel = [
                    new("Paxton Grey", "Owner"), new("Paxton Grey", "Booker"), new("Jayden Cole", "Figurehead"),
                    new("Colby Potter", "Major Star"), new("Rex \"All-American\" Riot", "Major Star"),
                    new("Aaron Knight", "Major Star"), new("Aaron Andrews", "Major Star"), new("The Mack", "Major Star")
                ],
                Roster = ["The Mack", "Jayden Cole", "Rex \"All-American\" Riot", "Jack Rourke", "Colby Potter",
                    "Aaron Knight", "Aaron Andrews", "Aleksander Skyberg", "Vincent Halstead", "Adrian Calder",
                    "Preston DuPont", "Rihno", "Sabrina Laurent", "Luka Laradeo", "Roxy Vale",
                    "Carson Cade", "Danny Diaz", "Wolf Hawkins"],
                Shows = [new("DNA Ignition", "Weekly TV  •  Tuesday  •  2 hrs"),
                    new("DNA XGEN Elite", "Flagship TV  •  Friday  •  2 hrs")]
            }).ToArray();
    }
}
