using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private void About()
        => PageContent.Children.Add(new AboutPageView(pageContext, aboutPageViewModel));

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
