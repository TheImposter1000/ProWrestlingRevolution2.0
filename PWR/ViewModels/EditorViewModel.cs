using System.Windows.Input;
using PWR.Database;

namespace PWR.ViewModels;

public sealed class EditorViewModel : ViewModelBase
{
    private string _creationStatus="";
    public string CreationStatus {get=>_creationStatus;private set=>Set(ref _creationStatus,value);}
    public ICommand CreateDatabaseCommand {get;}
    public ICommand BackCommand {get;}
    public ICommand DiagnosticsCommand {get;}

    public EditorViewModel(Func<EditorDatabase?> createDatabase,ICommand back,ICommand diagnostics)
    {
        BackCommand=back;
        DiagnosticsCommand=diagnostics;
        CreateDatabaseCommand=new RelayCommand(()=>
        {
            var created=createDatabase();
            if(created is not null)CreationStatus=$"Database created: {created.Name}";
        });
    }
}
