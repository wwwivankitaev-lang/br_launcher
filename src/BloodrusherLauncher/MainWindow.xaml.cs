using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Bloodrusher.Application.Characters;
using Bloodrusher.Application.Features;
using Bloodrusher.Application.Navigation;
using Bloodrusher.Application.Settings;

namespace BloodrusherLauncher;

public partial class MainWindow : Window
{
    private string activePage = "Главная";
    private string shopCategory { get => shopPageViewModel.SelectedCategory; set => shopPageViewModel.SelectedCategory = value; }
    private string newsCategory { get => newsPageViewModel.SelectedCategory; set => newsPageViewModel.SelectedCategory = value; }
    private string selectedTheme = "Кровавая";
    private string selectedLanguage = "Русский";
    private int selectedRam = 6;
    private bool notifications = true;
    private bool detailsOpen;
    private bool detailsClosing;
    private int detailsTransitionVersion;
    private double detailsColumnExpandedWidth = 312;
    private string detailsItemKey = "";
#if DEVELOPER_BUILD
    private bool detailsOpening;
#endif
    private bool carouselEditingLocked;
    private int homeSlideIndex { get => homePageViewModel.SlideIndex; set => homePageViewModel.SlideIndex = value; }
    private bool carouselTransitioning;
    private bool disableCardHover;
    private bool isClosing;
    private bool windowWasMinimized;
    private bool windowWasDeactivated;
    private bool ambientSuspended;
    private bool isAdjustingAspectRatio;
    private System.Windows.Threading.DispatcherOperation? responsiveRefreshOperation;
    private DispatcherOperation? profileSkinViewerRefreshOperation;
    private const int MaxVisibleToasts = 4;
    private readonly Dictionary<Border, DispatcherTimer> activeToastTimers = new();
    private readonly HashSet<Border> closingToastCards = new();
    private bool isUpdatingResponsiveLayout;
    private Grid? homeDashboard;
    private UniformGrid? homeNewsGrid;
    private UniformGrid? homeModesGrid;
    private Grid? homeStatusGrid;
    private readonly DispatcherTimer carouselTimer = new() { Interval = TimeSpan.FromSeconds(10) };
    private TextBlock? carouselTitle;
    private TextBlock? carouselSubtitle;
    private TextBlock? carouselDescription;
    private TextBlock? carouselCounter;
    private Grid? carouselPanel;
    private Grid? carouselContent;
    private Grid? carouselNextArtwork;
    private readonly (string eyebrow, string title, string subtitle, string description)[] homeSlides =
    {
        ("СЕЗОН I • BATTLE ROYALE", "BATTLE ROYALE", "БАГРОВЫЕ РАССВЕТЫ", "Новый сезон, испытания и награды уже ждут тебя."),
        ("СОБЫТИЕ • ЗИМА", "ЗИМНИЙ ФЕСТИВАЛЬ", "ПРАЗДНИК BLOODRUSHER", "События, задания и тематические награды."),
        ("ОБНОВЛЕНИЕ • 1.4.0", "НОВЫЕ ВОЗМОЖНОСТИ", "ОБНОВЛЕНИЕ СЕРВЕРА", "Новые механики и улучшения игрового мира.")
    };
    private Brush card = Brush("#EF17141B");
    private Brush muted = Brush("#FFB8ADB5");
    private Brush accent = Brush("#FFE33D48");
    private Brush line = Brush("#FF4B3038");
    private Color interactionColor = Color.FromRgb(255, 41, 72);
    private readonly ICharacterService characterService;
    private readonly ILauncherSettingsService settingsService;
    private readonly LauncherSettingsViewModel settingsViewModel;
    private readonly LauncherPageContext pageContext;
    private readonly HomePageViewModel homePageViewModel;
    private readonly ProfilePageViewModel profilePageViewModel;
    private readonly ShopPageViewModel shopPageViewModel;
    private readonly NewsPageViewModel newsPageViewModel;
    private readonly AboutPageViewModel aboutPageViewModel;
    private readonly PageLifecycleCoordinator pageLifecycleCoordinator = new();
    private readonly IReadOnlyDictionary<string, FeaturePageRegistration> featurePages;
    private readonly CharacterSelectorView homeCharacterSelector;
    private readonly CharacterSelectorView profileCharacterSelector;

