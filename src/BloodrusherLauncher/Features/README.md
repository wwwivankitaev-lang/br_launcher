# Presentation feature modules

The WPF presentation layer is organized by user-facing feature:

- `Features/Home/HomePageView` — home dashboard, carousel and page-level responsive sizing.
- `Features/Profile/ProfilePageView` — profile visual tree.
- `Features/Profile/ProfileCharacterWorkspace` — owns profile character selection, local skin import/persistence, 3D preview synchronization and page lifecycle.
- `Features/Shop/ShopPageView` — shop, battle-pass and catalogue.
- `Features/News/NewsPageView` — news hero, category tabs and article cards.
- `Features/Settings/Views/SettingsView` — XAML-backed settings page.
- `Features/About/AboutPageView` — About page.
- `Shell` — application window, navigation, responsive shell behavior and the shared `LauncherPageContext` presentation boundary.

Each feature view is a standalone WPF `UserControl`. Route wrapper methods in `MainWindow` only construct or attach the relevant view; they do not own its visual tree. The shell retains application-wide navigation, theme resources, modal/details overlays, responsive canvas scaling and the Developer visual editor integration.

## Adding a feature

1. Create an application-layer view model implementing the page lifecycle contract where page-scoped work is needed.
2. Add a dedicated `UserControl` under `Features/<FeatureName>`; keep its visual tree and view-only state inside that control.
3. Use `LauncherPageContext` only for shared presentation services. Do not retain references to another page's controls.
4. Register the view model and view factory in `MainWindow.FeatureRegistry.cs`.
5. Add explicit page activation/deactivation and release behavior for timers, event subscriptions, asynchronous work and expensive visual resources.
6. Add tests for view-model behavior and lifecycle transitions.

## Current view ownership

- Home: carousel state comes from `HomePageViewModel`; the view owns the carousel timer and its visual controls.
- Profile: selection state comes from `ProfilePageViewModel`; `ProfileCharacterWorkspace` owns the WPF-specific preview, selector, skin import and synchronization workflow.
- Shop: `ShopPageViewModel` owns category and promo-code state; the view owns the catalogue and scroll controls.
- News: `NewsPageViewModel` owns category and selected-article state; the view owns article layout and card geometry.
- Settings: `LauncherSettingsViewModel` owns persisted settings state.
- About: `AboutPageViewModel` participates in navigation lifecycle and the view owns its visual tree.

The existing partial `MainWindow` type remains the WPF composition root for compatibility with the current resource dictionary, Developer editor and window-level services. It must not become a shared store for page-specific controls or state.


## WPF element ownership and navigation

Most page views (Shop, News, Settings and About) build a self-contained visual tree and may be recreated on navigation. Home and Profile are different: they host persistent shell/workspace-owned WPF controls. Home receives the single `homeCharacterSelector` instance from `MainWindow`; Profile receives the long-lived preview and selector from `ProfileCharacterWorkspace`. Their page roots are therefore retained by `PageViewCache<TView>` and reattached after navigation. Do not construct a fresh Home/Profile root around those same child controls. `PageViewCacheOwnership` is covered by a WPF regression test.
