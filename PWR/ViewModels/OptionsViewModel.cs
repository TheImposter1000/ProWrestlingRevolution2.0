using System.Windows.Input;

namespace PWR.ViewModels;

public sealed class OptionsViewModel(
    ICommand databaseSelector, ICommand skinSelector, ICommand achievements,
    ICommand credits, ICommand back) : ViewModelBase
{
    public ICommand DatabaseSelectorCommand { get; } = databaseSelector;
    public ICommand SkinSelectorCommand { get; } = skinSelector;
    public ICommand AchievementsCommand { get; } = achievements;
    public ICommand CreditsCommand { get; } = credits;
    public ICommand BackCommand { get; } = back;
}
