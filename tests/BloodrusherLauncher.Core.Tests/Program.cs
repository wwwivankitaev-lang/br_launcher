using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.Json;
using BloodrusherLauncher;
using Bloodrusher.Application.Abstractions;
using Bloodrusher.Application.Characters;
using Bloodrusher.Application.Settings;
using Bloodrusher.Core.Characters;
using Bloodrusher.Infrastructure.Storage;
using Bloodrusher.Application.Common;
using Bloodrusher.Application.Features;
using Bloodrusher.Application.Navigation;
using Bloodrusher.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static class Program
{
    private static void Equal<T>(T expected, T actual, string name)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
    }

    private static void Throws<TException>(Action action, string name) where TException : Exception
    {
        try { action(); }
        catch (TException) { return; }
        throw new InvalidOperationException($"{name}: expected {typeof(TException).Name}");
    }

    private static void Near(double expected, double actual, string name, double tolerance = 1e-9)
    {
        if (!double.IsFinite(actual) || Math.Abs(expected - actual) > tolerance)
            throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
    }

    private static WriteableBitmap CreateSkin(int width = 64, int height = 64, bool slim = false)
    {
        var stride = width * 4;
        var pixels = new byte[stride * height];
        for (var i = 3; i < pixels.Length; i += 4)
            pixels[i] = 255;
        if (slim && width == 64 && height == 64)
            pixels[20 * stride + 54 * 4 + 3] = 0;

        var bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
        bitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, stride, 0);
        bitmap.Freeze();
        return bitmap;
    }

    private sealed partial class TestViewModel : ViewModelBase { }

    private sealed class LifecycleProbe : IPageLifecycle
    {
        public int Entered { get; private set; }
        public int Left { get; private set; }
        public bool ExitTokenWasCancelled { get; private set; }

        public Task OnNavigatedToAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Entered++;
            return Task.CompletedTask;
        }

        public Task OnNavigatedFromAsync(CancellationToken cancellationToken)
        {
            Left++;
            ExitTokenWasCancelled = cancellationToken.IsCancellationRequested;
            return Task.CompletedTask;
        }
    }

    private static async Task TestPageLifecycleCoordinator()
    {
        var coordinator = new PageLifecycleCoordinator();
        var home = new LifecycleProbe();
        var profile = new LifecycleProbe();

        Equal(true, await coordinator.NavigateAsync(home), "activate home");
        Equal(1, home.Entered, "home activation count");
        Equal(true, await coordinator.NavigateAsync(profile), "activate profile");
        Equal(1, home.Left, "home deactivation count");
        Equal(true, home.ExitTokenWasCancelled, "home cancellation signalled");
        Equal(1, profile.Entered, "profile activation count");

        Equal(true, await coordinator.NavigateAsync(profile), "same page activation idempotent");
        Equal(1, profile.Entered, "same page not activated twice");

        await coordinator.DisposeAsync();
        Equal(1, profile.Left, "active page deactivated on shutdown");
        Equal(true, profile.ExitTokenWasCancelled, "profile cancellation signalled");
    }

    private static void TestPageViewCacheOwnership()
    {
        var homeCacheField = typeof(MainWindow).GetField(
            "homePageView",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var profileCacheField = typeof(MainWindow).GetField(
            "profilePageView",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Equal(typeof(PageViewCache<HomePageView>), homeCacheField?.FieldType,
            "Home root uses the persistent page cache");
        Equal(typeof(PageViewCache<ProfilePageView>), profileCacheField?.FieldType,
            "Profile root uses the persistent page cache");

        var cache = new PageViewCache<UserControl>();
        var factoryCalls = 0;

        UserControl CreateView()
        {
            factoryCalls++;
            return new UserControl();
        }

        var firstView = cache.GetOrCreate(CreateView);
        var firstHost = new Grid();
        firstHost.Children.Add(firstView);
        firstHost.Children.Remove(firstView);

        // A navigation round trip must return the exact same root after it
        // has been detached, rather than wrapping persistent child controls
        // in a second logical tree.
        var returnedView = cache.GetOrCreate(CreateView);
        Equal(1, factoryCalls, "cached page view factory called once");
        Equal(true, ReferenceEquals(firstView, returnedView), "cached page view identity is stable");

        var nextHost = new Grid();
        nextHost.Children.Add(returnedView);
        Equal(true, ReferenceEquals(nextHost, LogicalTreeHelper.GetParent(returnedView)),
            "cached page view can be reattached after navigation");
        nextHost.Children.Remove(returnedView);
    }

    private static void TestFeatureViewModelState()
    {
        var root = Path.Combine(Path.GetTempPath(), "BloodrusherHomeVm", Guid.NewGuid().ToString("N"));
        var home = new HomePageViewModel(
            new CharacterService(new JsonCharacterRepository(new TestAppPaths(root))));
        home.SetSlideIndex(99, 3);
        Equal(2, home.SlideIndex, "home carousel index clamps");
        home.AdvanceSlide(1, 3);
        Equal(0, home.SlideIndex, "home carousel wraps");

        var shop = new ShopPageViewModel();
        shop.SelectCategory("Коины");
        Equal("Коины", shop.SelectedCategory, "shop category changes");
        shop.SelectCategory("invalid");
        Equal("Коины", shop.SelectedCategory, "shop rejects unknown category");

        var news = new NewsPageViewModel();
        news.SelectCategory("События");
        Equal("События", news.SelectedCategory, "news category changes");
    }

    private sealed class TestAppPaths(string rootDirectory) : IAppPaths
    {
        public string RootDirectory { get; } = rootDirectory;
        public string CharactersDirectory => Path.Combine(RootDirectory, "Characters");
        public string SettingsDirectory => Path.Combine(RootDirectory, "Settings");
        public string LogsDirectory => Path.Combine(RootDirectory, "Logs");
    }

    private static void AssertDoesNotReference(System.Reflection.Assembly assembly, string forbiddenPrefix)
    {
        var forbidden = assembly.GetReferencedAssemblies()
            .FirstOrDefault(reference => reference.Name?.StartsWith(
                forbiddenPrefix, StringComparison.Ordinal) == true);
        if (forbidden is not null)
            throw new InvalidOperationException(
                $"Architecture boundary violated: {assembly.GetName().Name} references {forbidden.Name}.");
    }

    private static void TestArchitectureBoundaries()
    {
        var core = typeof(CharacterProfile).Assembly;
        var application = typeof(ICharacterService).Assembly;
        var infrastructure = typeof(JsonCharacterRepository).Assembly;

        // Domain rules remain independent of UI, storage implementations and
        // application orchestration. Application contracts may depend on Core,
        // but never on Infrastructure or WPF.
        AssertDoesNotReference(core, "Bloodrusher.Application");
        AssertDoesNotReference(core, "Bloodrusher.Infrastructure");
        AssertDoesNotReference(core, "BloodrusherLauncher");
        AssertDoesNotReference(core, "PresentationFramework");
        AssertDoesNotReference(core, "WindowsBase");

        AssertDoesNotReference(application, "Bloodrusher.Infrastructure");
        AssertDoesNotReference(application, "BloodrusherLauncher");
        AssertDoesNotReference(application, "PresentationFramework");
        AssertDoesNotReference(application, "WindowsBase");

        AssertDoesNotReference(infrastructure, "BloodrusherLauncher");
        AssertDoesNotReference(infrastructure, "PresentationFramework");
        AssertDoesNotReference(infrastructure, "WindowsBase");

        var pageViewModels = new[]
        {
            typeof(HomePageViewModel),
            typeof(ProfilePageViewModel),
            typeof(ShopPageViewModel),
            typeof(NewsPageViewModel),
            typeof(AboutPageViewModel),
            typeof(LauncherSettingsViewModel)
        };
        foreach (var pageViewModel in pageViewModels)
        {
            if (!typeof(IPageLifecycle).IsAssignableFrom(pageViewModel))
                throw new InvalidOperationException(
                    $"Page view model {pageViewModel.Name} must implement IPageLifecycle.");
        }
    }

    private static void TestCharacterService()
    {
        var root = Path.Combine(Path.GetTempPath(), "BloodrusherCharacterTests", Guid.NewGuid().ToString("N"));
        var paths = new TestAppPaths(root);
        var repository = new JsonCharacterRepository(paths);
        Directory.CreateDirectory(paths.CharactersDirectory);

        try
        {
            // Load the exact PascalCase JSON shape used by the legacy launcher.
            File.WriteAllText(
                Path.Combine(paths.CharactersDirectory, "characters.json"),
                """
                {
                  "Version": 1,
                  "ActiveCharacterId": "active",
                  "Characters": [
                    { "Id": "older", "Name": "Older", "SkinFile": null, "ModelType": "classic", "CreatedUtc": "2026-01-01T00:00:00Z" },
                    { "Id": "active", "Name": "Active", "SkinFile": null, "ModelType": "classic", "CreatedUtc": "2026-01-02T00:00:00Z" }
                  ]
                }
                """);

            var service = new CharacterService(repository);
            var loaded = service.Load();
            Equal(true, loaded.Succeeded, "legacy character store load");
            Equal(2, service.Characters.Count, "legacy character count");
            Equal("active", service.ActiveCharacterId, "legacy selected character");
            Equal("Active", service.Characters[0].Name, "selected character ordering");

            Equal(CharacterOperationError.InvalidName, service.Create("ab").Error, "short name rejected");
            Equal(CharacterOperationError.DuplicateName, service.Create("ACTIVE").Error, "duplicate name rejected");

            var created = service.Create("New_Player");
            Equal(true, created.Succeeded, "create character");
            Equal(3, service.Characters.Count, "character count after create");
            Equal(created.Character?.Id, service.ActiveCharacterId, "new character becomes active");
            Equal(CharacterOperationError.LimitReached, service.Create("Fourth").Error, "maximum character limit");

            Equal(true, service.Select("older").Succeeded, "select existing character");
            Equal("older", service.ActiveCharacterId, "selected character is persisted");

            var skinName = "older.png";
            var skinPath = repository.ResolveSkinPath(skinName);
            Equal(true, skinPath is not null, "resolve safe skin path");
            File.WriteAllBytes(skinPath!, new byte[] { 137, 80, 78, 71 });
            var skinUpdate = service.UpdateSkin("older", skinName, "slim");
            Equal(true, skinUpdate.Succeeded, "update skin metadata");
            Equal("slim", service.Characters.Single(x => x.Id == "older").ModelType, "skin model type");

            Equal(null, repository.ResolveSkinPath("..\\outside.png"), "reject traversal skin path");
            Equal(null, repository.ResolveSkinPath("folder\\skin.png"), "reject nested skin path");
            
            var deletion = service.Delete("older");
            Equal(true, deletion.Succeeded, "delete character");
            Equal("active", service.ActiveCharacterId, "deleted active character selects next character");
            Equal(false, File.Exists(skinPath!), "deleted character skin cleanup");

            // A second service instance must reload exactly the persisted state.
            var reloaded = new CharacterService(repository);
            Equal(true, reloaded.Load().Succeeded, "reload persisted characters");
            Equal(2, reloaded.Characters.Count, "persisted character count");
            Equal("active", reloaded.ActiveCharacterId, "persisted active character");

            // Corrupt primary data must recover from the last known-good backup.
            File.WriteAllText(Path.Combine(paths.CharactersDirectory, "characters.json"), "{ broken json");
            var recovered = new CharacterService(repository);
            Equal(true, recovered.Load().Succeeded, "recover from backup");
            Equal(3, recovered.Characters.Count, "backup character count");

            // If both files are invalid, mutations are blocked instead of
            // replacing the user's only remaining data with an empty store.
            File.WriteAllText(Path.Combine(paths.CharactersDirectory, "characters.json.bak"), "{ broken backup");
            var protectedService = new CharacterService(repository);
            Equal(false, protectedService.Load().Succeeded, "invalid primary and backup reported");
            Equal(CharacterOperationError.PersistenceFailure,
                protectedService.Create("DoNotOverwrite").Error,
                "mutations blocked after failed load");
            Equal("{ broken json",
                File.ReadAllText(Path.Combine(paths.CharactersDirectory, "characters.json")),
                "failed load never overwrites damaged primary data");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }


    private static void TestLauncherSettings()
    {
        var root = Path.Combine(
            Path.GetTempPath(), "BloodrusherSettingsTests", Guid.NewGuid().ToString("N"));
        var paths = new TestAppPaths(root);
        var repository = new JsonLauncherSettingsRepository(paths);

        try
        {
            var service = new LauncherSettingsService(repository);
            Equal(true, service.Load().Succeeded, "load default launcher settings");
            Equal(LauncherSettings.DefaultTheme, service.Current.Theme, "default theme");
            Equal(LauncherSettings.DefaultRamGigabytes, service.Current.RamGigabytes, "default RAM");

            var firstSave = service.Save(new LauncherSettings
            {
                Theme = "Тёмная",
                Language = "English",
                RamGigabytes = 8,
                NotificationsEnabled = false,
                RunAtWindowsStartup = true
            });
            Equal(true, firstSave.Succeeded, "save first launcher settings version");

            var secondSave = service.Save(service.Current with
            {
                Theme = "Мифическая",
                RamGigabytes = 99,
                CloseBehavior = "invalid"
            });
            Equal(true, secondSave.Succeeded, "save second launcher settings version");
            Equal("Мифическая", service.Current.Theme, "current theme after settings save");
            Equal(16, service.Current.RamGigabytes, "RAM value is clamped");
            Equal("Свернуть в трей", service.Current.CloseBehavior, "invalid close behavior falls back");

            var settingsPath = Path.Combine(paths.SettingsDirectory, "settings.json");
            var backupPath = settingsPath + ".bak";
            Equal(true, File.Exists(settingsPath), "settings file exists");
            Equal(true, File.Exists(backupPath), "settings backup exists");

            File.WriteAllText(settingsPath, "{ malformed settings");
            var recoveredService = new LauncherSettingsService(repository);
            Equal(true, recoveredService.Load().Succeeded, "settings backup recovery");
            Equal("Тёмная", recoveredService.Current.Theme, "backup restores last known good theme");
            Equal("English", recoveredService.Current.Language, "backup restores last known good language");
            Equal(8, recoveredService.Current.RamGigabytes, "backup restores last known good RAM");
            Equal(false, recoveredService.Current.NotificationsEnabled, "backup restores notification preference");
            Equal(false, File.ReadAllText(settingsPath).Contains("malformed", StringComparison.Ordinal),
                "backup recovery repairs the primary settings file");

            var normalized = LauncherSettings.Default with
            {
                Theme = "Unknown",
                Language = "Unknown",
                RamGigabytes = -4
            };
            var normalizedSave = recoveredService.Save(normalized);
            Equal(true, normalizedSave.Succeeded, "save normalized settings");
            var preservedBackup = JsonSerializer.Deserialize<LauncherSettings>(
                File.ReadAllText(backupPath));
            Equal("Тёмная", preservedBackup?.Theme,
                "saving after backup recovery preserves the last good settings backup");
            Equal(LauncherSettings.DefaultTheme, recoveredService.Current.Theme, "invalid theme normalized");
            Equal(LauncherSettings.DefaultLanguage, recoveredService.Current.Language, "invalid language normalized");
            Equal(2, recoveredService.Current.RamGigabytes, "minimum RAM value is clamped");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void TestIndependentCharacterSelectors(ICharacterService service)
    {
        var home = new CharacterSelectorViewModel(service);
        var profile = new CharacterSelectorViewModel(service);

        home.IsDropdownOpen = true;
        home.ShowCreateCharacterPanel = true;
        home.OpenCharacterMenuId = "home-only";
        home.ConfirmingDeleteCharacterId = "home-only";
        home.DeleteCharacterConfirmed = true;
        home.CharacterFormError = "home error";
        home.NewCharacterNameDraft = "HomeDraft";

        Equal(false, profile.IsDropdownOpen, "profile dropdown starts closed");
        Equal(false, profile.ShowCreateCharacterPanel, "profile create form starts closed");
        Equal(null, profile.OpenCharacterMenuId, "profile row menu is isolated");
        Equal(null, profile.ConfirmingDeleteCharacterId, "profile delete confirmation is isolated");
        Equal(false, profile.DeleteCharacterConfirmed, "profile delete checkbox is isolated");
        Equal(null, profile.CharacterFormError, "profile validation state is isolated");
        Equal(string.Empty, profile.NewCharacterNameDraft, "profile draft is isolated");

        home.ResetForNavigation();
        Equal(false, home.IsDropdownOpen, "home dropdown closes on navigation");
        Equal(null, home.OpenCharacterMenuId, "home row menu clears on navigation");
        Equal(null, home.CharacterFormError, "home validation error clears on navigation");
        Equal(false, profile.IsDropdownOpen, "resetting home does not change profile");
    }

    [STAThread]
    private static void Main()
    {
        TestArchitectureBoundaries();
        TestPageLifecycleCoordinator().GetAwaiter().GetResult();
        TestPageViewCacheOwnership();
        TestFeatureViewModelState();

        // Verify the new application foundation can be composed without WPF views.
        var viewModel = new TestViewModel();
        Equal(false, viewModel.IsBusy, "view model initial busy state");
        viewModel.IsBusy = true;
        Equal(true, viewModel.IsBusy, "view model observable busy state");
        viewModel.IsBusy = false;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure();
        using (var serviceProvider = services.BuildServiceProvider())
        {
            var paths = serviceProvider.GetRequiredService<IAppPaths>();
            var expectedRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Bloodrusher",
                "Launcher");
            Equal(expectedRoot, paths.RootDirectory, "centralized application data root");
            Equal(Path.Combine(expectedRoot, "Characters"), paths.CharactersDirectory,
                "legacy character data path remains unchanged");

            var logger = serviceProvider.GetRequiredService<ILoggerFactory>()
                .CreateLogger("ArchitectureSmokeTest");
            logger.LogInformation("Dependency injection and file logging smoke check passed.");
        }

        // Verify character persistence, business rules and backup recovery.
        TestCharacterService();
        TestLauncherSettings();
        TestIndependentCharacterSelectors(new CharacterService(
            new JsonCharacterRepository(new TestAppPaths(Path.Combine(
                Path.GetTempPath(), "BloodrusherSelectorStateTest", Guid.NewGuid().ToString("N"))))));

        Equal(0.98, ResponsiveMetrics.GetCardScale(false), "idle card scale");
        Equal(1.0, ResponsiveMetrics.GetCardScale(true), "hover card scale");
        Equal(1.0, ResponsiveMetrics.GetCardScale(true, false), "disabled card scale");
        Equal(.07, ResponsiveMetrics.ParallaxTravelFraction, "parallax travel fraction");
        Equal(.51, ResponsiveMetrics.ParallaxStrength, "parallax strength");
        Equal(1.03, ResponsiveMetrics.ArtworkScale, "initial artwork scale");
        Equal(1.02, ResponsiveMetrics.ArtworkHoverScale, "hover artwork scale");
        Near(1.785, Math.Abs(ResponsiveMetrics.GetParallaxOffset(0.0, 100.0)), "left-edge parallax travel");
        Equal(0.0, ResponsiveMetrics.GetParallaxOffset(.5, 100.0), "center parallax travel");
        Near(1.785, Math.Abs(ResponsiveMetrics.GetParallaxOffset(1.0, 100.0)), "right-edge parallax travel");
        Equal(0.0, ResponsiveMetrics.GetParallaxOffset(double.NaN, 100.0), "invalid pointer fallback");
        Equal(true, ResponsiveMetrics.ShouldStackColumns(899), "compact columns");
        Equal(false, ResponsiveMetrics.ShouldStackColumns(900), "wide columns");
        Equal(1, ResponsiveMetrics.GetGridColumns(600, 4, 2, 1), "narrow grid");
        Equal(2, ResponsiveMetrics.GetGridColumns(800, 4, 2, 1), "compact grid");
        Equal(4, ResponsiveMetrics.GetGridColumns(1200, 4, 2, 1), "wide grid");
        Equal(1.0, ResponsiveMetrics.GetTypographyScale(0, 0, 1600, 900, .9, 1.16), "unmeasured scale");
        Equal(.9, ResponsiveMetrics.GetTypographyScale(800, 450, 1600, 900, .9, 1.16), "minimum scale");
        Equal(1.16, ResponsiveMetrics.GetTypographyScale(2400, 1400, 1600, 900, .9, 1.16), "maximum scale");

        var defaults = MinecraftSkinViewerState.Default.Normalize();
        Equal(1.0, defaults.ZoomFactor, "default zoom");
        Equal(-18.0, defaults.YawAngle, "default yaw");
        Equal(0.0, defaults.PitchAngle, "default pitch");

        var normalized = new MinecraftSkinViewerState(double.NaN, 540, 120).Normalize();
        Equal(1.0, normalized.ZoomFactor, "non-finite zoom fallback");
        Equal(-180.0, normalized.YawAngle, "wrapped yaw");
        Equal(75.0, normalized.PitchAngle, "clamped pitch");

        // Prepare the expensive pixel meshes on a worker and ensure every
        // Freezable resource can cross to the UI dispatcher safely.
        var classicSkin = CreateSkin();
        var preparedClassic = Task.Run(() => PreparedMinecraftSkin.Prepare(classicSkin)).GetAwaiter().GetResult();
        Equal("classic", preparedClassic.ModelType, "prepared classic skin detection");
        Equal(6, preparedClassic.Parts.Count, "six prepared model parts");
        Equal(true, preparedClassic.Parts.SelectMany(part => part.Faces).All(face => face.Geometry.IsFrozen),
            "all prepared geometry is frozen");
        Equal(true, preparedClassic.Parts.SelectMany(part => part.Faces).All(face => face.Material.IsFrozen),
            "all prepared materials are frozen");

        var viewer = new MinecraftSkinViewer(preparedClassic);
        Equal("classic", viewer.ModelType, "classic skin detection");
        Equal(6, viewer.RenderedPartCount, "six player model parts");
        Equal(64, viewer.SkinSource!.PixelWidth, "initial texture width");
        Equal(64, viewer.SkinSource.PixelHeight, "initial texture height");

        viewer.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent, viewer));
        Equal(true, viewer.IsViewerRunning, "viewer starts when loaded");
        viewer.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent, viewer));
        Equal(true, viewer.IsViewerRunning, "duplicate loaded event does not create a second lifecycle");
        viewer.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent, viewer));
        Equal(false, viewer.IsViewerRunning, "viewer stops when unloaded");
        viewer.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent, viewer));
        Equal(false, viewer.IsViewerRunning, "duplicate unloaded event remains stopped");

        // Page navigation releases the live WPF viewer. Returning to the
        // profile creates a different viewer from the same immutable preparation.
        var firstViewer = viewer;
        var firstHost = new Border { Child = firstViewer };
        var firstPage = new StackPanel();
        firstPage.Children.Add(firstHost);
        firstPage.Children.Remove(firstHost);
        firstHost.Child = null;
        var secondViewer = new MinecraftSkinViewer(preparedClassic);
        var secondHost = new Border { Child = secondViewer };
        var secondPage = new StackPanel();
        secondPage.Children.Add(secondHost);
        Equal(false, ReferenceEquals(firstViewer, secondViewer), "new viewer instance after page navigation");
        Equal(true, ReferenceEquals(preparedClassic.Skin, secondViewer.SkinSource), "prepared bitmap reused");
        Equal(6, secondViewer.RenderedPartCount, "new viewer receives all prepared body parts");

        var snapshot = new MinecraftSkinViewerState(1.12, 151, -42).Normalize();
        viewer.RestoreViewState(snapshot);
        var restored = viewer.CaptureViewState();
        Equal(snapshot.ZoomFactor, restored.ZoomFactor, "restored zoom");
        Equal(snapshot.YawAngle, restored.YawAngle, "restored yaw");
        Equal(snapshot.PitchAngle, restored.PitchAngle, "restored pitch");

        viewer.SetZoomFactor(double.NaN);
        Equal(1.0, viewer.ZoomFactor, "invalid zoom fallback");

        var slimBitmap = CreateSkin(slim: true);
        var slimSkin = Task.Run(() => PreparedMinecraftSkin.Prepare(slimBitmap)).GetAwaiter().GetResult();
        viewer.LoadPreparedSkin(slimSkin);
        Equal("slim", viewer.ModelType, "slim skin detection");
        Equal(6, viewer.RenderedPartCount, "six parts after skin swap");

        for (var i = 0; i < 10; i++)
        {
            var nextBitmap = CreateSkin(slim: i % 2 == 0);
            var nextPrepared = Task.Run(() => PreparedMinecraftSkin.Prepare(nextBitmap)).GetAwaiter().GetResult();
            viewer.LoadPreparedSkin(nextPrepared);
            Equal(6, viewer.RenderedPartCount, $"stable part count after prepared swap {i}");
        }

        var lastValidSkin = viewer.SkinSource;
        var lastValidModelType = viewer.ModelType;
        Throws<ArgumentException>(() => viewer.LoadSkin(CreateSkin(32, 64)), "reject invalid dimensions");
        Equal(lastValidSkin, viewer.SkinSource, "failed skin load preserves current texture");
        Equal(lastValidModelType, viewer.ModelType, "failed skin load preserves current model type");
        Equal(6, viewer.RenderedPartCount, "failed skin load preserves current geometry");

        Console.WriteLine("All responsive, viewer-state, skin validation and WPF 3D model smoke checks passed.");
    }
}
