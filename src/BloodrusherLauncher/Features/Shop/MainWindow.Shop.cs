using System.Windows.Controls;
using Bloodrusher.Application.Features;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    private void Shop()
        => PageContent.Children.Add(new ShopPageView(pageContext, shopPageViewModel));
}
