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
private void About()
    {
        var header = new Grid();
        header.Children.Add(S(T("◢  О ПРОЕКТЕ", 9, true, "#FFE05A64"), T("BLOODRUSHER", 25, true),
            T("Minecraft-сервер нового поколения", 10, false, "#FFB8ADB5")));
        PageContent.Children.Add(C(header, new Thickness(12)));
        var info = TwoColumns();
        info.Tag = "FillRemainingSpace";
        info.Children.Add(C(S(T("▣  О сервере", 13, true), Placeholder("ИЛЛЮСТРАЦИЯ СЕРВЕРА — ЗАГЛУШКА", 82),
            T("Bloodrusher — Minecraft-проект с игровыми режимами, собственной атмосферой и сообществом игроков.", 9, false, "#FFB8ADB5")), new Thickness(10)));
        Grid.SetColumn(info.Children[0], 0);
        info.Children.Add(C(S(T("▣  История проекта", 13, true), Placeholder("ИСТОРИЯ ПРОЕКТА — ЗАГЛУШКА", 82),
            T("Подтверждённые сведения об основании и развитии проекта будут добавлены после уточнения.", 9, false, "#FFB8ADB5")), new Thickness(10)));
        Grid.SetColumn(info.Children[1], 1); PageContent.Children.Add(info);

        var report = TwoColumns(1.4, .6);
        report.Tag = "FillRemainingSpace";
        report.Children.Add(S(T("⚙  Нашли баг? Помогите проекту!", 17, true, "#FFFFEDEF"),
            T("Грамотно оформите отчёт об уникальной ошибке на сервере. После проверки администрацией вы получите награду.", 9, false, "#FFE0D3D8"),
            T("1 000 BR", 25, true, "#FFFFD05A"), T("Награда за подтверждённую уникальную ошибку", 8, false, "#FFB8ADB5")));
        var reportButton = B("Сообщить об ошибке  →", (s,e) => ToastMsg("Форма отправки баг-репорта будет реализована отдельно"));
        reportButton.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(reportButton, 1); report.Children.Add(reportButton);
        var reportCard = C(report, new Thickness(13), true, accent, accent);
        reportCard.Background = Brush("#FF35131D");
        PageContent.Children.Add(reportCard);

        var bottom = TwoColumns();
        bottom.Tag = "FillRemainingSpace";
        bottom.Children.Add(C(S(T("♧  Наше сообщество", 13, true), T("Присоединяйся к игрокам Bloodrusher", 9, false, "#FFB8ADB5"),
            B("Telegram  ↗"), B("Discord  ↗")), new Thickness(10)));
        bottom.Children.Add(C(S(T("☆  Особенности проекта", 13, true), T("Уникальные механики", 10, true), T("Активное развитие", 10, true),
            T("Сообщество игроков", 10, true)), new Thickness(10)));
        Grid.SetColumn(bottom.Children[1], 1); PageContent.Children.Add(bottom);
    }

private void ShowModal(string title, string message)
    {
        var overlay = new Grid { Background = Brush("#CC050509"), Opacity = 0 };
        var panel = new Border { Width = 430, Padding = new Thickness(22), CornerRadius = new CornerRadius(12),
            Background = Brush("#FF19141B"), BorderBrush = accent, BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var content = S(T(title, 18, true), T(message, 11, false, "#FFB8ADB5"));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(B("Понятно", (_,_) => CloseModal()));
        content.Children.Add(buttons);
        panel.Child = content;
        overlay.Children.Add(panel);
        overlay.Tag = "modal";
        Root.Children.Add(overlay);
        overlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170)));
        void CloseModal()
        {
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(140));
            fade.Completed += (_,_) => Root.Children.Remove(overlay);
            overlay.BeginAnimation(OpacityProperty, fade);
        }
        overlay.MouseDown += (_,e) => { if (e.OriginalSource == overlay) CloseModal(); };
    }
}
