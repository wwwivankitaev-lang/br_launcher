namespace Bloodrusher.Application.Navigation;

/// <summary>
/// Optional lifecycle contract for feature view models.
/// Cancellation is owned by navigation and is signalled when a page is left.
/// </summary>
public interface IPageLifecycle
{
    Task OnNavigatedToAsync(CancellationToken cancellationToken);

    Task OnNavigatedFromAsync(CancellationToken cancellationToken);
}
