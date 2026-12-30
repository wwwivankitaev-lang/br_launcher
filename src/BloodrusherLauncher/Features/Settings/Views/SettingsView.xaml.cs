using System.Windows.Controls;
using Bloodrusher.Application.Settings;

namespace BloodrusherLauncher;

/// <summary>Theme-aware settings page bound to its application view model.</summary>
public partial class SettingsView : UserControl
{
    public SettingsView(LauncherSettingsViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        InitializeComponent();
        DataContext = viewModel;
    }
}
