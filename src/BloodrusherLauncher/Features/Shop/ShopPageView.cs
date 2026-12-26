using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Bloodrusher.Application.Features;

namespace BloodrusherLauncher;

public sealed class ShopPageView : UserControl
{
    private readonly LauncherPageContext context;
    private readonly ShopPageViewModel viewModel;
    private Grid? shopLayoutGrid;
    private ScrollViewer? shopProductsScroll;
    private StackPanel? shopContent;

    public ShopPageView(LauncherPageContext context, ShopPageViewModel viewModel)
    {
        this.context = context ?? throw new ArgumentNullException(nameof(context));
        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        Build();
    }

    public void UpdateViewport(double availableHeight)
    {
        if (shopLayoutGrid is null || availableHeight <= 0 || double.IsInfinity(availableHeight))
            return;
        if (double.IsNaN(shopLayoutGrid.Height) || double.IsInfinity(shopLayoutGrid.Height) ||
            Math.Abs(shopLayoutGrid.Height - availableHeight) > 1)
            shopLayoutGrid.Height = availableHeight;
    }

    private Brush card => context.CardBrush();
    private Brush muted => context.MutedBrush();
    private Brush accent => context.AccentBrush();
    private Brush line => context.LineBrush();
    private Color interactionColor => context.InteractionColor();

    private TextBlock T(string text, double size = 13, bool bold = false, string color = "#FFF3EEF0", bool shadow = false, double lineHeightMultiplier = 1.4)
        => context.Text(text, size, bold, color, shadow, lineHeightMultiplier);
    private StackPanel S(params UIElement[] children) => context.CreateStack(children);
    private Border C(UIElement content, Thickness? padding = null, bool hover = true, Brush? idleBorder = null, Brush? hoverBorder = null, bool scaleOnHover = true)
        => context.Card(content, padding, hover, idleBorder, hoverBorder, scaleOnHover);
    private Button B(string text, RoutedEventHandler? action = null, bool compact = false)
        => context.Button(text, action, compact);
    private Brush Brush(string value) => context.Brush(value);
    private Grid TwoColumns(double left = 1, double right = 1) => context.TwoColumns(left, right);
    private UniformGrid ResponsiveGrid(int wide, int compact = 2, int narrow = 1) => context.ResponsiveGrid(wide, compact, narrow);
    private Grid CreateStandardTabGrid(string[] labels, Action<string> onSelected, Func<string, string>? displayLabel = null)
        => context.Tabs(labels, onSelected, displayLabel);
    private Grid CreateArtworkViewport(string art, UIElement overlay, out Border imageShade, double radius = 12)
    {
        var result = context.ArtworkViewport(art, overlay, radius);
        imageShade = result.Shade;
        return result.Viewport;
    }
    private void ApplySixteenByNine(FrameworkElement element) => context.ApplySixteenByNine(element);
    private void RegisterEditablePanel(FrameworkElement element) => context.RegisterEditablePanel(element);
    private void ToastMsg(string message) => context.Notify(message);
    private void OpenDetails(string title, string body, string? key = null) => context.OpenDetails(title, body, key);

