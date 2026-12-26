using System;
using System.Windows;
using System.Windows.Controls;
using Bloodrusher.Application.Features;

namespace BloodrusherLauncher;

/// <summary>Independent visual tree for the About feature.</summary>
public sealed class AboutPageView : UserControl
{
    private readonly LauncherPageContext context;
    private readonly AboutPageViewModel viewModel;

    public AboutPageView(LauncherPageContext context, AboutPageViewModel viewModel)
    {
        this.context = context ?? throw new ArgumentNullException(nameof(context));
        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = viewModel;
        Content = Build();
    }

    private UIElement Build()
    {
        var page = context.CreateStack();
        var header = new Grid();
        header.Children.Add(context.CreateStack(
            context.Text("◢  О ПРОЕКТЕ", 9, true, "#FFE05A64", false, 1.4),
            context.Text("BLOODRUSHER", 25, true, "#FFF3EEF0", false, 1.4),
            context.Text("Minecraft-сервер нового поколения", 10, false, "#FFB8ADB5", false, 1.4)));
        page.Children.Add(context.Card(header, new Thickness(12), true, null, null, true));

        var info = context.TwoColumns(1, 1);
        info.Tag = "FillRemainingSpace";
        info.Children.Add(context.Card(context.CreateStack(
            context.Text("▣  О сервере", 13, true, "#FFF3EEF0", false, 1.4),
            context.Placeholder("ИЛЛЮСТРАЦИЯ СЕРВЕРА — ЗАГЛУШКА", 82),
            context.Text("Bloodrusher — Minecraft-проект с игровыми режимами, собственной атмосферой и сообществом игроков.", 9, false, "#FFB8ADB5", false, 1.4)),
            new Thickness(10), true, null, null, true));
        Grid.SetColumn(info.Children[0], 0);
        info.Children.Add(context.Card(context.CreateStack(
            context.Text("▣  История проекта", 13, true, "#FFF3EEF0", false, 1.4),
            context.Placeholder("ИСТОРИЯ ПРОЕКТА — ЗАГЛУШКА", 82),
            context.Text("Подтверждённые сведения об основании и развитии проекта будут добавлены после уточнения.", 9, false, "#FFB8ADB5", false, 1.4)),
            new Thickness(10), true, null, null, true));
        Grid.SetColumn(info.Children[1], 1);
        page.Children.Add(info);

        var report = context.TwoColumns(1.4, .6);
        report.Tag = "FillRemainingSpace";
        report.Children.Add(context.CreateStack(
            context.Text("⚙  Нашли баг? Помогите проекту!", 17, true, "#FFFFEDEF", false, 1.4),
            context.Text("Грамотно оформите отчёт об уникальной ошибке на сервере. После проверки администрацией вы получите награду.", 9, false, "#FFE0D3D8", false, 1.4),
            context.Text("1 000 BR", 25, true, "#FFFFD05A", false, 1.4),
            context.Text("Награда за подтверждённую уникальную ошибку", 8, false, "#FFB8ADB5", false, 1.4)));
        var reportButton = context.Button("Сообщить об ошибке  →",
            (_, _) => context.Notify("Форма отправки баг-репорта будет реализована отдельно."), false);
        reportButton.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(reportButton, 1);
        report.Children.Add(reportButton);
        var reportCard = context.Card(report, new Thickness(13), true,
            context.Brush("#FFE33D48"), context.Brush("#FFE33D48"), true);
        reportCard.Background = context.Brush("#FF35131D");
        page.Children.Add(reportCard);

        var bottom = context.TwoColumns(1, 1);
        bottom.Tag = "FillRemainingSpace";
        bottom.Children.Add(context.Card(context.CreateStack(
            context.Text("♧  Наше сообщество", 13, true, "#FFF3EEF0", false, 1.4),
            context.Text("Присоединяйся к игрокам Bloodrusher", 9, false, "#FFB8ADB5", false, 1.4),
            context.Button("Telegram  ↗", null, false),
            context.Button("Discord  ↗", null, false)), new Thickness(10), true, null, null, true));
        bottom.Children.Add(context.Card(context.CreateStack(
            context.Text("☆  Особенности проекта", 13, true, "#FFF3EEF0", false, 1.4),
            context.Text("Уникальные механики", 10, true, "#FFF3EEF0", false, 1.4),
            context.Text("Активное развитие", 10, true, "#FFF3EEF0", false, 1.4),
            context.Text("Сообщество игроков", 10, true, "#FFF3EEF0", false, 1.4)),
            new Thickness(10), true, null, null, true));
        Grid.SetColumn(bottom.Children[1], 1);
        page.Children.Add(bottom);
        return page;
    }
}