    public MainWindow(
        ICharacterService characterService,
        ILauncherSettingsService settingsService,
        LauncherSettingsViewModel settingsViewModel)
    {
        this.characterService = characterService ?? throw new ArgumentNullException(nameof(characterService));
        this.settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        this.settingsViewModel = settingsViewModel ?? throw new ArgumentNullException(nameof(settingsViewModel));
        homePageViewModel = new HomePageViewModel(this.characterService);
        profilePageViewModel = new ProfilePageViewModel(this.characterService);
        shopPageViewModel = new ShopPageViewModel();
        newsPageViewModel = new NewsPageViewModel();
        aboutPageViewModel = new AboutPageViewModel();

        var savedSettings = this.settingsService.Current;
        selectedTheme = savedSettings.Theme;
        selectedLanguage = savedSettings.Language;
        selectedRam = savedSettings.RamGigabytes;
        notifications = savedSettings.NotificationsEnabled;

        homeCharacterSelector = new CharacterSelectorView(
            this.characterService,
            homePageViewModel.CharacterSelector,
            DefaultSteveSkinBase64);
        profileCharacterSelector = new CharacterSelectorView(
            this.characterService,
            profilePageViewModel.CharacterSelector,
            DefaultSteveSkinBase64);
        InitializeComponent();
        pageContext = CreatePageContext();
        featurePages = CreateFeatureRegistry();
        profileCharacterPreview.ErrorOccurred += message => ToastMsg(message);
        homeCharacterSelector.NotificationRequested += ToastMsg;
        profileCharacterSelector.NotificationRequested += ToastMsg;
        profileCharacterSelector.SkinUploadRequested += (_, _) => UploadSkinForActiveCharacter();
        this.characterService.StateChanged += OnCharacterServiceStateChanged;
        this.settingsService.Changed += OnLauncherSettingsChanged;
        this.settingsViewModel.ThemePreviewRequested += OnSettingsThemePreviewRequested;
        this.settingsViewModel.NotificationRequested += ToastMsg;
        carouselEditingLocked = false;
#if DEVELOPER_BUILD
        InitializeVisualEditor();
#endif
        carouselTimer.Tick += (_, _) => ChangeHomeSlide(1, false);
        Loaded += (_, _) =>
        {
            ScheduleResponsiveRefresh();
            ApplyBackgroundPreset();
            StartAmbientBackground();
            QueueScrollBarThemeRefresh();
            QueueProfilePreviewPreparation();
            if (activePage == "Главная" && !ambientSuspended && carouselPanel != null)
                carouselTimer.Start();
        };
        Deactivated += (_, _) =>
        {
            windowWasDeactivated = true;
            SuspendAmbientEffects();
            QueueScrollBarThemeRefresh();
        };
        Activated += (_, _) =>
        {
            ResumeAmbientEffects();
            ScheduleResponsiveRefresh();
            QueueScrollBarThemeRefresh();
            if (windowWasMinimized || windowWasDeactivated)
            {
                windowWasMinimized = false;
                windowWasDeactivated = false;
                if (activePage == "Профиль")
                    QueueProfileSkinViewerRefresh();
            }
        };
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized)
            {
                windowWasMinimized = true;
                SuspendAmbientEffects();
            }
            else if (IsActive)
            {
                ResumeAmbientEffects();
                ScheduleResponsiveRefresh();
                QueueScrollBarThemeRefresh();
                if (windowWasMinimized)
                {
                    windowWasMinimized = false;
                    QueueProfileSkinViewerRefresh();
                }
            }
        };
        Closed += (_, _) =>
        {
            isClosing = true;
            carouselTimer.Stop();
            foreach (var timer in activeToastTimers.Values) timer.Stop();
            activeToastTimers.Clear();
            responsiveRefreshOperation?.Abort();
            profileSkinViewerRefreshOperation?.Abort();
            profileSkinViewerRefreshOperation = null;
            characterService.StateChanged -= OnCharacterServiceStateChanged;
            settingsService.Changed -= OnLauncherSettingsChanged;
            settingsViewModel.ThemePreviewRequested -= OnSettingsThemePreviewRequested;
            settingsViewModel.NotificationRequested -= ToastMsg;
            _ = pageLifecycleCoordinator.DisposeAsync();
            profileCharacterPreview.Dispose();
            homeCharacterSelector.Dispose();
            profileCharacterSelector.Dispose();
            SuspendAmbientEffects();
        };
        Navigate("Главная");
    }



    private LauncherPageContext CreatePageContext()
    {
        return new LauncherPageContext
        {
            Text = (text, size, bold, color, shadow, lineHeight) =>
                T(text, size, bold, color, shadow, lineHeight),
            Stack = children => S(children),
            Card = (content, padding, hover, idleBorder, hoverBorder, scaleOnHover) =>
                C(content, padding, hover, idleBorder, hoverBorder, scaleOnHover),
            Button = (text, action, compact) => B(text, action, compact),
            Placeholder = (label, height) => Placeholder(label, height),
            TwoColumns = (left, right) => TwoColumns(left, right),
            ArtworkBrush = kind => ArtworkBrush(kind),
            ArtworkCard = (art, category, title, description, action) =>
                CreateArtworkCard(art, category, title, description, action),
            Tabs = (labels, onSelected, displayLabel) => CreateStandardTabGrid(labels, onSelected, displayLabel),
            Brush = value => Brush(value),
            CardBrush = () => card,
            MutedBrush = () => muted,
            AccentBrush = () => accent,
            LineBrush = () => line,
            InteractionColor = () => interactionColor,
            ArtworkViewport = (art, overlay) => { var viewport = CreateArtworkViewport(art, overlay, out var shade); return (viewport, shade); },
            ResponsiveGrid = (wide, compact, narrow) => ResponsiveGrid(wide, compact, narrow),
            ApplySixteenByNine = element => ApplySixteenByNine(element),
            RegisterEditablePanel = element => RegisterEditablePanel(element),
            ScheduleResponsiveRefresh = () => ScheduleResponsiveRefresh(),
            MainViewportHeight = () => MainScrollViewer.ViewportHeight,
            MainContentHeight = () => MainScrollViewer.ActualHeight,
            OpenDetails = (title, body, key) => OpenDetails(title, body, key),
            Notify = message => ToastMsg(message),
            CardBrush = () => card,
            MutedBrush = () => muted,
            AccentBrush = () => accent,
            LineBrush = () => line,
            InteractionColor = () => interactionColor,
            ArtworkViewport = (art, overlay) => { var viewport = CreateArtworkViewport(art, overlay, out var shade); return (viewport, shade); },
            ResponsiveGrid = (wide, compact, narrow) => ResponsiveGrid(wide, compact, narrow),
            ApplySixteenByNine = element => ApplySixteenByNine(element),
            RegisterEditablePanel = element => RegisterEditablePanel(element),
            ScheduleResponsiveRefresh = () => ScheduleResponsiveRefresh(),
            MainViewportHeight = () => MainScrollViewer.ViewportHeight,
            MainContentHeight = () => MainScrollViewer.ActualHeight,
#if DEVELOPER_BUILD
            RefreshPageLayout = RegisterPagePanels
#else
            RefreshPageLayout = () => PanelLayoutRuntime.ApplyPage(PageContent, activePage, homeSlideIndex)
#endif
        };
    }

    private void ActivatePageResources(string page)
    {
        switch (page)
        {
            case "Главная":
                if (IsLoaded && !ambientSuspended && carouselPanel != null)
                    carouselTimer.Start();
                break;
            case "Профиль":
                if (IsLoaded)
                    QueueProfilePreviewPreparation();
                break;
        }
    }

    /// <summary>Release page-owned WPF objects; durable state remains in feature view models.</summary>
    private void ReleasePageResources(string page)
    {
        switch (page)
        {
            case "Главная":
                carouselTimer.Stop();
                carouselTransitioning = false;
                homeDashboard = null; homeHeroPanel = null; homeStatusGrid = null;
                homeNewsGrid = null; homeModesGrid = null;
                carouselTitle = null; carouselSubtitle = null; carouselDescription = null;
                carouselCounter = null; carouselPanel = null; carouselContent = null;
                carouselNextArtwork = null; carouselArtworkImage = null; carouselNextArtworkImage = null;
                break;
            case "Профиль":
                if (profileSkinViewerRefreshOperation?.Status == DispatcherOperationStatus.Pending)
                    profileSkinViewerRefreshOperation.Abort();
                profileSkinViewerRefreshOperation = null;
                profileCharacterPreview.Deactivate();
                break;
            case "Новости":
                break;
        }
    }

    private void OnLauncherSettingsChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(
                DispatcherPriority.DataBind,
                new Action(() => OnLauncherSettingsChanged(sender, e)));
            return;
        }

        var current = settingsService.Current;
        var themeChanged = !string.Equals(selectedTheme, current.Theme, StringComparison.Ordinal);
        selectedTheme = current.Theme;
        selectedLanguage = current.Language;
        selectedRam = current.RamGigabytes;
        notifications = current.NotificationsEnabled;
        if (themeChanged)
            ApplyBackgroundPreset();
    }

    private void OnSettingsThemePreviewRequested(string theme)
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(
                DispatcherPriority.DataBind,
                new Action(() => OnSettingsThemePreviewRequested(theme)));
            return;
        }

        selectedTheme = theme;
        ApplyBackgroundPreset();
    }

    private void QueueScrollBarThemeRefresh()
    {
        if (!IsLoaded || isClosing)
            return;

        Dispatcher.BeginInvoke(
            new Action(RefreshScrollBarTheme),
            DispatcherPriority.Loaded);
    }

    private void QueueProfileSkinViewerRefresh()
    {
        if (!IsLoaded || isClosing ||
            profileSkinViewerRefreshOperation?.Status == DispatcherOperationStatus.Pending)
            return;

        // Recovery is queued only after a real minimize/restore cycle. The
        // replacement control is created after layout has settled.
        profileSkinViewerRefreshOperation = Dispatcher.BeginInvoke(
            DispatcherPriority.Loaded,
            new Action(() =>
            {
                profileSkinViewerRefreshOperation = null;
                RefreshProfileSkinViewer();
            }));
    }

    private void RefreshProfileSkinViewer()
    {
        if (!IsLoaded || isClosing || WindowState == WindowState.Minimized ||
            !profilePageViewModel.IsPreviewActive || !profileCharacterPreview.IsLoaded ||
            !profileCharacterPreview.IsVisible)
            return;

        try
        {
            profileCharacterPreview.Refresh();
            ProfilePreviewDiagnostics.Write("window-restore-completed", "viewer recreated from immutable prepared skin data");
        }
        catch (Exception ex)
        {
            ProfilePreviewDiagnostics.Write("window-restore-failed", ex.ToString());
            ToastMsg("Не удалось восстановить 3D-просмотр. Подробности записаны в журнале.");
        }
    }

    private void RefreshScrollBarTheme()
    {
        if (!IsLoaded || isClosing || WindowState == WindowState.Minimized)
            return;

        var trackBrush = Resources["ThemeScrollTrack"] as Brush;
        var thumbStyle = Resources["ThemeScrollThumbStyle"] as Style
            ?? FindResource("ThemeScrollThumbStyle") as Style;
        if (trackBrush == null || thumbStyle == null)
            return;

        Root.UpdateLayout();
        foreach (var scrollBar in FindVisualChildren<ScrollBar>(Root))
        {
            scrollBar.SetResourceReference(Control.BackgroundProperty, "ThemeScrollTrack");
            scrollBar.ApplyTemplate();
            scrollBar.InvalidateVisual();

            if (scrollBar.Template?.FindName("PART_Track", scrollBar) is not Track track ||
                track.Thumb is not Thumb thumb)
                continue;

            // Recreate the thumb style triggers after activation. WPF can retain a
            // stale hover/drag visual state when a window is minimized mid-interaction.
            thumb.BeginAnimation(Control.BackgroundProperty, null);
            thumb.Style = null;
            thumb.Style = thumbStyle;
            thumb.InvalidateVisual();
        }
    }

    private void SuspendAmbientEffects()
    {
        if (isClosing || ambientSuspended)
            return;

        ambientSuspended = true;
        carouselTimer.Stop();

        AmbientParticles.Children.Clear();
        AmbientParticles.Visibility = Visibility.Collapsed;

        foreach (var glow in new[] { AmbientGlowLeft, AmbientGlowRight, AmbientGlowCenter })
        {
            glow.Visibility = Visibility.Collapsed;
            glow.BeginAnimation(UIElement.OpacityProperty, null);
            if (glow.RenderTransform is TranslateTransform transform)
            {
                transform.BeginAnimation(TranslateTransform.XProperty, null);
                transform.BeginAnimation(TranslateTransform.YProperty, null);
            }
        }
    }

    private void ResumeAmbientEffects()
    {
        if (isClosing || !IsLoaded || WindowState == WindowState.Minimized || !ambientSuspended)
            return;

        ambientSuspended = false;
        AmbientParticles.Visibility = Visibility.Visible;
        AmbientGlowLeft.Visibility = Visibility.Visible;
        AmbientGlowRight.Visibility = Visibility.Visible;
        AmbientGlowCenter.Visibility = Visibility.Visible;

        ApplyBackgroundPreset();
        StartAmbientBackground();

        if (activePage == "Главная" && carouselPanel != null)
            carouselTimer.Start();
    }

    private void ApplyBackgroundPreset()
    {
        string baseStart, baseMiddle, baseEnd, left, right, center, particleColor;
        double leftOpacity, rightOpacity, centerOpacity;

        switch (selectedTheme)
        {
            case "Мифическая":
                (baseStart, baseMiddle, baseEnd, left, right, center, leftOpacity, rightOpacity, centerOpacity, particleColor) =
                    ("#FF080610", "#FF211034", "#FF431B68",
                     "#FFB45CFF", "#FF8B5CF6", "#FFD0A0FF",
                     .42, .34, .24, "#FFE0C4FF");
                break;
            case "Тёмная":
                (baseStart, baseMiddle, baseEnd, left, right, center, leftOpacity, rightOpacity, centerOpacity, particleColor) =
                    ("#FF07080B", "#FF1B1E24", "#FF383D46",
                     "#FF8D96A3", "#FF626B78", "#FFB5BBC4",
                     .30, .24, .16, "#FFE8EDF4");
                break;
            default:
                (baseStart, baseMiddle, baseEnd, left, right, center, leftOpacity, rightOpacity, centerOpacity, particleColor) =
                    ("#FF080609", "#FF310711", "#FF690D20",
                     "#FFFF1738", "#FFE10B2D", "#FF9F0926",
                     .42, .34, .24, "#FFFF344B");
                break;
        }

        Root.Background = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops = new GradientStopCollection
            {
                new GradientStop((Color)ColorConverter.ConvertFromString(baseStart), 0),
                new GradientStop((Color)ColorConverter.ConvertFromString(baseMiddle), .52),
                new GradientStop((Color)ColorConverter.ConvertFromString(baseEnd), 1)
            }
        };

        SetAmbientGlow(AmbientGlowLeft, left, leftOpacity);
        SetAmbientGlow(AmbientGlowRight, right, rightOpacity);
        SetAmbientGlow(AmbientGlowCenter, center, centerOpacity);
        StartAmbientParticles(particleColor);
        ApplyThemeChrome();
    }

    private void ApplyThemeChrome()
    {
        Color color(string value) => (Color)ColorConverter.ConvertFromString(value);
        SolidColorBrush brush(string value) { var b = new SolidColorBrush(color(value)); b.Freeze(); return b; }
        LinearGradientBrush gradient(string first, string middle, string last)
        {
            var b = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(color(first), 0),
                    new GradientStop(color(middle), .5),
                    new GradientStop(color(last), 1)
                }
            };
            b.Freeze();
            return b;
        }
        string top, side, panel, border, logo, accentColor, primary, secondary, nav, active, navBorder;
        string hover, flash, primaryButton, primaryButtonMid, primaryButtonEnd, primaryHover, primaryHoverMid, primaryHoverEnd;
        string buttonBg, buttonBorder, buttonFg, cardBg, baseStart;
        string scrollTrack, scrollThumb, scrollThumbHover, detailsTop, detailsImage, detailsAccent;
        switch (selectedTheme)
        {
            case "Мифическая":
                baseStart="#FF080610"; top="#FF1B1028"; side="#FF130D20"; panel="#FF281638"; border="#FF704394";
                logo="#FF321B49"; accentColor="#FFC084FC"; primary="#FFF7F0FF"; secondary="#FFC9B5DF";
                nav="#FFE2D2F4"; active="#FF40205E"; navBorder="#FF9B5ACB"; hover="#FFD09AFF"; flash="#FFE0C4FF";
                primaryButton="#FF8B3DE0"; primaryButtonMid="#FF6825B5"; primaryButtonEnd="#FF42146F";
                primaryHover="#FFA855F7"; primaryHoverMid="#FF8536D1"; primaryHoverEnd="#FF5B2195";
                buttonBg="#FF301A45"; buttonBorder="#FF704394"; buttonFg="#FFF7F0FF"; cardBg="#FF21132F";
                scrollTrack="#FF160E21"; scrollThumb="#FF68418B"; scrollThumbHover="#FFB16BEA";
                detailsTop="#FF321B48"; detailsImage="#FF1B1028"; detailsAccent="#FFC084FC"; break;
            case "Тёмная":
                baseStart="#FF090B0F"; top="#FF11151B"; side="#FF0D1117"; panel="#FF1A1F27"; border="#FF414A56";
                logo="#FF252C36"; accentColor="#FFDCE2E9"; primary="#FFF0F2F5"; secondary="#FFA6AFBA";
                nav="#FFC2CAD4"; active="#FF303844"; navBorder="#FF75808E"; hover="#FFDCE2E9"; flash="#FFF0F2F5";
                primaryButton="#FFD5D9DF"; primaryButtonMid="#FFBEC5CE"; primaryButtonEnd="#FFA6AFBA";
                primaryHover="#FFE8ECF1"; primaryHoverMid="#FFD5DCE4"; primaryHoverEnd="#FFBEC7D1";
                buttonBg="#FF252B34"; buttonBorder="#FF586372";
                buttonFg="#FFE8ECF1"; cardBg="#FF171C23";
                scrollTrack="#FF0B0F14"; scrollThumb="#FF46515F"; scrollThumbHover="#FF9AA6B5";
                detailsTop="#FF202833"; detailsImage="#FF111820"; detailsAccent="#FFDCE2E9"; break;
            default:
                baseStart="#FF080609"; top="#FF260711"; side="#FF1D0710"; panel="#FF2A0B17"; border="#FF762039";
                logo="#FF3B0A19"; accentColor="#FFFF2948"; primary="#FFFFF1F3"; secondary="#FFD29AA5";
                nav="#FFE0C8CE"; active="#FF42101F"; navBorder="#FFB52A45"; hover="#FFFF2948"; flash="#FFFF2948";
                primaryButton="#FFAA2639"; primaryButtonMid="#FF7E1727"; primaryButtonEnd="#FF4A101D";
                primaryHover="#FFC52E48"; primaryHoverMid="#FF982039"; primaryHoverEnd="#FF5B1425";
                buttonBg="#FF32101D"; buttonBorder="#FF762039";
                buttonFg="#FFFFEDEF"; cardBg="#FF211019";
                scrollTrack="#FF160A10"; scrollThumb="#FF762039"; scrollThumbHover="#FFE33D58";
                detailsTop="#FF35101F"; detailsImage="#FF1D0B13"; detailsAccent="#FFFF536B"; break;
        }
        interactionColor=color(hover); card=brush(cardBg); muted=brush(secondary); accent=brush(accentColor); line=brush(border);
        homeCharacterSelector.ApplyTheme(card, muted, accent, line);
        profileCharacterSelector.ApplyTheme(card, muted, accent, line);
        Resources["ThemeScrollTrack"]=brush(scrollTrack);
        Resources["ThemeScrollThumb"]=brush(scrollThumb);
        Resources["ThemeScrollThumbHover"]=brush(scrollThumbHover);
        Resources["ThemeScrollThumbBorder"]=brush(border);
        Resources["ThemeDetailsBackground"]=gradient(detailsTop, panel, cardBg);
        Resources["ThemeDetailsBorder"]=brush(border);
        Resources["ThemeDetailsAccent"]=brush(detailsAccent);
        Resources["ThemeDetailsImageBackground"]=brush(detailsImage);
        Resources["ThemeSecondaryText"]=brush(secondary);
        Resources["ThemeButtonForeground"]=brush(buttonFg); Resources["ThemeButtonBackground"]=brush(buttonBg);
        Resources["ThemeButtonBorder"]=brush(buttonBorder); Resources["ThemeInteractionGlow"]=color(hover);
        Resources["ThemeHoverBorder"]=brush(hover); Resources["ThemeFlashColor"]=brush(flash);
        Resources["ThemePrimaryButtonBackground"]=gradient(primaryButton, primaryButtonMid, primaryButtonEnd);
        Resources["ThemePrimaryButtonHoverBackground"]=gradient(primaryHover, primaryHoverMid, primaryHoverEnd);
        Resources["ThemePrimaryButtonBorder"]=brush(hover); Resources["ThemePrimaryButtonForeground"]=brush(selectedTheme=="Кровавая" || selectedTheme=="Мифическая" ? "#FFFFF1F3" : "#FF252B33");
        Resources["ThemeNavForeground"]=brush(nav); Resources["ThemeNavActiveBackground"]=brush(active);
        Resources["ThemeNavActiveBorder"]=brush(navBorder); Resources["ThemePrimaryText"]=brush(primary);
        WindowSurface.Background=brush(baseStart);
        TopBarBorder.Background=brush(top); TopBarBorder.BorderBrush=brush(border);
        SidebarBorder.Background=brush(side); SidebarBorder.BorderBrush=brush(border);
        SidebarLogoPanel.Background=brush(logo); SidebarLogoPanel.BorderBrush=brush(border);
        SidebarLogoMark.Foreground=brush(accentColor); SidebarAccountCard.Background=brush(panel);
        SidebarAccountCard.BorderBrush=brush(border); SidebarAccountIcon.Background=brush(logo);
        SidebarAccountMark.Foreground=brush(accentColor); SidebarAccountName.Foreground=brush(primary);
        SidebarAccountSubtitle.Foreground=brush(secondary); TopBarMark.Foreground=brush(accentColor);
        TopBarBrand.Foreground=brush(primary); TopBarSubtitle.Foreground=brush(secondary);
        SidebarSeparator.Background=brush(border); SidebarSectionLabel.Foreground=brush(secondary);
        DetailsPane.Background=(Brush)Resources["ThemeDetailsBackground"]; DetailsPane.BorderBrush=brush(border);
        DetailEyebrow.Foreground=brush(detailsAccent); DetailTitle.Foreground=brush(primary); DetailBody.Foreground=brush(secondary);
        DetailCloseButton.Background=brush(buttonBg); DetailCloseButton.BorderBrush=brush(buttonBorder); DetailCloseButton.Foreground=brush(buttonFg);
        DetailImagePlaceholder.Background=brush(detailsImage); DetailImagePlaceholder.BorderBrush=brush(border);
        DetailImageText.Foreground=brush(detailsAccent);
        foreach(var button in new[]{BellButton,MinimizeButton,MaximizeButton,CloseButton})
        { button.Background=brush(buttonBg); button.BorderBrush=brush(buttonBorder); button.Foreground=brush(buttonFg); }
        foreach(var button in new[]{HomeNavButton,ProfileNavButton,ShopNavButton,NewsNavButton,SettingsNavButton,AboutNavButton})
        { button.Foreground=brush(nav); button.Background=Brushes.Transparent; button.BorderBrush=Brushes.Transparent;
          if(button.Uid=="Active"){button.Background=brush(active);button.BorderBrush=brush(navBorder);button.Foreground=brush(primary);} }
        ApplyPageTheme();
        ApplyToastTheme();
        QueueScrollBarThemeRefresh();
    }

    private void ApplyPageTheme()
    {
        foreach(var border in FindVisualChildren<Border>(PageContent))
        {
            if(IsInsideKeepArtwork(border) || IsInsideButton(border)) continue;
            if(border.Background is SolidColorBrush || border.Background==null) border.Background=card;
            if(border.BorderBrush is SolidColorBrush || border.BorderBrush==null) border.BorderBrush=line;
        }
        foreach(var text in FindVisualChildren<TextBlock>(PageContent))
        {
            if(text.Foreground is not SolidColorBrush current) continue;
            var c=current.Color;
            // Re-map only semantic red accents outside protected artwork.
            if(!IsInsideKeepArtwork(text) && c.R>190 && c.G<125 && c.B<145)
                text.Foreground=accent;
        }
    }

    private static bool IsInsideKeepArtwork(DependencyObject element)
    {
        DependencyObject? current=element;
        while(current!=null)
        {
            if(current is FrameworkElement framework && framework.Tag as string is "KeepArtwork" or "ThemeManaged")
                return true;
            current=VisualTreeHelper.GetParent(current);
        }
        return false;
    }


    private static System.Collections.Generic.IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T:DependencyObject
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
        {
            var child=VisualTreeHelper.GetChild(root,i);
            if(child is T item) yield return item;
            foreach(var nested in FindVisualChildren<T>(child)) yield return nested;
        }
    }

    private void SetAmbientGlow(Ellipse glow, string color, double opacity)
    {
        var inner = (Color)ColorConverter.ConvertFromString(color);
        var middle = Color.FromArgb(105, inner.R, inner.G, inner.B);
        var transparent = Color.FromArgb(0, inner.R, inner.G, inner.B);
        glow.Fill = new RadialGradientBrush
        {
            GradientOrigin = new Point(.5, .5),
            Center = new Point(.5, .5),
            RadiusX = .5,
            RadiusY = .5,
            GradientStops = new GradientStopCollection
            {
                new GradientStop(inner, 0),
                new GradientStop(middle, .44),
                new GradientStop(transparent, 1)
            }
        };
        // Keep the glow visibly alive: slowly breathe around the preset opacity.
        // Clear the previous clock first so changing themes/variants takes effect immediately.
        glow.BeginAnimation(UIElement.OpacityProperty, null);
        glow.Opacity = opacity;
        var breathing = new DoubleAnimation(opacity * .72, opacity * 1.34,
            TimeSpan.FromSeconds(4.5 + (glow == AmbientGlowRight ? 1.2 : glow == AmbientGlowCenter ? 2.0 : 0)))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        glow.BeginAnimation(UIElement.OpacityProperty, breathing, HandoffBehavior.SnapshotAndReplace);
    }

    private void StartAmbientBackground()
    {
        // Slow, broad movement makes the background animation perceptible without
        // competing with cards or text.
        AnimateAmbientGlow(AmbientGlowLeft, -95, 62, 9.5);
        AnimateAmbientGlow(AmbientGlowRight, 88, -76, 11);
        AnimateAmbientGlow(AmbientGlowCenter, 64, 48, 12.5);
    }

    private void StartAmbientParticles(string particleColor)
    {
        AmbientParticles.Children.Clear();
        AmbientParticles.Opacity = 1;

        var color = (Color)ColorConverter.ConvertFromString(particleColor);
        const int particleCount = 12;
        for (var i = 0; i < particleCount; i++)
        {
            var width = 1.8 + (i % 4) * .65;
            var height = 4.5 + (i % 5) * 1.15;
            var x = 35 + ((i * 197 + 83) % 1580);
            var startY = 945 + ((i * 73) % 170);
            var riseDistance = 850 + ((i * 47) % 330);
            var seconds = 7.5 + (i % 8) * .82;

            var particle = new Ellipse
            {
                Width = width,
                Height = height,
                Fill = new SolidColorBrush(color),
                Opacity = 0,
                IsHitTestVisible = false,
                RenderTransform = new TranslateTransform()
            };

            Canvas.SetLeft(particle, x);
            Canvas.SetTop(particle, startY);
            AmbientParticles.Children.Add(particle);

            var drift = (TranslateTransform)particle.RenderTransform;
            var rise = new DoubleAnimation(0, -riseDistance, TimeSpan.FromSeconds(seconds))
            {
                RepeatBehavior = RepeatBehavior.Forever,
                BeginTime = TimeSpan.FromMilliseconds((i * 430) % 5200),
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            var flicker = new DoubleAnimationUsingKeyFrames
            {
                RepeatBehavior = RepeatBehavior.Forever,
                BeginTime = TimeSpan.FromMilliseconds((i * 390) % 4700)
            };
            flicker.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0)));
            flicker.KeyFrames.Add(new EasingDoubleKeyFrame(.78, KeyTime.FromPercent(.14),
                new SineEase { EasingMode = EasingMode.EaseOut }));
            flicker.KeyFrames.Add(new EasingDoubleKeyFrame(.42, KeyTime.FromPercent(.62),
                new SineEase { EasingMode = EasingMode.EaseInOut }));
            flicker.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)));

            drift.BeginAnimation(TranslateTransform.YProperty, rise);
            particle.BeginAnimation(UIElement.OpacityProperty, flicker);
        }
    }

    private static void AnimateAmbientGlow(Ellipse glow, double travelX, double travelY, double seconds)
    {
        if (glow.RenderTransform is not TranslateTransform transform)
        {
            transform = new TranslateTransform();
            glow.RenderTransform = transform;
        }

        var easing = new SineEase { EasingMode = EasingMode.EaseInOut };
        var x = new DoubleAnimation(0, travelX, TimeSpan.FromSeconds(seconds))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = easing
        };
        var y = new DoubleAnimation(0, travelY, TimeSpan.FromSeconds(seconds * 1.17))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = easing
        };

        transform.BeginAnimation(TranslateTransform.XProperty, x, HandoffBehavior.SnapshotAndReplace);
        transform.BeginAnimation(TranslateTransform.YProperty, y, HandoffBehavior.SnapshotAndReplace);
    }

    // Images and preview placeholders move a few pixels opposite the cursor for a restrained parallax effect.

    // Shared two-column layout. At compact widths, columns become stacked rows.

    // Shared responsive grid for products, news, statistics and category tabs.





    // HOME — responsive dashboard: each section receives a deliberate share of the viewport.




    // PROFILE — character stage on left, stats and security on right.

    // SHOP — hero and tabs remain visible; content + account column update by category.

    // NEWS — wide seasonal feature, category tabs and two-column article grid.

    // SETTINGS — two-column card layout similar to the supplied screen.

    // ABOUT — project header, server/history cards, report banner, community and features.





