namespace PWR.Gameplay.Management;

// Shared contract-demand modifiers for the actual employer. Not salary changes or extra appointment fees.
public sealed record TalentRelationsWageAppointment(int CompanyUID,int? HeadOfTalentRelationsUID);

public static class ManagementAppointmentWageRules
{
    // TODO(PWR-SO-16): Supply actual employer's 016E appointments in shared contract negotiation; preserve existing floor/rounding.
    // TODO(PWR-LR-13): Integrate contract demands, actual employer, existing final rounding and wage floors.
    public static decimal Modifier(int companyUID,int workerUID,LockerRoomAppointments? lockerRoom,
        TalentAppointments? development,TalentRelationsWageAppointment? relations,SeniorStaffAppointments? seniorStaff=null,MoraleOfficerAppointment? moraleOfficer=null)
    {
        if(companyUID<=0||workerUID<=0)throw new ArgumentOutOfRangeException();
        // TODO(PWR-OFF-11): Bind actual employer appointment to final wage negotiation, floor and rounding.
        bool officer=moraleOfficer is not null&&MoraleOfficerRules.Validate(moraleOfficer).CompanyUID==companyUID&&moraleOfficer.WorkerUID==workerUID;
        decimal total=officer ? .10m:0m;
        if(lockerRoom is not null&&lockerRoom.CompanyUID==companyUID)
        {
            var roles=LockerRoomAppointmentRules.Validate(lockerRoom);
            total+=roles.Slots.Count(s=>s.WorkerUID==workerUID)*.05m;
        }
        if(development is not null&&development.CompanyUID==companyUID)
        {
            if(development.HeadMensTrainer==workerUID)total+=.10m;
            if(development.HeadWomensTrainer==workerUID)total+=.10m;
            if(development.HeadOfTalentDevelopment==workerUID)total+=.25m;
        }
        if(relations is not null&&relations.CompanyUID==companyUID&&relations.HeadOfTalentRelationsUID==workerUID)total+=.50m;
        if(seniorStaff is not null&&seniorStaff.CompanyUID==companyUID)
        {
            var staff=SeniorStaffAppointmentRules.Validate(seniorStaff);
            // Detect conflicts when available actual projections identify them; do not silently stack incompatible appointments.
            if(staff.Slots.Any(a=>a.Position==SeniorStaffPosition.Stooge&&a.WorkerUID==workerUID)&&
                (officer||lockerRoom is not null&&lockerRoom.CompanyUID==companyUID&&lockerRoom.Slots.Any(a=>a.WorkerUID==workerUID)||
                 relations is not null&&relations.CompanyUID==companyUID&&relations.HeadOfTalentRelationsUID==workerUID))
                throw new InvalidOperationException("Incompatible company appointments.");
            total+=staff.Slots.Where(a=>a.WorkerUID==workerUID).Sum(a=>a.Position switch
            {
                SeniorStaffPosition.SeniorRoadAgent or SeniorStaffPosition.SeniorReferee=>.15m,
                SeniorStaffPosition.TravelOrganiser=>.10m,SeniorStaffPosition.Stooge=>.05m,
                _=>throw new ArgumentOutOfRangeException()
            });
        }
        return total;
    }
    public static decimal WageDemand(decimal normal,int companyUID,int workerUID,LockerRoomAppointments? lockerRoom=null,
        TalentAppointments? development=null,TalentRelationsWageAppointment? relations=null,SeniorStaffAppointments? seniorStaff=null,MoraleOfficerAppointment? moraleOfficer=null)
    {
        if(normal<0m)throw new ArgumentOutOfRangeException(nameof(normal));
        return normal*(1m+Modifier(companyUID,workerUID,lockerRoom,development,relations,seniorStaff,moraleOfficer));
    }
}
