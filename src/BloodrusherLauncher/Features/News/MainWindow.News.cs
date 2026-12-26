using System.Windows.Controls;
using Bloodrusher.Application.Features;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private void News()
        => PageContent.Children.Add(new NewsPageView(pageContext, newsPageViewModel));
}
