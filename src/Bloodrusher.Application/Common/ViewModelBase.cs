using CommunityToolkit.Mvvm.ComponentModel;

namespace Bloodrusher.Application.Common;

/// <summary>
/// Shared, UI-framework-independent base for page and dialog view models.
/// Keep WPF controls and Dispatcher references out of this layer.
/// </summary>
public abstract partial class ViewModelBase : ObservableObject
{
    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string? errorMessage;

    protected void ClearError() => ErrorMessage = null;

    protected void SetError(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ErrorMessage = exception.Message;
    }
}
