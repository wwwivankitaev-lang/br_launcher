using System.Windows.Controls;
using Bloodrusher.Application.Features;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private void Home()
        => PageContent.Children.Add(new HomePageView(pageContext, homePageViewModel));
}
