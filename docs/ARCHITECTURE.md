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

The WPF presentation source is grouped by feature under `BloodrusherLauncher/Features`. Home, Profile, Shop, News, Settings and About each have a dedicated source boundary; responsive shell behavior lives under `Shell`. `MainWindow.FeatureRegistry` is the single route-composition point. Each route registers both its renderer and its feature view model.

### Page view models and state ownership

Every page now has an application-layer view model implementing `IPageLifecycle`:

- Home: carousel position and its own character-selector view model.
- Profile: its own character-selector view model and an explicit active-preview state.
- Shop: selected catalogue category and promo-code draft.
- News: selected feed category and transient article selection.
- Settings: the existing settings editor view model, now participating in page lifecycle.
- About: a lifecycle-aware view model ready to own future page state.

The Home and Profile selectors remain separate instances while sharing the same character service and persisted character data. Page view models contain no WPF controls, dispatcher references, visual-tree handles or timers.

### Navigation lifecycle

`PageLifecycleCoordinator` serializes page transitions. It cancels the previous page's lifetime token, awaits its `OnNavigatedFromAsync`, then activates the destination with a new token. A monotonically increasing request version prevents stale queued navigation requests from activating an obsolete page.

The WPF shell separately owns visual resources and releases them before detaching the old visual tree: Home carousel timers and control references, Profile's live 3D viewport and pending refresh operation, Shop's nested catalogue controls, News card references and transient modal overlays. Re-entering Home restarts its carousel; re-entering Profile warms up the preview again. Durable feature state remains in view models and shared application services.

The existing partial `MainWindow` type is intentionally retained as a compatibility composition layer. This preserves current WPF resource lookup, theme resources, Developer editor integration and visual behavior while the page state and lifecycle are moved out of the shell.

## Standalone feature views

All six launcher pages render through dedicated WPF `UserControl` components:

- Home: `HomePageView` owns the dashboard, carousel, autoplay timer and responsive sizing.
- Profile: `ProfilePageView` owns the profile visual tree. Its WPF-specific character and skin workflow is composed by `ProfileCharacterWorkspace`.
- Shop: `ShopPageView` owns the battle-pass presentation, catalogue, product cards, nested scrolling and viewport sizing.
- News: `NewsPageView` owns the hero, category tabs, article grid and card geometry.
- Settings: `SettingsView` is the existing XAML-backed settings component.
- About: `AboutPageView` owns the complete About visual tree.

Feature views receive `LauncherPageContext`, an explicit presentation boundary for shared theme-aware control factories, artwork, notifications, details navigation, editor hooks and layout refresh. Feature views do not access `MainWindow` or another feature's named controls directly. The shell creates the view, inserts it into `PageContent`, and owns window-wide concerns such as themes, navigation, responsive canvas scaling and ambient effects.

### Profile workspace ownership

`ProfileCharacterWorkspace` is the Profile feature's WPF composition/lifecycle service. It owns the `MinecraftCharacterPreview`, the Profile `CharacterSelectorView`, character-state subscription, local skin decoding and import, arm-model detection, skin persistence, and synchronization of the selected character's skin into the preview. It also exposes explicit `EnsureCharactersLoaded`, `Warmup`, `Deactivate`, `Refresh`, `ResetForNavigation` and `Dispose` operations.

The shell only composes the workspace's preview and selector into `ProfilePageView`, forwards theme/window lifecycle signals, and retains the separate Home selector. The workspace writes each imported skin to a unique immutable filename before updating character metadata, so a failed metadata update does not overwrite the previously active skin.

The remaining extraction work is narrower: replace the broad shared `LauncherPageContext` with smaller feature-specific presentation contracts and move the WPF-specific preview/selector implementation into separate files only if that reduces coupling without obscuring ownership. Do this without changing the existing visual design or user-facing behavior.


### WPF visual-tree ownership and page reuse

WPF controls have exactly one logical/visual parent at a time. A page may be recreated only when all controls in its new tree are newly created or explicitly detached from their previous parent. The shell currently supplies persistent controls to two pages:

- Home receives the one `homeCharacterSelector` instance owned by `MainWindow`.
- Profile receives `MinecraftCharacterPreview` and its `CharacterSelectorView` from `ProfileCharacterWorkspace`.

The Home and Profile root views are kept in `PageViewCache<TView>` and reattached when their route is activated. Other page views are safe to recreate because they construct their own controls and do not receive parented UI elements from the shell. In `LauncherPageContext`, methods that return brushes or newly-created controls are factories; `GetHomeCharacterSelector` is deliberately different and returns the same shell-owned element. Do not add further shared `FrameworkElement` instances to page context without also defining their single owner and page reuse/detachment policy.

The WPF test suite verifies that a cached page root is created once and can be detached from one `Panel` and reattached to another without a logical-parent exception.
