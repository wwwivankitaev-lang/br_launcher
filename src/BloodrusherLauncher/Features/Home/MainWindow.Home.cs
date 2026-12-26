using System;
using System.Windows.Controls;
using Bloodrusher.Application.Features;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private void Home()
        => PageContent.Children.Add(new HomePageView(pageContext, homePageViewModel));

    private void HandlePlayClick()
    {
        EnsureLocalCharactersLoaded();

        if (localCharacters.Count == 0)
        {
            ToastMsg("Для начала игры необходимо создать персонажа.");
            return;
        }

        if (ActiveLocalCharacter is null)
        {
            ToastMsg("Для начала игры необходимо выбрать персонажа.");
            return;
        }

        ToastMsg("Запуск Minecraft пока не подключён.");
    }

    private static string GetLauncherVersionLabel()
    {
        var version = typeof(MainWindow).Assembly.GetName().Version;
        return version is null ? "v—" : $"v{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";
    }
}
