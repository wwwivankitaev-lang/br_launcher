using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace BloodrusherLauncher;

public partial class MainWindow : Window
{
    private Border? newsHeroPanel;

private void News()
    {
        var hero = new Grid { MinHeight = 154, ClipToBounds = true, Background = ArtworkBrush("arena") };
        hero.Children.Add(new Border { Background = new LinearGradientBrush(
            new GradientStopCollection {
                new GradientStop(Color.FromArgb(230, 9, 6, 11), 0),
                new GradientStop(Color.FromArgb(125, 9, 6, 11), .5),
                new GradientStop(Color.FromArgb(22, 9, 6, 11), 1)
            }, 0), IsHitTestVisible = false });
        var heroCopy = S(T("СЕЗОННОЕ СОБЫТИЕ", 11, true, "#FFFF7580"), T("Сезон I: Багровый Рассвет", 26, true),
            T("Новый сезон, новые испытания и уникальные награды.", 13, false, "#FFF1E9ED"),
            B("Подробнее  →", (s,e) => OpenDetails("Сезон I: Багровый Рассвет", "Описание сезонного события и наград.", "news-detail:season-1")));
        heroCopy.Margin = new Thickness(28, 20, 18, 16);
        heroCopy.VerticalAlignment = VerticalAlignment.Top;
        heroCopy.HorizontalAlignment = HorizontalAlignment.Left;
        hero.Children.Add(heroCopy);
        newsHeroPanel = C(hero, new Thickness(0));
        newsHeroPanel.Name = "NewsHeroPanel";
        // Match the reference news layout: the banner keeps a fixed design-canvas
        // height. Spare viewport space belongs to the card grid, not the banner.
        newsHeroPanel.Height = 312;
        newsHeroPanel.VerticalAlignment = VerticalAlignment.Top;
        PageContent.Children.Add(newsHeroPanel);
        var tabs = CreateStandardTabGrid(
            new[] { "Новости", "Обновления", "События", "Объявления" },
            tab => { newsCategory = tab; RenderNewsCategory(); });
        PageContent.Children.Add(tabs);

        // A Grid with two explicit star rows never recalculates card dimensions
        // from the number of items. Missing entries simply leave empty cells.
        newsContent = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            ClipToBounds = false,
            Margin = new Thickness(0)
        };
        newsContent.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        newsContent.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        newsContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        newsContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        newsContent.Tag = "FixedNewsCardGrid";
        newsContent.SizeChanged += (_, _) => UpdateNewsCardGeometry();
        newsContent.Loaded += (_, _) => UpdateNewsCardGeometry();
        PageContent.Children.Add(newsContent);
        RenderNewsCategory();
        UpdateNewsCardGeometry();
    }

    private void UpdateNewsCardGeometry()
    {
        if (newsContent == null || newsContent.ActualWidth <= 0)
            return;

        // Every article tile uses the same 16:9 artwork frame. The grid always
        // has two columns and two rows; a missing article leaves its cell empty.
        // Cell dimensions depend only on available width, never on category count
        // or remaining viewport height.
        const double horizontalCardMargin = 10;
        const double verticalCardMargin = 10;
        var cellWidth = newsContent.ActualWidth / 2.0;
        var cardWidth = Math.Max(1, cellWidth - horizontalCardMargin);
        var cardHeight = cardWidth * 9.0 / 16.0;
        var rowHeight = cardHeight + verticalCardMargin;
        var totalHeight = rowHeight * 2.0;

        foreach (var row in newsContent.RowDefinitions)
            if (Math.Abs(row.Height.Value - rowHeight) > 0.5 ||
                row.Height.GridUnitType != GridUnitType.Pixel)
                row.Height = new GridLength(rowHeight, GridUnitType.Pixel);

        if (double.IsNaN(newsContent.Height) ||
            Math.Abs(newsContent.Height - totalHeight) > 0.5)
            newsContent.Height = totalHeight;
    }

private void RenderNewsCategory()
    {
        if (newsContent == null) return;
        newsContent.Children.Clear();
        var entries = newsCategory switch {
            "Обновления" => new[] { ("Обновление 1.4.0", "Новые механики и улучшения клиента."), ("Технические работы", "Информация о плановых работах.") },
            "События" => new[] { ("Зимний фестиваль", "Праздничное событие с наградами."), ("Турнир Battle Royale", "Прими участие в сезонном турнире.") },
            "Объявления" => new[] { ("Важное объявление", "Новости администрации проекта."), ("Работы на сервере", "Информация о доступности сервера.") },
            _ => new[] { ("Сезон I: Багровый Рассвет", "Новый сезон Battle Royale и его награды."),
                ("Обновление 1.4.0", "Изменения игрового процесса и исправления."),
                ("Турнир Battle Royale", "Прими участие в соревновании."), ("Технические работы", "Информация о состоянии серверов.") }
        };
        for (var i = 0; i < entries.Length && i < 4; i++)
        {
            var item = entries[i];
            var key = item.Item1.Contains("Зимний") ? "winter" : item.Item1.Contains("Генетика") ? "genetics" :
                item.Item1.Contains("Battle") || item.Item1.Contains("Сезон") || item.Item1.Contains("Турнир") ? "battle" : "laboratory";
            var newsCard = CreateArtworkCard(key, newsCategory.ToUpper(), item.Item1, item.Item2,
                () => OpenDetails(item.Item1, item.Item2 + "\n\nПолный текст публикации будет загружаться из новостной системы.",
                    "news-detail:" + newsCategory + ":" + item.Item1));
            newsCard.Uid = "news-card:" + newsCategory + ":" + item.Item1;
            newsCard.HorizontalAlignment = HorizontalAlignment.Stretch;
            newsCard.VerticalAlignment = VerticalAlignment.Stretch;
            Grid.SetRow(newsCard, i / 2);
            Grid.SetColumn(newsCard, i % 2);
            newsContent.Children.Add(newsCard);
        }
#if DEVELOPER_BUILD
        RegisterPagePanels();
#else
        PanelLayoutRuntime.ApplyPage(PageContent, activePage, homeSlideIndex);
#endif
    }
}
