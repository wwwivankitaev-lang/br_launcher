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
        newsContent = ResponsiveGrid(2, 2, 1);
        // Keep the 2x2 card geometry fixed for every news category. When a
        // category contains only two entries, the second row stays empty
        // instead of letting UniformGrid enlarge the remaining cards.
        newsContent.Columns = 2;
        newsContent.Rows = 2;
        newsContent.Tag = "FillRemainingSpace";
        PageContent.Children.Add(newsContent);
        RenderNewsCategory();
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
        foreach (var item in entries)
        {
            var key = item.Item1.Contains("Зимний") ? "winter" : item.Item1.Contains("Генетика") ? "genetics" :
                item.Item1.Contains("Battle") || item.Item1.Contains("Сезон") || item.Item1.Contains("Турнир") ? "battle" : "laboratory";
            var newsCard = CreateArtworkCard(key, newsCategory.ToUpper(), item.Item1, item.Item2,
                () => OpenDetails(item.Item1, item.Item2 + "\n\nПолный текст публикации будет загружаться из новостной системы.",
                    "news-detail:" + newsCategory + ":" + item.Item1));
            newsCard.Uid = "news-card:" + newsCategory + ":" + item.Item1;
            newsContent.Children.Add(newsCard);
        }
#if DEVELOPER_BUILD
        RegisterPagePanels();
#else
        PanelLayoutRuntime.ApplyPage(PageContent, activePage, homeSlideIndex);
#endif
    }
}
