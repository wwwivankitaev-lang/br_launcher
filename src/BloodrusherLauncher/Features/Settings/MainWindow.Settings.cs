using System.Windows.Controls;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private void Settings()
    {
        PageContent.Children.Add(new SettingsView(settingsViewModel));
    }
}
