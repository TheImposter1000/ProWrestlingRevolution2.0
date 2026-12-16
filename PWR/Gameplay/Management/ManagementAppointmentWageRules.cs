namespace PWR.Gameplay.Management;

// Shared contract-demand modifiers for the actual employer. Not salary changes or extra appointment fees.
public sealed record TalentRelationsWageAppointment(int CompanyUID,int? HeadOfTalentRelationsUID);

public static class ManagementAppointmentWageRules
{
    // TODO(PWR-LR-13): Integrate contract demands, actual employer, existing final rounding and wage floors.
    public static decimal Modifier(int companyUID,int workerUID,LockerRoomAppointments? lockerRoom,
        TalentAppointments? development,TalentRelationsWageAppointment? relations)
    {
        if(companyUID<=0||workerUID<=0)throw new ArgumentOutOfRangeException();
        decimal total=0m;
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
        return total;
    }
    public static decimal WageDemand(decimal normal,int companyUID,int workerUID,LockerRoomAppointments? lockerRoom=null,
        TalentAppointments? development=null,TalentRelationsWageAppointment? relations=null)
    {
        if(normal<0m)throw new ArgumentOutOfRangeException(nameof(normal));
        return normal*(1m+Modifier(companyUID,workerUID,lockerRoom,development,relations));
    }
}
