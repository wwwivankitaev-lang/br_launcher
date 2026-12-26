# Bloodrusher Launcher — architecture

## Goals

1. Reliability first: one owner for each view, deterministic page lifetimes and cancellable asynchronous work.
2. Scalability: new features should be added in their own module without editing unrelated pages.
3. Maintainability: dependencies are explicit and replaceable; avoid global mutable UI references.
4. Testability: domain and application behavior must run without constructing WPF controls.

## Solution layers

### Bloodrusher.Core

Pure domain types and rules. It must not reference WPF, file-system implementations, the application host or UI assemblies.

### Bloodrusher.Application

Use-case contracts, feature-facing abstractions, view-model base types and page lifecycle contracts. It depends on Core, never on Infrastructure or WPF.

### Bloodrusher.Infrastructure

Concrete implementations for file storage, configuration, diagnostics and future network integrations. It implements interfaces defined by Application and is registered through one dependency-injection extension.

### BloodrusherLauncher

The WPF composition root and presentation layer. It contains the shell, theme resources, reusable controls, feature views and view models. It may depend on Application and Infrastructure at startup, but feature view models should depend on Application contracts rather than concrete infrastructure classes.

## Dependency direction

- Core -> no project references.
- Application -> Core.
- Infrastructure -> Application and Core.
- WPF App -> Application, Infrastructure and Core.
- Tests -> the smallest set of projects required by each test.

Do not add a reverse reference from Core or Application to WPF.

## Composition and lifetime

App.xaml.cs is the composition root. Generic Host owns application services and the main window. Register dependencies in AddInfrastructure or the application registration module; do not instantiate repositories or services inside views.

Use singleton lifetime only for application-wide state/services. Use transient or navigation-scoped instances for page view models and short-lived dialogs. Views own their visual controls. Shared services expose data and operations, never references to another page's WPF elements.

## Feature module convention

Each feature is isolated under BloodrusherLauncher/Features/<FeatureName>/ with Views, ViewModels, Models and Services subfolders as needed.

A feature must not access another feature's controls. Cross-feature interaction goes through Application contracts or shared state services.

## Navigation and page lifetime

Each page view model may implement IPageLifecycle.

- On navigation in: start page-scoped work using the supplied cancellation token.
- On navigation out: cancel and await page-scoped work, stop timers and detach external event subscriptions.
- Never let a task started by a previous page update controls belonging to a later page.
- Dispatch WPF changes through the WPF dispatcher only at the presentation boundary.

Navigation should reuse or recreate view models deliberately; it must not rely on stale fields from the previous visual tree.

## State and persistence

- Domain state is not stored in TextBlock, Border, Button.Tag or other visual controls.
- Views bind to view-model properties and commands.
- Persistence is owned by repositories in Infrastructure behind interfaces in Application.
- Writes use temporary files and atomic replacement where supported; malformed data is validated and recoverable.
- Paths are resolved through IAppPaths, not duplicated as string literals throughout the UI.

## Asynchronous operations

Every page-scoped operation receives a CancellationToken. Ignore no cancellation token. Avoid async void except for WPF event/override boundaries; event handlers forward to Task-returning methods. Apply results only if the originating operation is still current. Do not silently swallow exceptions.

## Logging and failures

The application host registers a file logger under the per-user Bloodrusher Launcher data folder. Unhandled WPF dispatcher, application-domain and unobserved-task exceptions are recorded. Unknown exceptions are not marked as handled automatically.

## Completed migration areas

### Foundation and composition

- .NET 10 LTS target, central package versions and solution-level CI.
- Generic Host composition root and DI registration.
- Core, Application and Infrastructure projects.
- Centralized per-user paths and file logging.

### Character management

- Character domain model and service are independent of WPF controls.
- JSON repository preserves the existing characters.json location and format, with atomic writes, a backup and recovery protection.
- Home and Profile have independent selector view models and reusable CharacterSelectorView instances.
- The selector owns its dropdown visuals, creation form, delete confirmation and outside-click handling.
- The Developer visual editor uses the selector's public sizing API and stable editor tags rather than reaching into the view's visual tree.

### Minecraft character preview

- MinecraftCharacterPreview owns the live MinecraftSkinViewer, immutable prepared-skin cache, artwork cache, view state and WPF lifecycle.
- CPU-heavy skin preparation runs off the UI thread; immutable frozen data can be reused when the live viewport is released and recreated.
- The profile page supplies the selected skin and receives the model type for persistence. It does not own the preview's internal viewport or preparation caches.
- Generation checks prevent stale background results from attaching to a newer visual tree.

### Launcher settings

- LauncherSettings and its view model are in Application.
- ILauncherSettingsRepository is implemented by JsonLauncherSettingsRepository in Infrastructure.
- Settings live in %LOCALAPPDATA%/Bloodrusher/Launcher/Settings/settings.json, with a last-known-good .bak and atomic replacement.
- SettingsView binds to the view model and the theme-aware resources supplied by the shell.
- Theme preview changes are reflected in the shell immediately; Save persists them.
- Startup, close and Minecraft-launch behavior preferences are persisted, but their operating-system/process side effects remain disconnected until the startup and game-process orchestration is implemented.

## Architecture regression checks

The core test executable checks assembly dependency boundaries in addition to character persistence, settings recovery, responsive metrics and WPF skin-preview lifecycle behavior. It fails if Core acquires references to Application, Infrastructure or WPF, if Application acquires Infrastructure or WPF dependencies, or if Infrastructure acquires a presentation dependency.

## Presentation feature boundaries

The WPF presentation source is grouped by feature under `BloodrusherLauncher/Features`. Home, Profile, Shop, News, Settings and About each have a dedicated source boundary; the responsive shell code lives under `Shell`. A single `MainWindow.FeatureRegistry` is the route-composition point, and unknown routes are rejected before the active visual tree is changed.

This first extraction intentionally keeps the existing partial `MainWindow` type and namespace. That preserves the current WPF resource lookup, bindings, editor integration and visual behavior while making ownership boundaries explicit. It is not yet a claim that every page has an independent view model.

## Remaining legacy presentation surface

Page builders still share the `MainWindow` partial class and some page-specific state remains in the shell. The next extraction boundary is to move each page's state and operations into feature view models/services, then give navigation explicit page lifecycle ownership. Do not reintroduce cross-feature control references while doing so. A feature is considered fully migrated only after its shell dependencies are replaced by explicit contracts and its navigation/lifecycle behavior is tested.
