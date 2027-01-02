using System.Windows;
using System.Windows.Controls;

namespace BloodrusherLauncher;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var saved = SessionStore.Load();
        if (saved is not null)
        {
            using var api = new BloodrusherApiClient();
            try
            {
                var refreshed = await api.RefreshAsync(saved.Value.Refresh);
                if (refreshed.Tokens is not null &&
                    await api.GetMeAsync(refreshed.Tokens.AccessToken) is not null)
                {
                    SessionStore.Save(refreshed.Tokens);
                    OpenLauncher();
                    return;
                }
            }
            catch { }

            SessionStore.Clear();
        }

        OpenAuthentication();
    }

    private void OpenAuthentication()
    {
        var auth = new AuthWindow();
        auth.Authenticated += _ => OpenLauncher();
        MainWindow = auth;
        auth.Show();
    }

    private void OpenLauncher()
    {
        var window = new MainWindow();
        MainWindow = window;
        ShutdownMode = ShutdownMode.OnMainWindowClose;

        if (window.FindName("SidebarAccountCard") is Button accountButton)
            AccountMenuController.Attach(window, accountButton);

        window.Show();
    }

    internal void LogoutToAuthentication()
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var launcher = MainWindow;
        MainWindow = null;
        launcher?.Close();

        OpenAuthentication();
    }
}
