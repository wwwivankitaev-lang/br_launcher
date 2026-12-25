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
private void Home()
    {
        EnsureLocalCharactersLoaded();
        homeDashboard = new Grid { MinHeight = 590, Margin = new Thickness(0, 0, 0, 2), VerticalAlignment = VerticalAlignment.Stretch };
        // Allocate dashboard sections by their real vertical demand.
        // Artwork cards stretch to each grid cell; their images crop to fill that exact area.
        homeDashboard.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.13, GridUnitType.Star), MinHeight = 205 });
        // Keep the Play/status row at its natural height; do not allocate spare
        // star-space here, which creates the visible blank band before news.
        homeDashboard.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 66 });
        homeDashboard.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.29, GridUnitType.Star), MinHeight = 150 });
        homeDashboard.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.02, GridUnitType.Star), MinHeight = 112 });

        var hero = C(BuildHomeCarousel(), new Thickness(0), hover: false);
        // The banner artwork must reach the card's outer bounds: no inner card padding.
        hero.Padding = new Thickness(0);
        hero.Background = Brushes.Transparent;
        hero.BorderThickness = new Thickness(0);
        hero.CornerRadius = new CornerRadius(8);
        hero.ClipToBounds = true;
        // Give the hero banner and the Play/status row a clearer visual separation.
        hero.Margin = new Thickness(0, 0, 0, 16);
        hero.VerticalAlignment = VerticalAlignment.Stretch;
        homeDashboard.Children.Add(hero);
        Grid.SetRow(hero, 0);

        var status = TwoColumns(.9, 2.1);
        status.Margin = new Thickness(0);
        var play = B("▶   Играть", (_, _) => HandlePlayClick());
        play.IsEnabled = true;
        play.ToolTip = "Проверить готовность к запуску Minecraft";
        play.Style = (Style)FindResource("PrimaryButtonStyle");
        play.MinHeight = 68; play.FontSize = 17; play.FontWeight = FontWeights.Bold;
        play.Margin = new Thickness(0, 0, 9, 0);
        play.HorizontalAlignment = HorizontalAlignment.Stretch;
        play.VerticalAlignment = VerticalAlignment.Stretch;
        status.Children.Add(play);
        var stats = ResponsiveGrid(3, 2, 1);
        foreach (var item in new[] { ("Статус сервера", "● Онлайн"), ("Онлайн", "2 431"), ("Пинг", "34 мс") })
        {
            // Use the shared card interaction: 98% at rest, 100% on hover.
            // The reserved 8px inter-card gutter keeps the full-size hover bounds separate.
            var statCard = C(S(T(item.Item1, 9, false, "#FFB8ADB5"), T(item.Item2, 15, true)), new Thickness(9));
            statCard.Margin = new Thickness(0, 0, 8, 0);
            statCard.MinHeight = 68;
            statCard.VerticalAlignment = VerticalAlignment.Stretch;
            stats.Children.Add(statCard);
        }
        Grid.SetColumn(stats, 1); status.Children.Add(stats);
        homeStatusGrid = status;
        homeDashboard.Children.Add(status);
        Grid.SetRow(status, 1);

        var newsSection = new Grid();
        newsSection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        newsSection.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var newsTitle = T("▣  Последние новости", 15, true);
        newsTitle.Margin = new Thickness(0, 0, 0, 5);
        newsSection.Children.Add(newsTitle);
        var news = ResponsiveGrid(3, 2);
        news.Margin = new Thickness(0);
        foreach (var n in new[] {
            ("СЕЗОН", "Новый сезон Battle Royale", "Сезонные боевые режимы"),
            ("ОБНОВЛЕНИЕ", "Генетика растений", "Новая система селекции"),
            ("СОБЫТИЕ", "Зимний фестиваль", "Праздничный игровой ивент") })
        {
            var artKey = n.Item2.Contains("Генетика") ? "genetics" : n.Item2.Contains("Зимний") ? "winter" : "battle";
            var cardBorder = CreateArtworkCard(artKey, n.Item1, n.Item2, n.Item3,
                () => OpenDetails(n.Item2, n.Item3));
            cardBorder.Margin = new Thickness(0, 0, 9, 0);
            cardBorder.VerticalAlignment = VerticalAlignment.Stretch;
            news.Children.Add(cardBorder);
        }
        homeNewsGrid = news;
        newsSection.Children.Add(news);
        Grid.SetRow(news, 1);
        homeDashboard.Children.Add(newsSection);
        Grid.SetRow(newsSection, 2);

        var modeSection = new Grid();
        modeSection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        modeSection.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var modeTitle = T("♧  Игровые режимы", 15, true);
        modeTitle.Margin = new Thickness(0, 4, 0, 5);
        modeSection.Children.Add(modeTitle);
        var modes = ResponsiveGrid(4, 2);
        modes.Margin = new Thickness(0);
        foreach (var m in new[] {
            ("laboratory", "Hub", "Лобби и навигация"),
            ("battle", "Anarchy", "Полная свобода"),
            ("genetics", "Mini Games", "Мини-игры"),
            ("battle", "Battle Royale", "Сезонное сражение")
        })
        {
            // Mode cards use only their title and description; no decorative mode icon.
            var modeCard = CreateArtworkCard(m.Item1, "", m.Item2, m.Item3,
                () => OpenDetails(m.Item2, m.Item3));
            modeCard.Margin = new Thickness(0, 0, 9, 0);
            modeCard.MinHeight = 92;
            modeCard.VerticalAlignment = VerticalAlignment.Stretch;
            modes.Children.Add(modeCard);
        }
        homeModesGrid = modes;
        modeSection.Children.Add(modes);
        Grid.SetRow(modes, 1);
        homeDashboard.Children.Add(modeSection);
        Grid.SetRow(modeSection, 3);

        PageContent.Children.Add(homeDashboard);
        UpdateResponsiveLayout();
    }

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