    private void Build()
    {
        // Compact season pass strip on the left; account tools remain grouped on the right.
        var shopLayout = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        shopLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        shopLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var topRow = TwoColumns(2.45, .95);
        topRow.RowDefinitions[0].Height = GridLength.Auto;
        topRow.VerticalAlignment = VerticalAlignment.Top;
        var battlePassPanel = C(CreateBattlePassBanner(), new Thickness(19), hover: false);
        battlePassPanel.Background = card;
        battlePassPanel.BorderBrush = line;
        battlePassPanel.BorderThickness = new Thickness(1);
        battlePassPanel.CornerRadius = new CornerRadius(9);
        topRow.Children.Add(battlePassPanel);

        var promo = new TextBox
        {
            Height = 30,
            MinWidth = 0,
            Margin = new Thickness(0, 0, 6, 0),
            Padding = new Thickness(8, 5, 8, 5),
            Background = Brush("#FF211820"),
            Foreground = Brushes.White,
            BorderBrush = line,
            BorderThickness = new Thickness(1),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        promo.Text = viewModel.PromoCode;
        promo.TextChanged += (_, _) => viewModel.PromoCode = promo.Text;
        var promoAction = B("Активировать", (s,e) =>
            ToastMsg(string.IsNullOrWhiteSpace(shopPageViewModel.PromoCode) ? "Введите промокод" : "Промокод не найден (демо)"));
        promoAction.Margin = new Thickness(0);
        promoAction.MinWidth = 94;
        var promoRow = new Grid { Margin = new Thickness(0, 5, 0, 0) };
        promoRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        promoRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        promoRow.Children.Add(promo);
        Grid.SetColumn(promoAction, 1);
        promoRow.Children.Add(promoAction);

        var accountPanel = S(
            T("БАЛАНС АККАУНТА", 9, true, "#FFE05A64"),
            T("2 750 BR", 25, true),
            T("Баланс демонстрационный", 8, false, "#FFB8ADB5"),
            B("＋ Пополнить баланс", (s,e) => ToastMsg("Пополнение баланса пока не подключено.")),
            new Border { Height = 1, Background = line, Margin = new Thickness(0, 7, 0, 7) },
            T("ПРОМОКОД", 10, true, "#FFE05A64"),
            T("Введите промокод для активации", 9, false, "#FFB8ADB5"),
            promoRow);
        topRow.Children.Add(C(accountPanel, new Thickness(12)));
        Grid.SetColumn(topRow.Children[1], 1);
        Grid.SetRow(topRow, 0);
        shopLayout.Children.Add(topRow);

        var catalogue = new Grid { Margin = new Thickness(0), VerticalAlignment = VerticalAlignment.Stretch };
        catalogue.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        catalogue.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var tabs = CreateStandardTabGrid(
            new[] { "Главная", "Привилегии", "Боевой пропуск", "Коины", "Другое" },
            tab => { viewModel.SelectCategory(tab); RenderShopCategory(); },
            tab => " " + tab + " ");
        catalogue.Children.Add(tabs);

        shopContent = new StackPanel();
        var productsScroll = new ScrollViewer
        {
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            CanContentScroll = false,
            PanningMode = PanningMode.VerticalOnly,
            Content = shopContent,
            Background = Brushes.Transparent,
            Focusable = true
        };

        // Keep the catalogue scroll independent, but hand the wheel back to the
        // page when the catalogue reaches either end. This prevents the nested
        // MainScrollViewer from feeling stuck and lets the last product row be reached.
        productsScroll.PreviewMouseWheel += (_, e) =>
        {
            if (e.Delta == 0 || productsScroll.ScrollableHeight <= 0)
                return;

            var currentOffset = productsScroll.VerticalOffset;
            var targetOffset = Math.Clamp(
                currentOffset - e.Delta * 0.8,
                0,
                productsScroll.ScrollableHeight);

            if (Math.Abs(targetOffset - currentOffset) > 0.1)
            {
                productsScroll.ScrollToVerticalOffset(targetOffset);
                e.Handled = true;
            }
        };
        Grid.SetRow(productsScroll, 1);
        catalogue.Children.Add(productsScroll);
        Grid.SetRow(catalogue, 1);
        shopLayout.Children.Add(catalogue);

        shopLayoutGrid = shopLayout;
        shopProductsScroll = productsScroll;
        shopLayout.Height = context.MainViewportHeight() > 0
            ? context.MainViewportHeight()
            : context.MainContentHeight();
        shopLayout.Loaded += (_, _) => context.ScheduleResponsiveRefresh();
        Content = shopLayout;

        RenderShopCategory();
    }

private Border CreateBattlePassBanner()
    {
        const double purchaseWidth = 264;
        const double rewardWidth = 214;
        const int rewardCount = 20;
        const int currentLevel = 12;
        const int xpIntoLevel = 380;
        const int xpPerLevel = 1000;
        const int totalSeasonXp = (currentLevel - 1) * xpPerLevel + xpIntoLevel;
        const double gap = 8;

        var surfaceColor = card is SolidColorBrush surfaceBrush
            ? surfaceBrush.Color
            : Color.FromRgb(30, 18, 27);
        var passAccentColor = interactionColor;
        Color Blend(Color tint, Color baseColor, double amount) => Color.FromRgb(
            (byte)Math.Clamp(baseColor.R + (tint.R - baseColor.R) * amount, 0, 255),
            (byte)Math.Clamp(baseColor.G + (tint.G - baseColor.G) * amount, 0, 255),
            (byte)Math.Clamp(baseColor.B + (tint.B - baseColor.B) * amount, 0, 255));
        var purchaseBackground = new LinearGradientBrush(
            Blend(passAccentColor, surfaceColor, .25),
            Blend(passAccentColor, surfaceColor, .10), 90);
        var issuedTileBackground = new SolidColorBrush(Blend(passAccentColor, surfaceColor, .22));
        var lockedTileBackground = new SolidColorBrush(Blend(passAccentColor, surfaceColor, .07));
        var progressTrackBackground = new SolidColorBrush(Blend(passAccentColor, surfaceColor, .12));
        var progressStart = Blend(Colors.White, passAccentColor, .18);
        var progressEnd = Blend(Colors.Black, passAccentColor, .22);

        // This is now a transparent content host. The single visible panel,
        // its background, border and combined padding belong to the outer card in Shop().
        var pass = new Border
        {
            CornerRadius = new CornerRadius(0),
            BorderThickness = new Thickness(0),
            BorderBrush = Brushes.Transparent,
            Background = Brushes.Transparent,
            Padding = new Thickness(0),
            ClipToBounds = false,
            Tag = "ThemeManaged"
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var heading = new Grid { Margin = new Thickness(0, 0, 0, 7) };
        heading.ColumnDefinitions.Add(new ColumnDefinition());
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.Children.Add(S(
            T("БОЕВОЙ ПРОПУСК · СЕЗОН I", 9, true, "#FFE05A64"),
            T("Багровый Рассвет", 18, true)));
        var xpLabel = T("УРОВЕНЬ " + currentLevel + "  ·  " + xpIntoLevel + " / " + xpPerLevel + " XP", 9, true, "#FFB8ADB5");
        xpLabel.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(xpLabel, 1);
        heading.Children.Add(xpLabel);
        root.Children.Add(heading);

        var contentRow = new Grid { Margin = new Thickness(0, 0, 0, 2) };
        contentRow.RowDefinitions.Add(new RowDefinition { Height = new GridLength(220) });
        contentRow.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
        contentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(purchaseWidth) });
        contentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        contentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(27) });
        contentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        contentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(27) });

        var purchase = new Border
        {
            MinHeight = 210,
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            BorderBrush = line,
            Background = purchaseBackground,
            Padding = new Thickness(15),
            Margin = new Thickness(0, 0, 0, 3)
        };
        var purchaseStack = S(
            T("ДОСТУП К ПРЕМИУМУ", 9, true, "#FFE05A64"),
            T("Боевой пропуск", 18, true),
            T("Открой дополнительную линейку наград сезона.", 10, false, "#FFD0AEB7"),
            T("249 ₽", 25, true));
        purchaseStack.VerticalAlignment = VerticalAlignment.Center;
        var purchaseButton = B("Купить пропуск", (s,e) =>
            ToastMsg("Покупка боевого пропуска за 249 ₽ пока не подключена."));
        purchaseButton.MinHeight = 34;
        purchaseButton.MinWidth = 0;
        purchaseButton.Margin = new Thickness(0, 8, 0, 0);
        purchaseStack.Children.Add(purchaseButton);
        purchase.Child = purchaseStack;
        Grid.SetRowSpan(purchase, 2);
        contentRow.Children.Add(purchase);

        var rewardData = new[]
        {
            ("СТАРТ", "Монеты", "100 BR", "◈"),
            ("ЯЩИК", "Обычный ящик", "1 шт.", "▣"),
            ("КОСМЕТИКА", "Эмблема сезона", "1 шт.", "✦"),
            ("РЕСУРСЫ", "Кристаллы", "250", "◆"),
            ("КЛЮЧ", "Ключ от кейса", "1 шт.", "⚿"),
            ("КОИНЫ", "Монеты", "250 BR", "◈"),
            ("НАБОР", "Набор ресурсов", "1 шт.", "▤"),
            ("КОСМЕТИКА", "Эффект следа", "1 шт.", "✧"),
            ("РЕДКОЕ", "Редкий ящик", "1 шт.", "▣"),
            ("ФИНАЛ", "Награда сезона", "Эксклюзив", "♛"),
            ("КОИНЫ", "Монеты", "500 BR", "◈"),
            ("ЯЩИК", "Редкий ящик", "1 шт.", "▣"),
            ("КОСМЕТИКА", "Аура багрового огня", "1 шт.", "✹"),
            ("РЕСУРСЫ", "Кристаллы", "500", "◆"),
            ("КЛЮЧ", "Золотой ключ", "1 шт.", "⚿"),
            ("НАБОР", "Набор исследователя", "1 шт.", "▤"),
            ("КОИНЫ", "Монеты", "750 BR", "◈"),
            ("РЕДКОЕ", "Эпический ящик", "1 шт.", "▣"),
            ("КОСМЕТИКА", "Плащ сезона", "1 шт.", "✦"),
            ("ФИНАЛ", "Трофей сезона", "Эксклюзив", "♛")
        };

        var rewardTrack = new Grid
        {
            Width = rewardCount * (rewardWidth + gap),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        rewardTrack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(132) });
        rewardTrack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(25) });
        rewardTrack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        rewardTrack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(28) });
        // Space between the XP bar and the native horizontal scrollbar.
        rewardTrack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
        for (var i = 0; i < rewardCount; i++)
            rewardTrack.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(rewardWidth + gap) });

        for (var i = 0; i < rewardData.Length; i++)
        {
            var level = i + 1;
            var reward = rewardData[i];
            var issued = level <= currentLevel;
            var tile = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(issued ? 2 : 1),
                BorderBrush = issued ? accent : line,
                Background = issued ? issuedTileBackground : lockedTileBackground,
                Padding = new Thickness(9, 8, 9, 7),
                Margin = new Thickness(0, 0, gap, 5),
                Effect = issued ? new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = passAccentColor,
                    BlurRadius = 15,
                    ShadowDepth = 0,
                    Opacity = 0.62
                } : null
            };

            var levelLabel = T("УРОВЕНЬ " + level, 8, true, "#FFE05A64");
            levelLabel.Foreground = issued ? accent : muted;
            levelLabel.TextWrapping = TextWrapping.NoWrap;
            levelLabel.VerticalAlignment = VerticalAlignment.Center;

            var status = T(issued ? "ВЫДАНО" : "ЗАКРЫТО", 7, true, "#FFB8ADB5");
            status.Foreground = issued ? accent : muted;
            status.TextWrapping = TextWrapping.NoWrap;
            status.TextAlignment = TextAlignment.Right;
            status.HorizontalAlignment = HorizontalAlignment.Right;
            status.VerticalAlignment = VerticalAlignment.Center;

            var tileHeader = new Grid { Margin = new Thickness(0, 0, 0, 3) };
            tileHeader.ColumnDefinitions.Add(new ColumnDefinition());
            tileHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tileHeader.Children.Add(levelLabel);
            Grid.SetColumn(status, 1);
            tileHeader.Children.Add(status);

            var icon = T(reward.Item4, 30, true, "#FFB8ADB5");
            icon.Foreground = issued ? accent : muted;
            icon.Margin = new Thickness(0, 0, 0, 1);
            icon.TextWrapping = TextWrapping.NoWrap;
            var category = T(reward.Item1, 7, true, "#FFB8ADB5");
            category.Foreground = muted;
            category.TextWrapping = TextWrapping.NoWrap;
            var itemName = T(reward.Item2, 10, true);
            itemName.TextWrapping = TextWrapping.NoWrap;
            itemName.TextTrimming = TextTrimming.CharacterEllipsis;
            var itemValue = T(reward.Item3, 8, false, "#FFB8ADB5");
            itemValue.Foreground = muted;
            itemValue.TextWrapping = TextWrapping.NoWrap;

            var tileStack = S(tileHeader, icon, category, itemName, itemValue);
            tileStack.VerticalAlignment = VerticalAlignment.Top;
            if (!issued)
                tile.Opacity = 0.78;
            tile.Child = tileStack;
            Grid.SetColumn(tile, i);
            rewardTrack.Children.Add(tile);
        }

        // XP milestone labels remain aligned with their reward cards while scrolling.
        for (var i = 0; i < rewardCount; i++)
        {
            var marker = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, gap, 0)
            };
            marker.Children.Add(new Border { Width = 1, Height = 6, Background = accent });
            marker.Children.Add(T((i + 1) * xpPerLevel + " XP", 8, true, "#FFB8ADB5"));
            Grid.SetColumn(marker, i);
            Grid.SetRow(marker, 1);
            rewardTrack.Children.Add(marker);
        }

        var scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Visible,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            CanContentScroll = false,
            PanningMode = PanningMode.HorizontalOnly,
            Content = rewardTrack,
            Background = Brushes.Transparent,
            Focusable = true
        };
        scroll.PreviewMouseWheel += (_, e) =>
        {
            if (e.Delta != 0 && scroll.ScrollableWidth > 0)
            {
                scroll.ScrollToHorizontalOffset(Math.Clamp(scroll.HorizontalOffset + e.Delta * 1.15, 0, scroll.ScrollableWidth));
                e.Handled = true;
            }
        };
        Grid.SetColumn(scroll, 3);
        Grid.SetRow(scroll, 0);
        contentRow.Children.Add(scroll);

        var leftArrow = T("‹", 25, true, "#FFB8ADB5");
        leftArrow.Foreground = muted;
        var leftZone = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = leftArrow };
        ((TextBlock)leftZone.Child).HorizontalAlignment = HorizontalAlignment.Center;
        ((TextBlock)leftZone.Child).VerticalAlignment = VerticalAlignment.Center;
        leftZone.MouseLeftButtonDown += (_, e) =>
        {
            scroll.ScrollToHorizontalOffset(Math.Max(0, scroll.HorizontalOffset - 260));
            e.Handled = true;
        };
        Grid.SetColumn(leftZone, 2);
        Grid.SetRow(leftZone, 0);
        contentRow.Children.Add(leftZone);

        var rightArrow = T("›", 25, true, "#FFB8ADB5");
        rightArrow.Foreground = muted;
        var rightZone = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = rightArrow };
        ((TextBlock)rightZone.Child).HorizontalAlignment = HorizontalAlignment.Center;
        ((TextBlock)rightZone.Child).VerticalAlignment = VerticalAlignment.Center;
        rightZone.MouseLeftButtonDown += (_, e) =>
        {
            scroll.ScrollToHorizontalOffset(Math.Min(scroll.ScrollableWidth, scroll.HorizontalOffset + 260));
            e.Handled = true;
        };
        Grid.SetColumn(rightZone, 4);
        Grid.SetRow(rightZone, 0);
        contentRow.Children.Add(rightZone);

        // Season progress is part of the same long content strip as rewards.
        // It therefore moves horizontally in perfect sync with the reward cards.
        var progressHeader = new Grid { Margin = new Thickness(0, 1, 0, 2) };
        progressHeader.ColumnDefinitions.Add(new ColumnDefinition());
        progressHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var progressTitle = T("ПРОГРЕСС СЕЗОНА", 8, true, "#FFB8ADB5");
        progressTitle.Foreground = muted;
        progressHeader.Children.Add(progressTitle);
        var progressValue = T(totalSeasonXp.ToString("N0") + " / " + (rewardCount * xpPerLevel).ToString("N0") + " XP", 8, false, "#FFB8ADB5");
        Grid.SetColumn(progressValue, 1);
        progressHeader.Children.Add(progressValue);
        Grid.SetRow(progressHeader, 2);
        Grid.SetColumnSpan(progressHeader, rewardCount);
        rewardTrack.Children.Add(progressHeader);

        var segmentedBar = new Grid
        {
            Height = 28,
            Margin = new Thickness(0, 2, 0, 0),
            ClipToBounds = true,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        for (var i = 0; i < rewardCount; i++)
            segmentedBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        for (var i = 0; i < rewardCount; i++)
        {
            var segmentStart = i * xpPerLevel;
            var segmentProgress = Math.Clamp(totalSeasonXp - segmentStart, 0, xpPerLevel);
            var cell = new Border
            {
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 2, 0),
                Background = progressTrackBackground,
                BorderBrush = line,
                BorderThickness = new Thickness(0, 0, 1, 0)
            };
            var cellContent = new Grid();
            cell.Child = cellContent;
            if (segmentProgress > 0)
            {
                var segmentFill = new Border
                {
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Width = 0,
                    Background = new LinearGradientBrush(progressStart, progressEnd, 0)
                };
                cellContent.Children.Add(segmentFill);
                cell.SizeChanged += (_, e) => segmentFill.Width = e.NewSize.Width * (segmentProgress / (double)xpPerLevel);
                cell.Loaded += (_, _) => segmentFill.Width = cell.ActualWidth * (segmentProgress / (double)xpPerLevel);
            }

            var label = T(((i + 1) * xpPerLevel / 1000) + "k", 8, true, "#FFB8ADB5");
            label.Foreground = segmentProgress > 0 ? Brushes.White : muted;
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.VerticalAlignment = VerticalAlignment.Center;
            cellContent.Children.Add(label);
            Grid.SetColumn(cell, i);
            segmentedBar.Children.Add(cell);
        }

        Grid.SetRow(segmentedBar, 3);
        Grid.SetColumnSpan(segmentedBar, rewardCount);
        rewardTrack.Children.Add(segmentedBar);


        Grid.SetRow(contentRow, 1);
        root.Children.Add(contentRow);
        pass.Child = root;
        return pass;
    }

