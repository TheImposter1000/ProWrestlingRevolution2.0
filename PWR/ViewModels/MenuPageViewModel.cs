using System.Windows.Input;

namespace PWR.ViewModels;

/// <summary>A navigation destination awaiting its approved interface and functionality.</summary>
public sealed class MenuPageViewModel(
    string title, string message, ICommand backCommand, ICommand? diagnosticsCommand = null) : ViewModelBase
{
    public string Title { get; } = title;
    public string Message { get; } = message;
    public ICommand BackCommand { get; } = backCommand;
    public ICommand? DiagnosticsCommand { get; } = diagnosticsCommand;
    public bool HasDiagnostics => DiagnosticsCommand is not null;
}
