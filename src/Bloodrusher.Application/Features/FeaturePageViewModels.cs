using Bloodrusher.Application.Characters;
using Bloodrusher.Application.Common;
using Bloodrusher.Application.Navigation;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Bloodrusher.Application.Features;

/// <summary>Shared page state and lifecycle contract. No WPF objects belong here.</summary>
public abstract partial class FeaturePageViewModel : ViewModelBase, IPageLifecycle
{
    [ObservableProperty] private bool isPageActive;

    public virtual Task OnNavigatedToAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IsPageActive = true;
        return Task.CompletedTask;
    }

    public virtual Task OnNavigatedFromAsync(CancellationToken cancellationToken)
    {
        IsPageActive = false;
        return Task.CompletedTask;
    }
}

public sealed partial class HomePageViewModel : FeaturePageViewModel
{
    public HomePageViewModel(ICharacterService characterService)
        => CharacterSelector = new CharacterSelectorViewModel(characterService);

    public CharacterSelectorViewModel CharacterSelector { get; }
    [ObservableProperty] private int slideIndex;

    public void SetSlideIndex(int index, int slideCount)
        => SlideIndex = slideCount <= 0 ? 0 : Math.Clamp(index, 0, slideCount - 1);

    public void AdvanceSlide(int direction, int slideCount)
    {
        if (slideCount <= 0) { SlideIndex = 0; return; }
        SlideIndex = (SlideIndex + direction % slideCount + slideCount) % slideCount;
    }

    public override Task OnNavigatedFromAsync(CancellationToken cancellationToken)
    {
        CharacterSelector.ResetForNavigation();
        return base.OnNavigatedFromAsync(cancellationToken);
    }
}

public sealed partial class ShopPageViewModel : FeaturePageViewModel
{
    public static IReadOnlyList<string> Categories { get; } =
        ["Главная", "Привилегии", "Боевой пропуск", "Коины", "Другое"];
    [ObservableProperty] private string selectedCategory = "Главная";
    [ObservableProperty] private string promoCode = string.Empty;

    public void SelectCategory(string category)
    {
        if (Categories.Contains(category, StringComparer.Ordinal))
            SelectedCategory = category;
    }

    public override Task OnNavigatedFromAsync(CancellationToken cancellationToken)
    {
        PromoCode = string.Empty;
        return base.OnNavigatedFromAsync(cancellationToken);
    }
}

public sealed partial class NewsPageViewModel : FeaturePageViewModel
{
    public static IReadOnlyList<string> Categories { get; } =
        ["Новости", "Обновления", "События", "Объявления"];
    [ObservableProperty] private string selectedCategory = "Новости";
    [ObservableProperty] private string? selectedArticleKey;

    public void SelectCategory(string category)
    {
        if (!Categories.Contains(category, StringComparer.Ordinal)) return;
        SelectedCategory = category;
        SelectedArticleKey = null;
    }

    public override Task OnNavigatedFromAsync(CancellationToken cancellationToken)
    {
        SelectedArticleKey = null;
        return base.OnNavigatedFromAsync(cancellationToken);
    }
}

public sealed partial class ProfilePageViewModel : FeaturePageViewModel
{
    public ProfilePageViewModel(ICharacterService characterService)
        => CharacterSelector = new CharacterSelectorViewModel(characterService);

    public CharacterSelectorViewModel CharacterSelector { get; }
    [ObservableProperty] private bool isPreviewActive;

    public override Task OnNavigatedToAsync(CancellationToken cancellationToken)
    {
        var activation = base.OnNavigatedToAsync(cancellationToken);
        IsPreviewActive = true;
        return activation;
    }

    public override Task OnNavigatedFromAsync(CancellationToken cancellationToken)
    {
        IsPreviewActive = false;
        CharacterSelector.ResetForNavigation();
        return base.OnNavigatedFromAsync(cancellationToken);
    }
}

public sealed class AboutPageViewModel : FeaturePageViewModel
{
}