private Border CreateShopProductCard(string name, string description, string price, string art)
    {
        const double radius = 12;
        var imageCopy = S(
            T(description.ToUpperInvariant(), 8, true, "#FFE32636", shadow: true, lineHeightMultiplier: 1.2),
            T(name, 16, true, shadow: true, lineHeightMultiplier: 1.2),
            T(price, 13, true, shadow: true, lineHeightMultiplier: 1.2));
        imageCopy.Margin = new Thickness(14, 12, 10, 10);
        imageCopy.VerticalAlignment = VerticalAlignment.Top;
        imageCopy.HorizontalAlignment = HorizontalAlignment.Left;

        var artwork = CreateArtworkViewport(art, imageCopy, out var imageShade, radius);
        ApplySixteenByNine(artwork);

        var actions = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        var details = B("Подробнее", (s,e) => OpenDetails(name, description + ". Демонстрационная карточка товара.", "product-detail:" + name));
        var buy = B("Купить", (s,e) => ToastMsg("Покупка товара «" + name + "» пока не подключена."));
        details.Margin = new Thickness(0, 0, 4, 0);
        buy.Margin = new Thickness(4, 0, 0, 0);
        details.HorizontalAlignment = HorizontalAlignment.Stretch;
        buy.HorizontalAlignment = HorizontalAlignment.Stretch;
        Grid.SetColumn(details, 0);
        Grid.SetColumn(buy, 1);
        actions.Children.Add(details);
        actions.Children.Add(buy);

        var content = S(artwork, actions);
        var cardBorder = C(content, new Thickness(8), hover: true);
        cardBorder.CornerRadius = new CornerRadius(radius);
        cardBorder.Uid = "shop-product:" + name;
        cardBorder.MouseEnter += (_, _) => imageShade.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0, TimeSpan.FromMilliseconds(180)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
        cardBorder.MouseLeave += (_, _) => imageShade.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0.14, TimeSpan.FromMilliseconds(160)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
#if DEVELOPER_BUILD
        context.RegisterEditablePanel(cardBorder);
#endif
        return cardBorder;
    }

