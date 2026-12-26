# Presentation feature modules

The WPF presentation layer is organized by user-facing feature:

- `Features/Home` — home page and carousel.
- `Features/Profile` — profile page and character-management composition.
- `Features/Shop` — shop page.
- `Features/News` — news page.
- `Features/Settings` — settings page and its view.
- `Features/About` — about page.
- `Shell` — application window, navigation shell and responsive shell behavior.

All page partials retain the `BloodrusherLauncher` namespace and the existing `MainWindow` type during this structural migration. This deliberately preserves runtime behavior, bindings, theme resources, editor metadata and existing XAML resource lookup while moving source ownership into feature boundaries.

## Adding a feature

1. Create a folder under `Features/<FeatureName>`.
2. Keep feature-specific page construction and behavior in that folder.
3. Register one route in `MainWindow.FeatureRegistry.cs`.
4. Keep shell-wide concerns (window lifetime, navigation frame, theme application and responsive shell layout) in `Shell`.
5. Do not let a feature reach into another feature's private controls. Cross-feature state must be exposed through an application service or an explicit shell contract.

## Migration constraint

The existing pages still share the `MainWindow` partial class. This is a compatibility boundary, not the final target for new features. Subsequent extraction should move page state and operations into feature view models/services and replace direct shell control access with explicit contracts. Do not perform a broad XAML rewrite as part of a source-file move.


## View models and page lifecycle

Application-layer view models live in `Bloodrusher.Application/Features` and implement the shared `IPageLifecycle` contract. The shell's `PageLifecycleCoordinator` activates one page at a time, cancels the outgoing page token and awaits deactivation before entering the next page.

Feature state belongs in its view model, not in `MainWindow` fields or WPF controls. Current ownership:

- Home: carousel index and independent character selector.
- Profile: independent character selector and preview activation state.
- Shop: category and promo-code draft.
- News: selected category and article key.
- Settings: settings editor state.
- About: lifecycle contract, ready for future state.

The shell still builds the WPF visual trees in the feature partial files. When extracting a page into a standalone view, keep the same view model and lifecycle contract; move only presentation construction and control-specific behavior behind the view boundary.


- `Features/Shop/ShopPageView` owns the shop visual tree, battle-pass presentation, catalogue, nested product scrolling and viewport sizing. It consumes `ShopPageViewModel` for category and promo-code state. The shell asks the active shop view to update its viewport size rather than retaining references to its inner controls.

- `Features/Profile/ProfilePageView` owns the Profile page visual tree and consumes `ProfilePageViewModel`. The Minecraft preview and character-selector controls are injected through the shell's explicit page composition boundary; their specialized lifecycle remains coordinated by the launcher until the preview service is fully separated.
