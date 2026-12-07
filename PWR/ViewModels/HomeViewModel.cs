using System.Windows.Input;
namespace PWR.ViewModels;
public sealed class HomeViewModel(
    ICommand newGame, ICommand loadGame, ICommand editor, ICommand options, ICommand exit) : ViewModelBase
{
    public ICommand NewGameCommand { get; } = newGame;
    public ICommand LoadGameCommand { get; } = loadGame;
    public ICommand EditorCommand { get; } = editor;
    public ICommand OptionsCommand { get; } = options;
    public ICommand ExitCommand { get; } = exit;
}