private UIElement BuildHomeCarousel()
    {
        var initialArtwork = ArtworkBrush("arena");
        var outer = new Grid
        {
            MinHeight = 178,
            Cursor = Cursors.Hand,
            ClipToBounds = true,
            // The outer panel is only the rounded viewport. The slide artwork
            // exists exactly once, on carouselContent, to prevent ghost/double images.
            Background = Brushes.Transparent
        };
        carouselContent = new Grid
        {
            Background = initialArtwork,
            ClipToBounds = true,
            RenderTransform = new TranslateTransform(),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        carouselNextArtwork = new Grid
        {
            Background = Brushes.Transparent,
            ClipToBounds = true,
            RenderTransform = new TranslateTransform(),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Visibility = Visibility.Collapsed
        };
        // Current slide first, incoming slide second: the incoming artwork must
        // render above the outgoing one while both move through the viewport.
        outer.Children.Add(carouselContent);
        outer.Children.Add(carouselNextArtwork);
        var artworkOverlay = new Grid { ClipToBounds = true, Background = Brushes.Transparent, Tag = "KeepArtwork" };
        
        var copy = new StackPanel { Margin = new Thickness(34, 18, 8, 12), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Left };
        var eyebrow = T("", 9, true, "#FFE32636", shadow: true, lineHeightMultiplier: 1.2);
        carouselTitle = T("", 27, true, shadow: true, lineHeightMultiplier: 1.2);
        carouselSubtitle = T("", 13, true, "#FFE32636", shadow: true, lineHeightMultiplier: 1.2);
        carouselDescription = T("", 10, false, "#FFD0C5CA", shadow: true, lineHeightMultiplier: 1.25);
        carouselCounter = T("", 9, true, "#FFB8ADB5", shadow: true);
        copy.Children.Add(eyebrow);
        copy.Children.Add(carouselTitle);
        copy.Children.Add(carouselSubtitle);
        copy.Children.Add(carouselDescription);
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(B("Подробнее  →", (s,e) => OpenDetails(carouselTitle?.Text ?? "Сезон", carouselDescription?.Text ?? ""), compact: true));
        actions.Children.Add(carouselCounter);
        copy.Children.Add(actions);
        copy.IsHitTestVisible = true;
        artworkOverlay.Children.Add(copy);
        carouselContent.Children.Add(artworkOverlay);
        carouselPanel = outer;

        // These are visual hints, not buttons. The whole corresponding half of
        // the banner handles navigation; controls placed on the banner are excluded.
        var previousHint = T("‹", 30, true, "#BFFFFFFF");
        previousHint.HorizontalAlignment = HorizontalAlignment.Left;
        previousHint.VerticalAlignment = VerticalAlignment.Center;
        previousHint.Margin = new Thickness(12, 0, 0, 0);
        previousHint.IsHitTestVisible = false;
        outer.Children.Add(previousHint);

        var nextHint = T("›", 30, true, "#BFFFFFFF");
        nextHint.HorizontalAlignment = HorizontalAlignment.Right;
        nextHint.VerticalAlignment = VerticalAlignment.Center;
        nextHint.Margin = new Thickness(0, 0, 12, 0);
        nextHint.IsHitTestVisible = false;
        outer.Children.Add(nextHint);

        outer.MouseLeftButtonDown += HomeCarousel_MouseLeftButtonDown;
        UpdateHomeSlide();
        carouselTimer.Stop();
        carouselTimer.Start();
        // Autoplay remains on its fixed ten-second cadence even while the pointer is over the banner.
        return outer;
    }

private void HomeCarousel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // A click on "Подробнее" (or any future banner button) must keep its own action.
        if (IsInsideButton(e.OriginalSource as DependencyObject))
            return;

        if (sender is not FrameworkElement banner || banner.ActualWidth <= 0)
            return;

        var clickPosition = e.GetPosition(banner).X;
        ChangeHomeSlide(clickPosition < banner.ActualWidth / 2 ? -1 : 1, true);
        e.Handled = true;
    }