private static readonly Dictionary<string, ImageBrush> PhotoBrushCache = new(StringComparer.OrdinalIgnoreCase);

private static Brush ArtworkBrush(string kind)
    {
        var fileName = kind switch
        {
            "home-winter" => "home-banner-02.webp",
            "home-laboratory" or "laboratory" => "home-banner-03.webp",
            "genetics" => "news-genetics.webp",
            "winter" => "news-winter.webp",
            "battle" => "news-battle-royale.webp",
            _ => "home-banner-01.webp"
        };
        return PhotoBrush(fileName);
    }

private static ImageBrush PhotoBrush(string fileName)
    {
        if (PhotoBrushCache.TryGetValue(fileName, out var cached))
            return cached;

        var resourceUri = new Uri($"pack://application:,,,/Assets/Photos/{fileName}", UriKind.Absolute);
        var resource = Application.GetResourceStream(resourceUri)
            ?? throw new InvalidOperationException($"Не найдено изображение: {fileName}");

        using var resourceStream = resource.Stream;
        using var image = SkiaSharp.SKBitmap.Decode(resourceStream)
            ?? throw new InvalidDataException($"Не удалось декодировать изображение: {fileName}");
        using var skImage = SkiaSharp.SKImage.FromBitmap(image);
        using var encoded = skImage.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidDataException($"Не удалось преобразовать изображение: {fileName}");
        using var pngStream = new MemoryStream(encoded.ToArray(), writable: false);
        var bitmap = new System.Windows.Media.Imaging.BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
        bitmap.StreamSource = pngStream;
        bitmap.EndInit();
        bitmap.Freeze();

        var brush = new ImageBrush(bitmap)
        {
            // Fill the entire card/banner surface at the largest possible scale.
            // A small edge crop is intentional; never leave letterboxed empty bands.
            Stretch = Stretch.UniformToFill,
            TileMode = TileMode.None,
            AlignmentX = AlignmentX.Center,
            AlignmentY = AlignmentY.Center
        };
        brush.Freeze();
        PhotoBrushCache[fileName] = brush;
        return brush;
    }

    private Grid CreateArtworkViewport(string art, UIElement overlay, out Border imageShade, double radius = 12)
    {
        // Every photo-backed card uses the same cover behavior. The viewport owns
        // the final bounds; the image always covers those bounds and excess is cropped.
        var image = new Image
        {
            Source = (ArtworkBrush(art) as ImageBrush)?.ImageSource
                ?? throw new InvalidOperationException($"Не удалось получить источник изображения: {art}"),
            Stretch = Stretch.UniformToFill,
            StretchDirection = StretchDirection.Both,
            SnapsToDevicePixels = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            RenderTransformOrigin = new Point(.5, .5),
            Tag = "ResponsiveArtwork",
            RenderTransform = new ScaleTransform(
                ResponsiveMetrics.ArtworkScale,
                ResponsiveMetrics.ArtworkScale)
        };

        var parallaxLayer = new Grid
        {
            Tag = "ParallaxVisual",
            ClipToBounds = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            RenderTransform = new TranslateTransform()
        };
        parallaxLayer.Children.Add(image);

        // The outer card scale already transforms the complete visual tree,
        // including this artwork. A second 0.98 scale here compounded the
        // shrink and consumed the parallax edge-coverage margin.
        imageShade = new Border
        {
            Background = Brushes.Black,
            Opacity = 0.14,
            IsHitTestVisible = false
        };

        var viewport = new Grid
        {
            ClipToBounds = true,
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        viewport.Children.Add(parallaxLayer);
        viewport.Children.Add(imageShade);
        viewport.Children.Add(overlay);

        var roundedClip = new RectangleGeometry { RadiusX = radius, RadiusY = radius };
        void UpdateRoundedClip()
        {
            var width = viewport.ActualWidth;
            var height = viewport.ActualHeight;
            if (width > 0 && height > 0)
                roundedClip.Rect = new Rect(0, 0, width, height);
        }

        viewport.Clip = roundedClip;
        viewport.SizeChanged += (_, _) => UpdateRoundedClip();
        viewport.Loaded += (_, _) => UpdateRoundedClip();
        return viewport;
    }

    private Border CreateArtworkCard(string art, string category, string title, string description, Action action)
    {
        const double radius = 12;

        var copy = S();
        TextBlock? categoryText = null;
        if (!string.IsNullOrWhiteSpace(category))
        {
            categoryText = T(category, 9, true, "#FFE32636", shadow: true, lineHeightMultiplier: 1.15);
            copy.Children.Add(categoryText);
        }
        var titleText = T(title, 15, true, shadow: true, lineHeightMultiplier: 1.18);
        var descriptionText = T(description, 10, false, "#FFF1E9ED", shadow: true, lineHeightMultiplier: 1.2);
        copy.Children.Add(titleText);
        copy.Children.Add(descriptionText);
        copy.Children.Add(B("Подробнее  →", (s,e) => action(), compact: true));
        copy.Margin = new Thickness(20, 16, 16, 14);
        copy.VerticalAlignment = VerticalAlignment.Top;
        copy.HorizontalAlignment = HorizontalAlignment.Left;
        copy.MaxWidth = 330;

        var artworkViewport = CreateArtworkViewport(art, copy, out var imageShade, radius);

        var brightnessIn = new DoubleAnimation(0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        var brightnessOut = new DoubleAnimation(0.14, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };

        // Keep the outer border un-clipped so its hover glow remains visible.
        var border = C(artworkViewport, new Thickness(0), hover: true, scaleOnHover: true);
        border.Padding = new Thickness(0);
        border.Background = Brushes.Transparent;
        border.CornerRadius = new CornerRadius(radius);
        border.ClipToBounds = false;
        border.BorderThickness = new Thickness(1);
        border.BorderBrush = line;
        border.MouseEnter += (_, _) => imageShade.BeginAnimation(UIElement.OpacityProperty, brightnessIn);
        border.MouseLeave += (_, _) => imageShade.BeginAnimation(UIElement.OpacityProperty, brightnessOut);
        return border;
    }

private static void ApplySixteenByNine(FrameworkElement element)
    {
        void UpdateHeight(double width)
        {
            if (width > 0 && !double.IsNaN(width) && !double.IsInfinity(width))
                element.Height = width * 9.0 / 16.0;
        }

        element.SizeChanged += (_, e) => UpdateHeight(e.NewSize.Width);
        element.Loaded += (_, _) => UpdateHeight(element.ActualWidth);
    }

private static Brush Brush(string value) => (Brush)new BrushConverter().ConvertFromString(value)!;

private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (isAdjustingAspectRatio || WindowState != WindowState.Normal || ActualWidth <= 0 || ActualHeight <= 0)
            return;

        const double designAspectRatio = 1672.0 / 941.0;
        var widthDelta = Math.Abs(e.NewSize.Width - e.PreviousSize.Width);
        var heightDelta = Math.Abs(e.NewSize.Height - e.PreviousSize.Height);
        isAdjustingAspectRatio = true;
        try
        {
            if (widthDelta >= heightDelta)
                Height = Math.Max(MinHeight, Width / designAspectRatio);
            else
                Width = Math.Max(MinWidth, Height * designAspectRatio);
        }
        finally
        {
            isAdjustingAspectRatio = false;
        }
    }

private void TitleBar_MouseLeftButtonDown(object s, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) ToggleMaximize();
        else if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

private void Minimize_Click(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;

private void Maximize_Click(object s, RoutedEventArgs e) => ToggleMaximize();

private void ToggleMaximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

private void Close_Click(object s, RoutedEventArgs e) => Close();

private void Navigate_Click(object s, RoutedEventArgs e)
    {
        if (s is Button b && b.Tag is string page) Navigate(page);
    }

private async void Navigate(string page)
    {
        // Reject unknown routes before touching the current visual tree.
        if (!featurePages.TryGetValue(page, out var registration))
            return;

        try
        {
            if (!await pageLifecycleCoordinator.NavigateAsync(registration.ViewModel))
                return;
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {
            ToastMsg("Не удалось переключить страницу: " + ex.Message);
            return;
        }

#if DEVELOPER_BUILD
        CloseEditor(false);
        if (detailsEditablePanel?.EditButton?.Parent is Panel detailsEditHost)
            detailsEditHost.Children.Remove(detailsEditablePanel.EditButton);
        detailsEditablePanel = null;
        editablePanels.Clear();
        nextPanelIndex = 0;
#endif
        // Every navigation rebuilds PageContent, even when the destination is
        // not Home or Profile. Release selector control references before the
        // old visual tree is detached, so the next page cannot reuse stale WPF
        // controls that are no longer connected to its layout.
        ReleaseProfileCharacterControls();
        ReleasePageResources(activePage);

        var profileNavigationTimer = page == "Профиль"
            ? System.Diagnostics.Stopwatch.StartNew()
            : null;
        carouselTimer.Stop();

        activePage = page;
        // Keep a deliberate gutter between the sidebar and every page,
        // including the shop, without reintroducing a clipping footer row.
        MainContentFrame.Margin = new Thickness(12, 10, 12, 10);
        // The shop owns its product-list scrolling; the season pass and account panel stay fixed.
        MainScrollViewer.VerticalScrollBarVisibility = page == "Магазин"
            ? ScrollBarVisibility.Disabled
            : ScrollBarVisibility.Auto;
        MainScrollViewer.ScrollToVerticalOffset(0);
        UpdateNavigationState();
        PageContent.Children.Clear();
        CloseDetails();
        registration.Render();
        ActivatePageResources(page);
#if DEVELOPER_BUILD
        RegisterPagePanels();
#else
        PanelLayoutRuntime.ApplyPage(PageContent, activePage, homeSlideIndex);
#endif
        ApplyPageTheme();
        ScheduleResponsiveRefresh();
        if (profileNavigationTimer is not null)
        {
            profileNavigationTimer.Stop();
            ProfilePreviewDiagnostics.Write(
                "profile-page-built",
                $"buildMs={profileNavigationTimer.ElapsedMilliseconds}; previewControlLoaded={profileCharacterPreview.IsLoaded}; viewerAttached={profileCharacterPreview.HasViewer}");
        }
    }

    private static bool IsThemeAccent(string value) => value.Equals("#FFE32636",StringComparison.OrdinalIgnoreCase) || value.Equals("#FFE33D48",StringComparison.OrdinalIgnoreCase) || value.Equals("#FFE05A64",StringComparison.OrdinalIgnoreCase) || value.Equals("#FFFF7580",StringComparison.OrdinalIgnoreCase);
    private static bool IsThemeMuted(string value) => value.Equals("#FFB8ADB5",StringComparison.OrdinalIgnoreCase);

private TextBlock T(string text, double size = 13, bool bold = false, string color = "#FFF3EEF0", bool shadow = false, double lineHeightMultiplier = 1.4)
        => new()
        {
            Text = text,
            FontSize = size,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            Foreground = IsThemeAccent(color) ? accent : IsThemeMuted(color) ? muted : Brush(color),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = size * lineHeightMultiplier,
            Effect = shadow ? new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Colors.Black,
                Direction = 270,
                ShadowDepth = 2,
                BlurRadius = 4,
                Opacity = 0.9
            } : null
        };

private StackPanel S(params UIElement[] children)
    {
        // Preserve the approved full-screen page composition inside the fixed design canvas.
        var panel = new AdaptiveStackPanel();
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

private Border C(UIElement content, Thickness? padding = null, bool hover = true, Brush? idleBorder = null, Brush? hoverBorder = null, bool scaleOnHover = true)
    {
        PanelLayoutRuntime.MaterializeBackgroundImages(content);
        var hoverEnabled = hover && !disableCardHover;
        var border = new Border
        {
            Background = card,
            BorderBrush = idleBorder ?? line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Tag = "EditablePanel",
            Padding = padding ?? new Thickness(12),
            Margin = new Thickness(0, 0, 10, 10),
            Child = content,
            Cursor = Cursors.Arrow,
            RenderTransformOrigin = new Point(.5, .5),
            RenderTransform = hoverEnabled && scaleOnHover ? new ScaleTransform(.98, .98) : Transform.Identity
        };

        var parallaxTargets = hoverEnabled ? FindParallaxTargets(content).ToArray() : Array.Empty<FrameworkElement>();
        InteractionEffects.AttachCardHover(border, idleBorder ?? line, hoverBorder ?? accent, hoverEnabled, parallaxTargets, scaleOnHover, interactionColor);
        return border;
    }

private static System.Collections.Generic.IEnumerable<FrameworkElement> FindParallaxTargets(DependencyObject root)
    {
        if (root is FrameworkElement element && element.Tag as string == "ParallaxVisual")
        {
            if (element.RenderTransform is not TranslateTransform)
                element.RenderTransform = new TranslateTransform();
            yield return element;
        }
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
            foreach (var child in FindParallaxTargets(VisualTreeHelper.GetChild(root, i)))
                yield return child;
    }

private Button B(string text, RoutedEventHandler? action = null, bool compact = false)
    {
        var b = new Button
        {
            Style = (Style)FindResource("SecondaryButtonStyle"),
            Content = text,
            MinHeight = compact ? 28 : 30,
            MinWidth = 0,
            MaxWidth = 420,
            Padding = compact ? new Thickness(10, 5, 10, 5) : new Thickness(11, 6, 11, 6),
            Margin = compact ? new Thickness(0, 7, 7, 0) : new Thickness(0, 6, 7, 0),
            FontSize = compact ? 10 : 11,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand
        };
        InteractionEffects.AttachScaleHover(b);
        b.Click += action ?? ComingSoon_Click;
        return b;
    }

    private void UpdateNavigationState()
    {
        void SetState(Button button, string page)
            => button.Uid = string.Equals(activePage, page, StringComparison.Ordinal) ? "Active" : string.Empty;

        SetState(HomeNavButton, "Главная");
        SetState(ProfileNavButton, "Профиль");
        SetState(ShopNavButton, "Магазин");
        SetState(NewsNavButton, "Новости");
        SetState(SettingsNavButton, "Настройки");
        SetState(AboutNavButton, "О проекте");
        ApplyThemeChrome();
    }

private Border Placeholder(string label, double height = 110)
    {
        var text = T(label, 10, true, "#FFB85A63");
        text.HorizontalAlignment = HorizontalAlignment.Center;
        text.VerticalAlignment = VerticalAlignment.Center;
        return new Border { MinHeight = height, Background = Brush("#FF2A141D"), BorderBrush = Brush("#FF51232D"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = text, Tag = "ParallaxVisual",
            RenderTransform = new TranslateTransform() };
    }

private void ToastMsg(string message)
    {
        if (isClosing || string.IsNullOrWhiteSpace(message) || ToastHost == null)
            return;

        var previousSlots = CaptureToastSlots();

        var eyebrow = T("УВЕДОМЛЕНИЕ", 8, true, "#FFE05A64");
        eyebrow.Tag = "ToastAccentText";
        eyebrow.Foreground = accent;
        eyebrow.TextWrapping = TextWrapping.NoWrap;
        var body = T(message.Trim(), 11, true, "#FFF5EFF1");
        body.MaxWidth = 315;
        body.Margin = new Thickness(0, 3, 0, 0);

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(eyebrow);
        textStack.Children.Add(body);

        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(11) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.Children.Add(new Border
        {
            Background = accent,
            Tag = "ToastAccent",
            CornerRadius = new CornerRadius(2),
            Margin = new Thickness(0, 2, 0, 2)
        });
        var icon = T("!", 15, true, "#FFE05A64");
        icon.Tag = "ToastAccentText";
        icon.Foreground = accent;
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(icon, 1);
        content.Children.Add(icon);
        Grid.SetColumn(textStack, 2);
        content.Children.Add(textStack);

        var toast = new Border
        {
            Background = card,
            BorderBrush = accent,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(12, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8),
            HorizontalAlignment = HorizontalAlignment.Left,
            MaxWidth = 370,
            MinWidth = 260,
            Child = content,
            Opacity = 0,
            RenderTransform = new TranslateTransform(0, 28),
            SnapsToDevicePixels = true,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Color.FromRgb(235, 35, 65),
                BlurRadius = 16,
                ShadowDepth = 2,
                Direction = 270,
                Opacity = 0.22
            }
        };

        ToastHost.Children.Add(toast);

        var enterEase = new CubicEase { EasingMode = EasingMode.EaseOut };
        toast.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240)) { EasingFunction = enterEase });
        ((TranslateTransform)toast.RenderTransform).BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(28, 0, TimeSpan.FromMilliseconds(300)) { EasingFunction = enterEase });

        ToastHost.Dispatcher.BeginInvoke(
            new Action(() => AnimateToastReflow(previousSlots)),
            DispatcherPriority.Loaded);

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.6) };
        timer.Tick += (_, _) => DismissToast(toast);
        activeToastTimers[toast] = timer;
        timer.Start();

        while (ToastHost.Children.OfType<Border>().Count(card => !closingToastCards.Contains(card)) > MaxVisibleToasts)
        {
            var oldest = ToastHost.Children.OfType<Border>()
                .FirstOrDefault(card => !closingToastCards.Contains(card) && !ReferenceEquals(card, toast));
            if (oldest == null)
                break;
            DismissToast(oldest);
        }
    }

    private Dictionary<Border, double> CaptureToastSlots()
    {
        var positions = new Dictionary<Border, double>();
        foreach (var toast in ToastHost.Children.OfType<Border>())
            positions[toast] = toast.TranslatePoint(new Point(0, 0), WindowSurface).Y;
        return positions;
    }

    private void AnimateToastReflow(Dictionary<Border, double> previousSlots)
    {
        if (isClosing || ToastHost == null)
            return;

        foreach (var pair in previousSlots)
        {
            var toast = pair.Key;
            if (!ToastHost.Children.Contains(toast))
                continue;

            var hostTop = ToastHost.TranslatePoint(new Point(0, 0), WindowSurface).Y;
            var currentTop = hostTop + LayoutInformation.GetLayoutSlot(toast).Top;
            var offset = pair.Value - currentTop;
            if (Math.Abs(offset) < 0.5)
                continue;

            var transform = toast.RenderTransform as TranslateTransform;
            if (transform == null)
            {
                transform = new TranslateTransform();
                toast.RenderTransform = transform;
            }

            transform.BeginAnimation(TranslateTransform.YProperty, null);
            transform.Y = offset;
            transform.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(offset, 0, TimeSpan.FromMilliseconds(260))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
        }
    }

    private void DismissToast(Border toast)
    {
        if (!ToastHost.Children.Contains(toast) || !closingToastCards.Add(toast))
            return;

        if (activeToastTimers.TryGetValue(toast, out var timer))
        {
            timer.Stop();
            activeToastTimers.Remove(toast);
        }

        var previousSlots = CaptureToastSlots();
        previousSlots.Remove(toast);
        toast.IsHitTestVisible = false;

        var transform = toast.RenderTransform as TranslateTransform;
        if (transform == null)
        {
            transform = new TranslateTransform();
            toast.RenderTransform = transform;
        }

        var duration = TimeSpan.FromMilliseconds(260);
        transform.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(transform.X, -Math.Max(ToastHost.ActualWidth, toast.ActualWidth) - 24, duration)
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            });

        var fade = new DoubleAnimation(toast.Opacity, 0, duration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        fade.Completed += (_, _) =>
        {
            if (isClosing || !ToastHost.Children.Contains(toast))
                return;

            ToastHost.Children.Remove(toast);
            closingToastCards.Remove(toast);
            ToastHost.Dispatcher.BeginInvoke(
                new Action(() => AnimateToastReflow(previousSlots)),
                DispatcherPriority.Loaded);
        };
        toast.BeginAnimation(OpacityProperty, fade);
    }

    private void ApplyToastTheme()
    {
        if (ToastHost == null)
            return;

        foreach (var toast in ToastHost.Children.OfType<Border>())
        {
            toast.Background = card;
            toast.BorderBrush = accent;

            foreach (var marker in FindVisualChildren<Border>(toast)
                .Where(element => element.Tag as string == "ToastAccent"))
                marker.Background = accent;

            foreach (var text in FindVisualChildren<TextBlock>(toast)
                .Where(element => element.Tag as string == "ToastAccentText"))
                text.Foreground = accent;
        }
    }

