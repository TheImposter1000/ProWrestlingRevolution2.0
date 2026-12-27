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
    public static readonly IReadOnlyDictionary<string,WorkerDropdownDefinition> Skills = DatabaseClassificationCatalog.WorkerDevelopment.Skills;
    public static readonly IReadOnlyDictionary<string,WorkerDropdownDefinition> Business = DatabaseClassificationCatalog.WorkerDevelopment.Business;
    public static readonly WorkerDropdownDefinition[] Quick = DatabaseClassificationCatalog.WorkerDevelopment.Quick;
    public static readonly WorkerDropdownDefinition JobHistory = DatabaseClassificationCatalog.WorkerDevelopment.JobHistory;
    public static readonly WorkerDropdownDefinition BusinessHistory = DatabaseClassificationCatalog.WorkerDevelopment.BusinessHistory;
    public static WorkerDropdownDefinition History(WorkerHistoryRecordMode mode)=>mode==WorkerHistoryRecordMode.Job?JobHistory:BusinessHistory;
}
