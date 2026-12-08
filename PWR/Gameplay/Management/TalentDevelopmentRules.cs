using PWR.Booking;

namespace PWR.Gameplay.Management;

public enum TalentDevelopmentPosition { HeadMensTrainer,HeadWomensTrainer,HeadOfTalentDevelopment }
public enum TrainingDivision { Mens,Womens,Unrestricted }
public enum PotentialCategory { Primary,Mental,Performance,Fundamental,Physical,Announcing,Colour,Refereeing }
public enum PotentialLevel : byte { Random=0,VeryLow=1,Low=2,BelowAverage=3,Average=4,AboveAverage=5,High=6,VeryHigh=7,Exceptional=8 }
public enum DrillSkill { Basics,Psychology,Safety,Consistency }
public enum DevelopmentResponsibility { TalentScouting,TalentEvaluations,DevelopmentalProgression,PromoDevelopment,RosterAdvancement,Mentorship,IndividualDevelopment,RosterAssessment,PerformanceTracking,SuccessionPlanning,PerformanceCentreTryouts }
public enum DevelopmentRecommendationType { Sign,IncreaseExposure,Mentorship,GimmickDevelopment,SkillDevelopment,DevelopmentalAssignment,CallUp,AlternativeRole,Release }
public enum DevelopmentCommunicationChannel { Email,PreShowIncident,LockerRoomIncident }
public sealed record TalentAppointments(int CompanyUID,int? HeadMensTrainer,int? HeadWomensTrainer,int? HeadOfTalentDevelopment);
public sealed record TalentWorker(int WorkerUID,bool Contracted,bool ActiveWrestler,bool RetiredWrestler,
    bool Present,bool MedicallyAvailable,TrainingDivision Division,decimal Basics,decimal Psychology,decimal Safety,
    decimal Experience,decimal Respect,decimal Consistency,IReadOnlyDictionary<PotentialCategory,PotentialLevel> Potential);
public sealed record DrillImprovement(int WorkerUID,int TrainerUID,DrillSkill Skill,decimal Increase);
public sealed record TrainingDrillResult(int ScheduleUID,bool Applied,IReadOnlyList<DrillImprovement> Improvements,
    IReadOnlyList<(int TrainerUID,int StudentUID)> MentorshipOpportunities);
public sealed record DevelopmentRecommendation(int CompanyUID,int AdvisorUID,int WorkerUID,
    DevelopmentRecommendationType Type,DevelopmentCommunicationChannel Channel,string CircumstanceKey,string Message);

public static class TalentDevelopmentRules
{
    // TODO(PWR-TD-01): Verify appointment, division, worker skill and eight Potential mappings.
    // TODO(PWR-TD-02): Finalize trainer effectiveness, skill improvement, Potential ceilings and mentorship probabilities.
    // TODO(PWR-TD-03): Finalize responsibility-specific advisor assessments, relevant skills/Attributes and recommendation frequency.
    // TODO(PWR-TD-04): Finalize overlapping trainer/advisor wage modifiers, AI appointments and contract integration.
    // TODO(PWR-TD-05): Integrate actual company hierarchy, show attendance, incidents/email and durable drill checkpoint.

