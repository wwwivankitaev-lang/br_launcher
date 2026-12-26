using System.Windows;
using System.Windows.Controls;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private void EnsureLocalCharactersLoaded()
        => profileWorkspace.EnsureCharactersLoaded();

    private FrameworkElement BuildHomeCharacterControls()
    {
        homeCharacterSelector.Configure(
            showSkinUpload: false,
            isHomePlacement: true,
            initialHeight: 68,
            buttonStyle: (Style)FindResource("SecondaryButtonStyle"));
        homeCharacterSelector.ApplyTheme(card, muted, accent, line);
        return homeCharacterSelector;
    }

    private void ReleaseProfileCharacterControls()
    {
        if (activePage == "Главная")
            homeCharacterSelector.ResetForNavigation();
        else if (activePage == "Профиль")
            profileWorkspace.ResetForNavigation();
    }
}
