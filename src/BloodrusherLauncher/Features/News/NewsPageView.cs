using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Bloodrusher.Application.Features;

namespace BloodrusherLauncher;

/// <summary>
/// Self-contained news page. It owns its visual tree and layout behavior;
/// durable selection state is supplied by NewsPageViewModel.
/// </summary>
public sealed class NewsPageView : UserControl
{
    private readonly LauncherPageContext context;
    private readonly NewsPageViewModel viewModel;
    private readonly StackPanel pageRoot;
    private Grid? newsContent;

    public NewsPageView(LauncherPageContext context, NewsPageViewModel viewModel)
    {
        this.context = context ?? throw new ArgumentNullException(nameof(context));
        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = viewModel;
        pageRoot = context.CreateStack();
        Content = pageRoot;
        Build();
    }

    private void Build()
    {
        var hero = new Grid
        {
            MinHeight = 154,
            ClipToBounds = true,
            Background = context.ArtworkBrush("arena")
        };
        hero.Children.Add(new Border
        {
            Background = new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(Color.FromArgb(230, 9, 6, 11), 0),
                new GradientStop(Color.FromArgb(125, 9, 6, 11), .5),
                new GradientStop(Color.FromArgb(22, 9, 6, 11), 1)
            }, 0),
            IsHitTestVisible = false
        });

        var heroCopy = context.CreateStack(
            context.Text("СЕЗОННОЕ СОБЫТИЕ", 11, true, "#FFFF7580", false, 1.4),
            context.Text("Сезон I: Багровый Рассвет", 26, true, "#FFF3EEF0", false, 1.4),
            context.Text("Новый сезон, новые испытания и уникальные награды.", 13, false, "#FFF1E9ED", false, 1.4),
            context.Button("Подробнее  →",
                (_, _) => context.OpenDetails("Сезон I: Багровый Рассвет",
                    "Описание сезонного события и наград.", "news-detail:season-1"), false));
        heroCopy.Margin = new Thickness(28, 20, 18, 16);
        heroCopy.VerticalAlignment = VerticalAlignment.Top;
        heroCopy.HorizontalAlignment = HorizontalAlignment.Left;

        var heroPanel = context.Card(hero, new Thickness(0), true, null, null, true);
        heroPanel.Name = "NewsHeroPanel";
        heroPanel.Height = 312;
        heroPanel.VerticalAlignment = VerticalAlignment.Top;
        pageRoot.Children.Add(heroPanel);

        pageRoot.Children.Add(context.Tabs(
            ["Новости", "Обновления", "События", "Объявления"],
            SelectCategory, null));

        newsContent = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            ClipToBounds = false,
            Margin = new Thickness(0),
            Tag = "FixedNewsCardGrid"
        };
        newsContent.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        newsContent.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        newsContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        newsContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        newsContent.SizeChanged += (_, _) => UpdateNewsCardGeometry();
        newsContent.Loaded += (_, _) => UpdateNewsCardGeometry();
        pageRoot.Children.Add(newsContent);

        RenderCategory();
        UpdateNewsCardGeometry();
    }

    private void SelectCategory(string category)
    {
        viewModel.SelectCategory(category);
        RenderCategory();
    }

    private void UpdateNewsCardGeometry()
    {
        if (newsContent is null || newsContent.ActualWidth <= 0)
            return;

        const double horizontalCardMargin = 10;
        const double verticalCardMargin = 10;
        var cellWidth = newsContent.ActualWidth / 2.0;
        var cardWidth = Math.Max(1, cellWidth - horizontalCardMargin);
        var cardHeight = cardWidth * 9.0 / 16.0;
        var rowHeight = cardHeight + verticalCardMargin;
        var totalHeight = rowHeight * 2.0;

        foreach (var row in newsContent.RowDefinitions)
            if (Math.Abs(row.Height.Value - rowHeight) > .5 ||
                row.Height.GridUnitType != GridUnitType.Pixel)
                row.Height = new GridLength(rowHeight, GridUnitType.Pixel);

        if (double.IsNaN(newsContent.Height) || Math.Abs(newsContent.Height - totalHeight) > .5)
            newsContent.Height = totalHeight;
    }

    private void RenderCategory()
    {
        if (newsContent is null)
            return;

        newsContent.Children.Clear();
        var category = viewModel.SelectedCategory;
        var entries = category switch
        {
            "Обновления" => new[]
            {
                ("Обновление 1.4.0", "Новые механики и улучшения клиента."),
                ("Технические работы", "Информация о плановых работах.")
            },
            "События" => new[]
            {
                ("Зимний фестиваль", "Праздничное событие с наградами."),
                ("Турнир Battle Royale", "Прими участие в сезонном турнире.")
            },
            "Объявления" => new[]
            {
                ("Важное объявление", "Новости администрации проекта."),
                ("Работы на сервере", "Информация о доступности сервера.")
            },
            _ => new[]
            {
                ("Сезон I: Багровый Рассвет", "Новый сезон Battle Royale и его награды."),
                ("Обновление 1.4.0", "Изменения игрового процесса и исправления."),
                ("Турнир Battle Royale", "Прими участие в соревновании."),
                ("Технические работы", "Информация о состоянии серверов.")
            }
        };

        for (var i = 0; i < entries.Length && i < 4; i++)
        {
            var item = entries[i];
            var key = item.Item1.Contains("Зимний") ? "winter" :
                item.Item1.Contains("Генетика") ? "genetics" :
                item.Item1.Contains("Battle") || item.Item1.Contains("Сезон") || item.Item1.Contains("Турнир")
                    ? "battle" : "laboratory";

            var card = context.ArtworkCard(key, category.ToUpper(), item.Item1, item.Item2,
                () => context.OpenDetails(item.Item1,
                    item.Item2 + "\n\nПолный текст публикации будет загружаться из новостной системы.",
                    "news-detail:" + category + ":" + item.Item1));
            card.Uid = "news-card:" + category + ":" + item.Item1;
            card.HorizontalAlignment = HorizontalAlignment.Stretch;
            card.VerticalAlignment = VerticalAlignment.Stretch;
            Grid.SetRow(card, i / 2);
            Grid.SetColumn(card, i % 2);
            newsContent.Children.Add(card);
        }

        context.RefreshPageLayout();
    }
}
