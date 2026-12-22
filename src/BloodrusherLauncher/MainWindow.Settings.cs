using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace BloodrusherLauncher;

public partial class MainWindow : Window
{
private void Settings()
    {
        PageContent.Children.Add(C(S(T("Настройка лаунчера и игры", 10, false, "#FFB8ADB5"),
            T("Настройки", 20, true)), new Thickness(10)));
        var grid = TwoColumns();
        grid.Tag = "FillRemainingSpace";
        var left = S();
        var theme = S(T("✎  Тема оформления", 13, true), T("Выберите внешний вид лаунчера", 9, false, "#FFB8ADB5"));
        var themeButtons = ResponsiveGrid(3, 3, 2); themeButtons.Margin = new Thickness(0, 7, 0, 0);
        foreach (var t in new[] { "Тёмная", "Кровавая", "Мифическая" })
            themeButtons.Children.Add(B((selectedTheme == t ? "✓  " : "") + t, (s,e) => ApplyTheme(t)));
        theme.Children.Add(themeButtons);
        left.Children.Add(C(theme));
        var lang = S(T("Язык интерфейса", 13, true), T("Выберите язык лаунчера", 9, false, "#FFB8ADB5"));
        var language = new ComboBox { ItemsSource = new[] { "Русский", "English" }, SelectedItem = selectedLanguage, Margin = new Thickness(0, 7, 0, 0), Height = 29 };
        language.SelectionChanged += (s,e) => { if (language.SelectedItem is string v) { selectedLanguage = v; ToastMsg(v == "Русский" ? "Выбран русский язык" : "Английский перевод будет добавлен позже"); } };
        lang.Children.Add(language); left.Children.Add(C(lang));
        var ram = S(T("▣  Выделение оперативной памяти", 13, true), T("Объём RAM для запуска Minecraft", 9, false, "#FFB8ADB5"));
        var ramValue = T($"{selectedRam} ГБ", 20, true);
        ram.Children.Add(ramValue);
        var slider = new Slider { Minimum = 2, Maximum = 16, Value = selectedRam, TickFrequency = 1, IsSnapToTickEnabled = true, Margin = new Thickness(0, 4, 0, 0) };
        slider.ValueChanged += (s,e) => { selectedRam = (int)slider.Value; ramValue.Text = $"{selectedRam} ГБ"; };
        ram.Children.Add(slider);
        ram.Children.Add(T("Рекомендуется 6–8 ГБ • доступный диапазон уточняется при запуске", 8, false, "#FFB8ADB5"));
        left.Children.Add(C(ram));
        grid.Children.Add(left);

        var right = S();
        var notice = S(T("♧  Уведомления", 13, true), T("Настройка уведомлений лаунчера", 9, false, "#FFB8ADB5"));
        var categoryToggles = new System.Collections.Generic.List<CheckBox>();
        var master = new CheckBox { Content = "Включить уведомления", IsChecked = notifications, Foreground = Brushes.White, Margin = new Thickness(0, 7, 0, 5) };
        master.Checked += (s,e) => { notifications = true; foreach (var item in categoryToggles) item.IsEnabled = true; };
        master.Unchecked += (s,e) => { notifications = false; foreach (var item in categoryToggles) item.IsEnabled = false; };
        notice.Children.Add(master);
        foreach (var name in new[] { "Новости проекта", "Обновления лаунчера", "События и акции" })
        {
            var categoryToggle = new CheckBox { Content = name, IsChecked = true, Foreground = muted, Margin = new Thickness(14, 4, 0, 0), IsEnabled = notifications };
            categoryToggles.Add(categoryToggle);
            notice.Children.Add(categoryToggle);
        }
        right.Children.Add(C(notice));

        var behavior = S(T("▣  Поведение лаунчера", 13, true), T("Автозапуск вместе с Windows", 10, true));
        behavior.Children.Add(new CheckBox { Content = "Запускать при входе в Windows", Foreground = muted, Margin = new Thickness(0, 5, 0, 8) });
        behavior.Children.Add(T("При запуске Minecraft", 10, true));
        var launchAction = new ComboBox { ItemsSource = new[] { "Оставить открытым", "Свернуть в трей", "Закрыть лаунчер" }, SelectedIndex = 1, Margin = new Thickness(0, 5, 0, 8), Height = 28 };
        behavior.Children.Add(launchAction);
        behavior.Children.Add(T("При нажатии на крестик", 10, true));
        var closeAction = new ComboBox { ItemsSource = new[] { "Свернуть в трей", "Полностью закрыть" }, SelectedIndex = 0, Margin = new Thickness(0, 5, 0, 0), Height = 28 };
        behavior.Children.Add(closeAction);
        right.Children.Add(C(behavior));
        grid.Children.Add(right); Grid.SetColumn(right, 1);
        PageContent.Children.Add(grid);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        actions.Children.Add(B("⟳  Сбросить настройки", (s,e) => { selectedRam = 6; selectedTheme = "Кровавая"; selectedLanguage = "Русский"; notifications = true; Navigate("Настройки"); }));
        actions.Children.Add(B("✓  Сохранить изменения", (s,e) => ToastMsg("Настройки сохранены в текущей демо-сессии")));
        PageContent.Children.Add(actions);
    }

private void ApplyTheme(string theme)
    {
        selectedTheme = theme;

        ApplyBackgroundPreset();

        // Rebuild Settings so the selected theme indicator updates immediately.
        if (activePage == "Настройки")
            Navigate("Настройки");

        ToastMsg("Выбрана тема: " + theme);
    }
}