private static bool IsInsideButton(DependencyObject? source)
    {
        while (source != null)
        {
            if (source is ButtonBase)
                return true;

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

private void ChangeHomeSlide(int direction, bool restartTimer)
    {
        if (homeSlides.Length == 0 || carouselContent == null || carouselNextArtwork == null || carouselTransitioning)
            return;

        if (restartTimer)
        {
            carouselTimer.Stop();
            carouselTimer.Start();
        }

        carouselTransitioning = true;
        var nextIndex = (homeSlideIndex + direction + homeSlides.Length) % homeSlides.Length;
        var width = Math.Max(1, carouselPanel?.ActualWidth ?? carouselContent.ActualWidth);
        carouselNextArtwork.Background = ArtworkBrush(nextIndex == 1 ? "home-winter" : nextIndex == 2 ? "home-laboratory" : "arena");
        carouselNextArtwork.Children.Clear();
        var nextOverlay = new Grid { ClipToBounds = true, Background = Brushes.Transparent };
        
        var nextCopy = new StackPanel { Margin = new Thickness(34, 18, 8, 12), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Left };
        var slide = homeSlides[nextIndex];
        nextCopy.Children.Add(T(slide.eyebrow, 9, true, "#FFE32636", shadow: true, lineHeightMultiplier: 1.2));
        nextCopy.Children.Add(T(slide.title, 27, true, shadow: true, lineHeightMultiplier: 1.2));
        nextCopy.Children.Add(T(slide.subtitle, 13, true, "#FFE32636", shadow: true, lineHeightMultiplier: 1.2));
        nextCopy.Children.Add(T(slide.description, 10, false, "#FFD0C5CA", shadow: true, lineHeightMultiplier: 1.25));
        var nextActions = new StackPanel { Orientation = Orientation.Horizontal };
        nextActions.Children.Add(B("Подробнее  →", (s,e) => OpenDetails(slide.title, slide.description), compact: true));
        nextActions.Children.Add(T($"{nextIndex + 1} / {homeSlides.Length}", 9, true, "#FFB8ADB5"));
        nextCopy.Children.Add(nextActions);
        nextOverlay.Children.Add(nextCopy);
        carouselNextArtwork.Children.Add(nextOverlay);
        carouselNextArtwork.Visibility = Visibility.Visible;
        var currentTransform = (TranslateTransform)carouselContent.RenderTransform;
        var nextTransform = (TranslateTransform)carouselNextArtwork.RenderTransform;
        currentTransform.X = 0;
        nextTransform.X = direction > 0 ? width : -width;

        var easing = new CubicEase { EasingMode = EasingMode.EaseInOut };
        var duration = TimeSpan.FromMilliseconds(420);
        var currentSlide = new DoubleAnimation(0, direction > 0 ? -width : width, duration) { EasingFunction = easing };
        var incomingSlide = new DoubleAnimation(nextTransform.X, 0, duration) { EasingFunction = easing };
        incomingSlide.Completed += (_, _) =>
        {
            homeSlideIndex = nextIndex;
            carouselContent.Background = carouselNextArtwork.Background;
            currentTransform.BeginAnimation(TranslateTransform.XProperty, null);
            nextTransform.BeginAnimation(TranslateTransform.XProperty, null);
            currentTransform.X = 0;
            nextTransform.X = 0;
            carouselNextArtwork.Visibility = Visibility.Collapsed;
            carouselNextArtwork.Background = Brushes.Transparent;
            UpdateHomeSlide();
            carouselTransitioning = false;
        };
        carouselContent.BeginAnimation(OpacityProperty, null);
        carouselNextArtwork.BeginAnimation(OpacityProperty, null);
        // Animate the TranslateTransform itself (XProperty belongs to that
        // transform, not to the Grid). Animating the Grid was a no-op.
        currentTransform.BeginAnimation(TranslateTransform.XProperty, currentSlide);
        nextTransform.BeginAnimation(TranslateTransform.XProperty, incomingSlide);
    }

private void UpdateHomeSlide()
    {
        if (carouselTitle == null || carouselSubtitle == null || carouselDescription == null) return;
        var slide = homeSlides[homeSlideIndex];
        // The eyebrow is the first child in the carousel text stack.
        if (carouselTitle.Parent is StackPanel panel && panel.Children[0] is TextBlock eyebrow)
            eyebrow.Text = slide.eyebrow;
        carouselTitle.Text = slide.title;
        carouselSubtitle.Text = slide.subtitle;
        carouselDescription.Text = slide.description;
        if (carouselCounter != null) carouselCounter.Text = $"{homeSlideIndex + 1} / {homeSlides.Length}";
        var artwork = ArtworkBrush(homeSlideIndex == 1 ? "home-winter" : homeSlideIndex == 2 ? "home-laboratory" : "arena");
        if (carouselContent != null)
            carouselContent.Background = artwork;
    }
}
