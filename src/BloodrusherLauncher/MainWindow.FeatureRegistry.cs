using System;
using System.Collections.Generic;

namespace BloodrusherLauncher;

/// <summary>
/// Composition point for the launcher's presentation features.
/// Each feature keeps its page builder in its own folder; the shell only knows
/// the route key and the action used to render that feature.
/// </summary>
public partial class MainWindow
{
    private IReadOnlyDictionary<string, Action> CreateFeatureRegistry()
    {
        return new Dictionary<string, Action>(StringComparer.Ordinal)
        {
            ["Главная"] = Home,
            ["Профиль"] = Profile,
            ["Магазин"] = Shop,
            ["Новости"] = News,
            ["Настройки"] = RenderSettingsFeature,
            ["О проекте"] = About
        };
    }

    private void RenderSettingsFeature()
    {
        disableCardHover = true;
        try
        {
            Settings();
        }
        finally
        {
            disableCardHover = false;
        }
    }
}
