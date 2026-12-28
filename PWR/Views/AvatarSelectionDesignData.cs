using System;
using System.Collections.Generic;
using System.Linq;
using PWR.Services;
using PWR.ViewModels;

namespace PWR.Views;

/// <summary>In-memory avatar preview. Never opens an MDB or creates a save.</summary>
public class AvatarSelectionDesignData : AvatarSelectionViewModel
{
    public AvatarSelectionDesignData() : this("Status") { }

    protected AvatarSelectionDesignData(string tab)
        : base(new NewGameSession("Designer", "", "", "", "PWR Preview",
                Enumerable.Range(1, 11).ToArray(), 1),
            () => { }, (_, _, _) => { }, CreateWorkers())
    {
        ActiveTab = tab;
    }

    private static List<AvatarWorkerData> CreateWorkers()
    {
        return
        [
            CreateWorker(1, "Dorian Vale", "CPW", "Male", 47, "Personality", 83),
            CreateWorker(2, "Ellis Calder", "HLW", "Male", 39, "Wrestler", 74),
            CreateWorker(3, "Marissa Keene", "FCW", "Female", 36, "Producer", 79)
        ];
    }

    private static AvatarWorkerData CreateWorker(int uid, string name, string company,
        string gender, int age, string role, int booking)
    {
        var w = new AvatarWorkerData
        {
            WorkerUid = uid, IsUserCharacter = true, Name = name,
            ShortName = name.Split(' ')[1], Age = age, Gender = gender,
            Nationality = "American", BasedIn = "South West, USA",
            Height = "5'10\"", Weight = "223 lbs", Style = "Technician",
            ExperienceYears = 22, Personality = "Professional",
            Bio = $"{name} founded and owns {company}. Known for a measured approach to contracts, financial planning and creative direction.",
            PrimaryCompany = company, PrimaryRoleLabel = role,
            IsWrestler = role == "Wrestler", IsPersonality = role == "Personality",
            IsRoadAgent = role == "Producer", IsManager = uid == 1,
            ActiveUsa = true, ActiveCanada = true, ActiveJapan = uid == 2,
            ActiveBritishIsles = uid == 3, BusinessReputation = 78,
            BookingReputation = 75, BookingSkill = booking,
            EmploymentStatusText = $"Currently employed by {company} (Exclusive Written)",
            HonoursText = $"{company} (Owner)",
            HeadCondition = 96, BodyCondition = 83, ArmsCondition = 92, LegsCondition = 68,
            Popularity = Enumerable.Range(0, 72).Select(i => 18 + ((i * 11 + uid * 7) % 77)).ToArray(),
            Attributes = ["Professional", "Natural Leader", "Excellent Psychology"],
            InjuryHistory = ["Minor knee injury, 2008"],
        };
        var skillNames = WorkerSpecializedLayouts.SkillColumns.TakeWhile(key => !key.StartsWith("Scouting", StringComparison.Ordinal)).ToArray();
        for (var i = 0; i < skillNames.Length; i++)
            w.Skills[skillNames[i]] = 35 + ((i * 13 + uid * 7) % 61);
        return w;
    }
}

// Visual Studio's regular Design view does not execute tab commands. Change
// ONLY the d:DesignInstance type in AvatarSelectionView.xaml to preview a tab.
public sealed class AvatarSelectionSkillsDesignData : AvatarSelectionDesignData
{
    public AvatarSelectionSkillsDesignData() : base("Skills") { }
}
public sealed class AvatarSelectionPopularityDesignData : AvatarSelectionDesignData
{
    public AvatarSelectionPopularityDesignData() : base("Popularity") { }
}
public sealed class AvatarSelectionAttributesDesignData : AvatarSelectionDesignData
{
    public AvatarSelectionAttributesDesignData() : base("Attributes") { }
}
