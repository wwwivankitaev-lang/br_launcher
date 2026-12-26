using System;
using System.Windows;

namespace BloodrusherLauncher;

/// <summary>
/// Keeps one WPF page root alive for the lifetime of its owning shell.
/// Use this when a page contains controls owned outside the page (for example
/// a persistent character selector or preview). Removing the page from its
/// host detaches the root; the same root can then be attached to the host again.
/// This type is UI-thread-affine, like the WPF elements it stores.
/// </summary>
public sealed class PageViewCache<TView> where TView : FrameworkElement
{
    private TView? view;

    /// <summary>Returns the existing page root or creates it exactly once.</summary>
    public TView GetOrCreate(Func<TView> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);

        if (view is not null)
            return view;

        view = factory()
            ?? throw new InvalidOperationException("The page view factory returned null.");

        return view;
    }
}
