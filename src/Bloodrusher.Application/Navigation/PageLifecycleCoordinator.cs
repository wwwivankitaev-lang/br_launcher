namespace Bloodrusher.Application.Navigation;

/// <summary>
/// Serializes page transitions, cancels the previous page lifetime, and
/// prevents stale queued navigation requests from activating an old page.
/// </summary>
public sealed class PageLifecycleCoordinator
{
    private readonly SemaphoreSlim transitionGate = new(1, 1);
    private IPageLifecycle? activePage;
    private CancellationTokenSource? activeLifetime;
    private long requestVersion;
    private bool disposed;

    public async Task<bool> NavigateAsync(IPageLifecycle nextPage, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(nextPage);
        var request = Interlocked.Increment(ref requestVersion);
        await transitionGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (request != Volatile.Read(ref requestVersion)) return false;
            if (ReferenceEquals(activePage, nextPage)) return true;

            var previousPage = activePage;
            var previousLifetime = activeLifetime;
            activePage = null;
            activeLifetime = null;
            previousLifetime?.Cancel();

            if (previousPage is not null)
            {
                try
                {
                    await previousPage.OnNavigatedFromAsync(previousLifetime?.Token ?? cancellationToken)
                        .ConfigureAwait(false);
                }
                finally { previousLifetime?.Dispose(); }
            }
            else previousLifetime?.Dispose();

            if (request != Volatile.Read(ref requestVersion) || disposed) return false;

            var nextLifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            activePage = nextPage;
            activeLifetime = nextLifetime;
            try
            {
                await nextPage.OnNavigatedToAsync(nextLifetime.Token).ConfigureAwait(false);
                return request == Volatile.Read(ref requestVersion);
            }
            catch
            {
                if (ReferenceEquals(activePage, nextPage))
                {
                    activePage = null;
                    activeLifetime = null;
                }
                nextLifetime.Cancel();
                nextLifetime.Dispose();
                throw;
            }
        }
        finally { transitionGate.Release(); }
    }

    public async Task DisposeAsync()
    {
        Interlocked.Increment(ref requestVersion);
        await transitionGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (disposed) return;
            disposed = true;
            var previousPage = activePage;
            var previousLifetime = activeLifetime;
            activePage = null;
            activeLifetime = null;
            previousLifetime?.Cancel();

            if (previousPage is not null)
            {
                try
                {
                    await previousPage.OnNavigatedFromAsync(previousLifetime?.Token ?? CancellationToken.None)
                        .ConfigureAwait(false);
                }
                finally { previousLifetime?.Dispose(); }
            }
            else previousLifetime?.Dispose();
        }
        finally { transitionGate.Release(); }
    }
}