private void ComingSoon_Click(object s, RoutedEventArgs e) => ToastMsg("Функция будет подключена на следующем этапе");

private const double DefaultDetailsColumnExpandedWidth = 312;

private void OpenDetails(string title, string body, string? itemKey = null)
    {
#if DEVELOPER_BUILD
        if (editing?.IsDetails == true)
            CloseEditor(false);
#endif
        detailsItemKey = string.IsNullOrWhiteSpace(itemKey) ? title : itemKey;
        DetailTitle.Text = title;
        DetailBody.Text = body;

        var wasVisible = DetailsPane.Visibility == Visibility.Visible;
        if (detailsOpen && !detailsClosing && wasVisible)
        {
#if DEVELOPER_BUILD
            RegisterDetailsPanel();
#else
            PanelLayoutRuntime.ApplyDetails(DetailsPane, activePage, detailsItemKey);
            detailsColumnExpandedWidth = double.IsNaN(DetailsPane.Width)
                ? DefaultDetailsColumnExpandedWidth
                : DetailsPane.Width + DetailsPane.Margin.Left;
            DetailsColumn.Width = new GridLength(detailsColumnExpandedWidth, GridUnitType.Pixel);
#endif
            return;
        }

        var transition = ++detailsTransitionVersion;
        var paneTransform = DetailsPane.RenderTransform as TranslateTransform;
        if (paneTransform == null)
        {
            paneTransform = new TranslateTransform(28, 0);
            DetailsPane.RenderTransform = paneTransform;
        }

        var startX = wasVisible ? paneTransform.X : 28;
        var startOpacity = wasVisible ? DetailsPane.Opacity : 0;
        var startWidth = wasVisible ? DetailsColumn.ActualWidth : 0;

        paneTransform.BeginAnimation(TranslateTransform.XProperty, null);
        DetailsPane.BeginAnimation(OpacityProperty, null);
        DetailsColumn.BeginAnimation(ColumnDefinition.WidthProperty, null);
        paneTransform.X = startX;
        DetailsPane.Opacity = startOpacity;
        DetailsColumn.Width = new GridLength(startWidth, GridUnitType.Pixel);

        DetailsPane.Visibility = Visibility.Visible;
        DetailsPane.IsHitTestVisible = true;
        detailsOpen = true;
        detailsClosing = false;
#if DEVELOPER_BUILD
        detailsOpening = true;
        RegisterDetailsPanel();
#else
        PanelLayoutRuntime.ApplyDetails(DetailsPane, activePage, detailsItemKey);
        detailsColumnExpandedWidth = double.IsNaN(DetailsPane.Width)
            ? DefaultDetailsColumnExpandedWidth
            : DetailsPane.Width + DetailsPane.Margin.Left;
#endif
#if DEVELOPER_BUILD
        detailsOpening = false;
#endif

        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        var expandColumn = new GridLengthAnimation
        {
            From = new GridLength(startWidth, GridUnitType.Pixel),
            To = new GridLength(detailsColumnExpandedWidth, GridUnitType.Pixel),
            Duration = TimeSpan.FromMilliseconds(270),
            EasingFunction = easing
        };
        expandColumn.Completed += (_, _) =>
        {
            if (transition != detailsTransitionVersion || !detailsOpen)
                return;

            DetailsColumn.BeginAnimation(ColumnDefinition.WidthProperty, null);
            DetailsColumn.Width = new GridLength(detailsColumnExpandedWidth, GridUnitType.Pixel);
        };

        DetailsColumn.BeginAnimation(ColumnDefinition.WidthProperty, expandColumn);
        paneTransform.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(startX, 0, TimeSpan.FromMilliseconds(250)) { EasingFunction = easing });
        DetailsPane.BeginAnimation(OpacityProperty,
            new DoubleAnimation(startOpacity, 1, TimeSpan.FromMilliseconds(210)));
    }

