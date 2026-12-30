using System;
using System.Collections.Generic;
using Bloodrusher.Application.Features;
using Bloodrusher.Application.Navigation;

namespace BloodrusherLauncher;

/// <summary>Route-to-feature composition; the shell coordinates page lifetimes.</summary>
public partial class MainWindow
{
    private sealed record FeaturePageRegistration(IPageLifecycle ViewModel, Action Render);

    private IReadOnlyDictionary<string, FeaturePageRegistration> CreateFeatureRegistry()
        => new Dictionary<string, FeaturePageRegistration>(StringComparer.Ordinal)
        {
            ["Главная"] = new(homePageViewModel, Home),
            ["Профиль"] = new(profilePageViewModel, Profile),
            ["Магазин"] = new(shopPageViewModel, Shop),
            ["Новости"] = new(newsPageViewModel, News),
            ["Настройки"] = new(settingsViewModel, RenderSettingsFeature),
            ["О проекте"] = new(aboutPageViewModel, About)
        };

    private void RenderSettingsFeature()
    {
        disableCardHover = true;
        try { Settings(); }
        finally { disableCardHover = false; }
    }
}