private void RenderShopCategory()
    {
        if (shopContent == null) return;
        shopProductsScroll?.ScrollToVerticalOffset(0);
        shopContent.Children.Clear();
        shopContent.Children.Add(T(viewModel.SelectedCategory == "Главная" ? "Популярные товары" : viewModel.SelectedCategory, 15, true));
        var products = viewModel.SelectedCategory switch {
            "Привилегии" => new[] {
                ("LEGEND", "Привилегия", "1 499 ₽"), ("PREMIUM", "Привилегия", "899 ₽"),
                ("VIP", "Привилегия", "499 ₽"), ("ELITE", "Привилегия", "699 ₽"),
                ("HERO", "Привилегия", "1 999 ₽"), ("ULTRA", "Привилегия", "2 499 ₽"),
                ("START", "Привилегия", "199 ₽"), ("TITAN", "Привилегия", "3 499 ₽")
            },
            "Боевой пропуск" => new[] {
                ("BATTLE PASS", "Сезонный пропуск", "249 ₽"), ("BATTLE PASS PLUS", "Премиум-набор", "399 ₽")
            },
            "Коины" => new[] {
                ("500 BR", "Игровая валюта", "149 ₽"), ("1 000 BR", "Игровая валюта", "249 ₽"),
                ("2 500 BR", "Игровая валюта", "499 ₽"), ("5 000 BR", "Игровая валюта", "799 ₽"),
                ("10 000 BR", "Игровая валюта", "1 399 ₽"), ("25 000 BR", "Игровая валюта", "2 999 ₽"),
                ("50 000 BR", "Игровая валюта", "4 999 ₽"), ("100 000 BR", "Игровая валюта", "8 999 ₽")
            },
            "Другое" => new[] {
                ("Сюрпризный набор", "Набор предметов", "299 ₽"), ("Набор строителя", "Набор предметов", "199 ₽"),
                ("Набор исследователя", "Набор предметов", "349 ₽"), ("Набор коллекционера", "Набор предметов", "599 ₽"),
                ("Ключ от кейса", "Ключи и контейнеры", "79 ₽"), ("Большой набор", "Набор предметов", "799 ₽")
            },
            _ => new[] {
                ("LEGEND", "Привилегия", "1 499 ₽"), ("BATTLE PASS", "Боевой пропуск", "249 ₽"),
                ("500 BR", "Коины", "149 ₽"), ("Сюрпризный набор", "Набор предметов", "299 ₽"),
                ("PREMIUM", "Привилегия", "899 ₽"), ("1 000 BR", "Коины", "249 ₽"),
                ("Набор строителя", "Набор предметов", "199 ₽"), ("VIP", "Привилегия", "499 ₽"),
                ("5 000 BR", "Коины", "799 ₽"), ("Набор исследователя", "Набор предметов", "349 ₽"),
                ("ELITE", "Привилегия", "699 ₽"), ("Ключ от кейса", "Ключи и контейнеры", "79 ₽")
            }
        };
        var grid = ResponsiveGrid(4, 2, 1);
        foreach (var p in products)
        {
            var art = p.Item2.Contains("пропуск") || p.Item1.Contains("BATTLE") ? "battle" :
                p.Item2.Contains("Коины") ? "genetics" :
                p.Item2.Contains("Набор") || p.Item1.Contains("набор") ? "winter" : "laboratory";
            grid.Children.Add(CreateShopProductCard(p.Item1, p.Item2, p.Item3, art));
        }
        shopContent.Children.Add(grid);
#if DEVELOPER_BUILD
        context.RefreshPageLayout();
#else
        context.RefreshPageLayout();
#endif
    }}