private void CloseDetails_Click(object s, RoutedEventArgs e) => CloseDetails();

private void CloseDetails()
    {
#if DEVELOPER_BUILD
        if (editing?.IsDetails == true)
            CloseEditor(false);
#endif
        if (DetailsPane.Visibility != Visibility.Visible || detailsClosing)
            return;

        var transition = ++detailsTransitionVersion;
        detailsOpen = false;
        detailsClosing = true;

        var paneTransform = DetailsPane.RenderTransform as TranslateTransform;
        if (paneTransform == null)
        {
            paneTransform = new TranslateTransform();
            DetailsPane.RenderTransform = paneTransform;
        }

        // Reverse from the current animated width/position without a jump.
        var startX = paneTransform.X;
        var startOpacity = DetailsPane.Opacity;
        var startWidth = DetailsColumn.ActualWidth;
        paneTransform.BeginAnimation(TranslateTransform.XProperty, null);
        DetailsPane.BeginAnimation(OpacityProperty, null);
        DetailsColumn.BeginAnimation(ColumnDefinition.WidthProperty, null);
        paneTransform.X = startX;
        DetailsPane.Opacity = startOpacity;
        DetailsColumn.Width = new GridLength(startWidth, GridUnitType.Pixel);

        var easing = new CubicEase { EasingMode = EasingMode.EaseInOut };
        var collapseColumn = new GridLengthAnimation
        {
            From = new GridLength(startWidth, GridUnitType.Pixel),
            To = new GridLength(0, GridUnitType.Pixel),
            Duration = TimeSpan.FromMilliseconds(260),
            EasingFunction = easing
        };
        collapseColumn.Completed += (_, _) =>
        {
            if (transition != detailsTransitionVersion || detailsOpen)
                return;

            DetailsPane.Visibility = Visibility.Collapsed;
            DetailsPane.IsHitTestVisible = false;
            paneTransform.X = 28;
            DetailsPane.Opacity = 0;
            DetailsColumn.BeginAnimation(ColumnDefinition.WidthProperty, null);
            DetailsColumn.Width = new GridLength(0, GridUnitType.Pixel);
            detailsClosing = false;
        };

        DetailsColumn.BeginAnimation(ColumnDefinition.WidthProperty, collapseColumn);
        paneTransform.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(startX, 32, TimeSpan.FromMilliseconds(220)) { EasingFunction = easing });
        DetailsPane.BeginAnimation(OpacityProperty,
            new DoubleAnimation(startOpacity, 0, TimeSpan.FromMilliseconds(190)));
    }

private void Notifications_Click(object s, RoutedEventArgs e)
    {
        notifications = !notifications;
        var result = settingsService.Save(settingsService.Current with
        {
            NotificationsEnabled = notifications
        });
        if (!result.Succeeded)
            ToastMsg(result.Message ?? "Не удалось сохранить настройки уведомлений.");
        else
            ToastMsg(notifications ? "Уведомления включены" : "Уведомления выключены");
    }
}
