using System.Windows;
using PWR.ViewModels;

namespace PWR.Views;

public partial class CreateDatabaseWindow : Window
{
    private readonly CreateDatabaseViewModel _model;
    public CreateDatabaseWindow(CreateDatabaseViewModel model)
    {
        InitializeComponent();
        _model=model;
        DataContext=model;
        Loaded+=(_,_)=>NameInput.Focus();
    }
    private void Create_Click(object sender,RoutedEventArgs e)
    {
        if(_model.TryCreate())DialogResult=true;
        else {NameInput.Focus();NameInput.SelectAll();}
    }
}
