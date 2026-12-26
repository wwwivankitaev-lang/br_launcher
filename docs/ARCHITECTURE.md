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

App.xaml.cs is the composition root. Generic Host owns singleton services and the main window. Register dependencies in AddInfrastructure or the application registration module; do not instantiate repositories or services inside views.

Use singleton lifetime only for application-wide state/services. Use transient or navigation-scoped instances for page view models and short-lived dialogs. Views own their visual controls. Shared services expose data and operations, never references to another page's WPF elements.

## Feature module convention

Each feature is isolated under BloodrusherLauncher/Features/<FeatureName>/:

- Views/ — XAML and code-behind limited to view-specific behavior.
- ViewModels/ — presentation state and commands.
- Models/ — presentation-only models, if needed.
- Services/ — only feature-specific orchestration that is not reusable elsewhere.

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

## Migration status

Foundation step completed:

- .NET 10 LTS target and central package versions.
- Generic Host and Dependency Injection startup.
- Core, Application and Infrastructure projects.
- Centralized per-user paths and file logging.
- Solution-level build and CI.

Legacy feature code-behind remains intentionally in place for this step. Migration proceeds feature by feature, beginning with character data and the Home/Profile character selector. A feature is considered migrated only after its old ownership paths are removed and navigation/lifecycle tests cover it.