    public static bool Eligible(TalentDevelopmentPosition position,TalentWorker worker)=>
        worker.WorkerUID>0&&worker.Contracted&&(position switch
        {
            TalentDevelopmentPosition.HeadMensTrainer or TalentDevelopmentPosition.HeadWomensTrainer=>worker.ActiveWrestler||worker.RetiredWrestler,
            TalentDevelopmentPosition.HeadOfTalentDevelopment=>worker.RetiredWrestler&&!worker.ActiveWrestler,
            _=>false
        });
    public static TalentAppointments Appoint(TalentAppointments appointments,TalentDevelopmentPosition position,TalentWorker? worker)
    {
        if(appointments.CompanyUID<=0||worker is not null&&!Eligible(position,worker))
            throw new InvalidOperationException("Ineligible appointment.");
        return position switch
        {
            TalentDevelopmentPosition.HeadMensTrainer=>appointments with {HeadMensTrainer=worker?.WorkerUID},
            TalentDevelopmentPosition.HeadWomensTrainer=>appointments with {HeadWomensTrainer=worker?.WorkerUID},
            TalentDevelopmentPosition.HeadOfTalentDevelopment=>appointments with {HeadOfTalentDevelopment=worker?.WorkerUID},
            _=>throw new ArgumentOutOfRangeException(nameof(position))
        };
    }
    public static decimal WageDemand(decimal normal,TalentAppointments appointments,int workerUID,
        Func<decimal,decimal,decimal> combinedTrainerAndAdvisorPolicy)
    {
        if(normal<0m||workerUID<=0)throw new ArgumentOutOfRangeException(nameof(normal));
        decimal trainer=(appointments.HeadMensTrainer==workerUID?.10m:0m)+(appointments.HeadWomensTrainer==workerUID?.10m:0m);
        decimal advisor=appointments.HeadOfTalentDevelopment==workerUID?.25m:0m;
        decimal modifier=trainer>0m&&advisor>0m?combinedTrainerAndAdvisorPolicy(trainer,advisor):trainer+advisor;
        if(modifier<0m)throw new InvalidOperationException("Invalid wage modifier.");
        return normal*(1m+modifier);
    }
    public static bool StudentEligible(TalentWorker student,TrainingDivision division)=>
        division is TrainingDivision.Mens or TrainingDivision.Womens&&student.Division==division&&
        student.Contracted&&student.ActiveWrestler&&student.Present&&student.MedicallyAvailable&&student.Experience>=0m&&student.Experience<50m;
    public static IReadOnlyList<decimal> TrainerSkills(TalentWorker trainer)=>
        Array.AsReadOnly(new[]{trainer.Basics,trainer.Psychology,trainer.Safety,trainer.Experience,trainer.Respect});
    public static decimal CurrentSkill(TalentWorker worker,DrillSkill skill)=>skill switch
    {
        DrillSkill.Basics=>worker.Basics,DrillSkill.Psychology=>worker.Psychology,
        DrillSkill.Safety=>worker.Safety,DrillSkill.Consistency=>worker.Consistency,
        _=>throw new ArgumentOutOfRangeException(nameof(skill))
    };
    public static bool ValidPotential(IReadOnlyDictionary<PotentialCategory,PotentialLevel> potential)=>
        potential.Count==8&&Enum.GetValues<PotentialCategory>().All(c=>potential.TryGetValue(c,out var level)&&Enum.IsDefined(level));
    // Show type deliberately irrelevant. No booking time or CE expenditure.
    public static TrainingDrillResult ProcessDrills(ScheduledShow show,TalentAppointments appointments,DateOnly date,
        IEnumerable<TalentWorker> roster,IReadOnlySet<int> processedScheduleUIDs,
        Func<TalentWorker,IReadOnlyList<decimal>,decimal> trainerEffectiveness,
        Func<TalentWorker,TalentWorker,decimal,DrillSkill,decimal> improvement,
        Func<TalentWorker,TalentWorker,bool> mentorship)
    {
        if(show.ScheduleUID<=0||show.CompanyUID!=appointments.CompanyUID||show.ShowDate!=date||show.Status!=ScheduledShowStatus.Scheduled)
            throw new InvalidOperationException("Training requires the current Pre Show occurrence.");
        if(processedScheduleUIDs.Contains(show.ScheduleUID))return new(show.ScheduleUID,false,Array.Empty<DrillImprovement>(),Array.Empty<(int,int)>());
        var workers=roster.ToDictionary(w=>w.WorkerUID);
        var changes=new List<DrillImprovement>();var opportunities=new List<(int,int)>();
        foreach(var (division,id,position) in new[]{
            (TrainingDivision.Mens,appointments.HeadMensTrainer,TalentDevelopmentPosition.HeadMensTrainer),
            (TrainingDivision.Womens,appointments.HeadWomensTrainer,TalentDevelopmentPosition.HeadWomensTrainer)})
        {
            if(!id.HasValue||!workers.TryGetValue(id.Value,out var trainer)||!Eligible(position,trainer)||!trainer.Present||!trainer.MedicallyAvailable)continue;
            var students=workers.Values.Where(w=>w.WorkerUID!=trainer.WorkerUID&&StudentEligible(w,division)).ToArray();
            if(students.Length==0)continue;
            var skills=TrainerSkills(trainer);
            if(skills.Any(v=>v<0m||v>100m))throw new ArgumentException("Invalid trainer skills.");
            decimal effectiveness=trainerEffectiveness(trainer,skills);
            if(effectiveness<0m)throw new InvalidOperationException("Invalid trainer effectiveness.");
            foreach(var student in students)
            {
                if(!ValidPotential(student.Potential))throw new ArgumentException("Invalid student Potential.");
                foreach(var skill in Enum.GetValues<DrillSkill>())
                {
                    decimal current=CurrentSkill(student,skill),gain=improvement(trainer,student,effectiveness,skill);
                    if(current<0m||current>100m||gain<0m)throw new InvalidOperationException("Invalid skill improvement.");
                    gain=Math.Min(100m-current,gain);
                    if(gain>0m)changes.Add(new(student.WorkerUID,trainer.WorkerUID,skill,gain));
                }
                if(mentorship(trainer,student))opportunities.Add((trainer.WorkerUID,student.WorkerUID));
            }
        }
        return new(show.ScheduleUID,true,changes.AsReadOnly(),opportunities.AsReadOnly());
    }
    // Same organization, direct parent/child authority supplied by the actual company graph.
    public static bool CanOversee(int advisorCompany,int targetCompany,IReadOnlyDictionary<int,int?> parents)=>
        parents.ContainsKey(advisorCompany)&&parents.ContainsKey(targetCompany)&&
        (advisorCompany==targetCompany||parents[targetCompany]==advisorCompany);
    public static DevelopmentRecommendation? Recommend(int advisorCompany,int targetCompany,TalentWorker advisor,
        int appointedAdvisorUID,int subjectUID,DevelopmentResponsibility responsibility,
        IReadOnlyDictionary<int,int?> parents,IEnumerable<DevelopmentRecommendation> previous,
        Func<DevelopmentResponsibility,DevelopmentRecommendation?> evaluator)
    {
        if(!Eligible(TalentDevelopmentPosition.HeadOfTalentDevelopment,advisor)||advisor.WorkerUID!=appointedAdvisorUID||
            subjectUID<=0||!CanOversee(advisorCompany,targetCompany,parents)||!Enum.IsDefined(responsibility))
            throw new InvalidOperationException("Invalid development assessment.");
        var suggestion=evaluator(responsibility);
        if(suggestion is null)return null;
        if(suggestion.CompanyUID!=targetCompany||suggestion.AdvisorUID!=advisor.WorkerUID||suggestion.WorkerUID!=subjectUID||
            !Enum.IsDefined(suggestion.Type)||!Enum.IsDefined(suggestion.Channel)||string.IsNullOrWhiteSpace(suggestion.CircumstanceKey))
            throw new InvalidOperationException("Invalid recommendation.");
        // No direct changes to contracts, skills, push, booking, or development assignments.
        return previous.Any(p=>p.CompanyUID==suggestion.CompanyUID&&p.WorkerUID==subjectUID&&p.Type==suggestion.Type&&
            p.CircumstanceKey==suggestion.CircumstanceKey)?null:suggestion;
    }
}
