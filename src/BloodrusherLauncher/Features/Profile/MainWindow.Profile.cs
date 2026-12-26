using System;
using System.Windows;
using System.Windows.Controls;

namespace BloodrusherLauncher;

public partial class MainWindow
{
    // Preview and selector are long-lived WPF controls owned by ProfileCharacterWorkspace.
    // Keep their page container alive too: rebuilding a UserControl around those same
    // controls would leave them logically parented to the previous (detached) page.
    private readonly PageViewCache<ProfilePageView> profilePageView = new();

    private const string DefaultSteveSkinBase64 = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAADY0lEQVR4Xu2ZP2/UQBTEU4ciRSISRRFKCDUFBXU+AE26FCDRIVHzQVLyzeiQUkEQVSQaEDIZS3N6+d6a672zT/iyoxut7fd2/Wb8b33e2cng6f5+c3x42LiNy2rfXL5trt59bKllrnO8KeD9kcxbCRL67Pi4Faw2Lqv1zhgftYgedO2na3sxdJSfn54uBHpZrWIWn+IoBWTQt4++2GBYbMoAtTrNfeTJTVwCfSL7YoORM8Db//78/oC+FDje7JC7BESKNxXjeLODhbuNy2p/f/2yJNxUjOPNDrnH4KYM4P4ZXxk5gVPHWU8X2J/xlaEB+07xqeOsJ4Wu/sxbCRos3ti8g3iXHxpXLPWU6OvPeiLcP4qO+3Kc/YqQK7AkvrUG7O4+adn8umua+5ub1ylwSgO07vG97PjDXoXIFSheXl41Z2cvFgZoWdsocCoD4jYb0BUvRnx7U3HxdFOrO+63H3fN9fXn5s/9Y03Usrb5zhz7iB6Pb4ekY+8/fGrJ2laFx/N++tYfGKBli1ar53juOS/GPhwvt66Cvd4WtCY4dtxGxn4LnJ+fN6KTIm5ubtKdAnJHnEc9Ho1YdBc4Fg8K84tRDRjRABfFoqsB/5MBFkx6R110nguJdNxFeTzmxfwUc7EclUe9S6Bw8+TkpDk4OEhSsSEGuNh1DOCZYnKMFJVHvUug8DEM0I4Vc7FeZl7MTzEXy1F51LsECh/LgMgpDODZEs+ajRrAAkQW21d0n8i+GMepBlQDttQA1mUeHR0lyTzqXQI7iAaF04BXL18vCZqdAWGitwTN/FKMoKBHZ0C85uK1lyLzhuRTUJcB0lJiwIVw30xiQOos8NFOsS+fc/1SUrhx0f5aVlRUVKShGxG3VVRUDIInJxU71YyKdcApcpwqp6bQJMfbeuReggbBLzrcPgcUGxDf7Ai9+TGfb4OMj429vb1mHXK82YGCSsnxKqaG786+FksvmfgniTj0D47/BtWAasAjM8CFkvx3lnQe/yCN4rsYc1nPxsGPJvxy1EV/eaJ4kdNZshqwTQbw9BYpmKwGVAOqAQuyb64/c6mnGBRfagA/cnZ95Y3kR9HRcXt724jcngLFi+7PwmdhAGdufeBX49TX4z4ol8JLDeDrbympvxgUXw0oNIBz/VKynlL8A2pCifZGHIBsAAAAAElFTkSuQmCC";

    private void Profile()
    {
        profileWorkspace.EnsureCharactersLoaded();
        PageContent.Children.Add(profilePageView.GetOrCreate(
            () => new ProfilePageView(
                pageContext,
                profilePageViewModel,
                profileWorkspace.Preview,
                profileWorkspace.Selector)));
    }

    private void QueueProfilePreviewPreparation()
    {
        if (IsLoaded && !isClosing)
            profileWorkspace.Warmup();
    }
}
