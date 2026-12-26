using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Bloodrusher.Application.Features;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    // HomePageView contains the long-lived home character selector owned by
    // MainWindow. Reuse the entire page container when navigating back to it.
    private HomePageView? homePageView;

    private void Home()
    {
        homePageView ??= new HomePageView(pageContext, homePageViewModel);
        PageContent.Children.Add(homePageView);
    }

    private void HandlePlayClick()
    {
        EnsureLocalCharactersLoaded();

        if (characterService.Characters.Count == 0)
        {
            ToastMsg("Для начала игры необходимо создать персонажа.");
            return;
        }

        if (characterService.ActiveCharacter is null)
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

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ButtonBase)
                return true;
            source = VisualTreeHelper.GetParent(source);
        }
        return false;
    }
}
