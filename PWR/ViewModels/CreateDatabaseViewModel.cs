using System.IO;
using PWR.Database;
using PWR.Services;

namespace PWR.ViewModels;

public sealed class CreateDatabaseViewModel : ViewModelBase
{
    private readonly EditorDatabaseService _service;
    private readonly DiagnosticLog _log;
    private string _databaseName="",_error="";
    public string DatabaseName {get=>_databaseName;set {if(Set(ref _databaseName,value))Error="";}}
    public string Error {get=>_error;private set=>Set(ref _error,value);}
    public EditorDatabase? CreatedDatabase {get;private set;}

    public CreateDatabaseViewModel(EditorDatabaseService service,DiagnosticLog log)
    {_service=service;_log=log;}

    public bool TryCreate()
    {
        if(CreatedDatabase is not null)return true;
        try
        {
            CreatedDatabase=_service.CreateNamedDatabase(DatabaseName);
            Error="";
            return true;
        }
        catch(Exception ex) when(ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Error=ex.Message;
            _log.Write("Editor database creation failed",ex);
            return false;
        }
    }
}
