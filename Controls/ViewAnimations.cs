namespace PantryPal.Controls;

// small fade in animations shared by the cards on every page
public static class ViewAnimations
{
    // fades in while sliding up a little
    // duration is in milliseconds, verticalOffset is how far down it starts
    public static async Task FadeSlideInAsync(
        VisualElement view,
        uint duration = 220,
        double verticalOffset = 8)
    {
        // skip it if the view is hidden or not on screen yet
        if (!view.IsVisible || view.Handler is null)
        {
            return;
        }

        // stop any old animation, start invisible and lower, then fade and slide at the same time
        view.AbortAnimation("PantryPalFadeSlideIn");
        view.Opacity = 0;
        view.TranslationY = verticalOffset;
        await Task.WhenAll(
            view.FadeToAsync(1, duration, Easing.CubicOut),
            view.TranslateToAsync(0, 0, duration, Easing.CubicOut));
    }

    // fades in while growing from a bit smaller to full size
    public static async Task FadeScaleInAsync(
        VisualElement view,
        uint duration = 240,
        double initialScale = 0.97)
    {
        if (!view.IsVisible || view.Handler is null)
        {
            return;
        }

        view.AbortAnimation("PantryPalFadeScaleIn");
        view.Opacity = 0;
        view.Scale = initialScale;
        await Task.WhenAll(
            view.FadeToAsync(1, duration, Easing.CubicOut),
            view.ScaleToAsync(1, duration, Easing.CubicOut));
    }

    // the star pops, it grows big then bounces back to normal size
    public static async Task PopAsync(VisualElement view)
    {
        await view.ScaleToAsync(1.5, 120, Easing.CubicOut);
        await view.ScaleToAsync(1, 180, Easing.SpringOut);
    }

    // the card squishes a tiny bit when you tap it, like a real button being pressed
    public static async Task PressAsync(VisualElement view)
    {
        await view.ScaleToAsync(0.96, 70, Easing.CubicOut);
        await view.ScaleToAsync(1, 90, Easing.CubicOut);
    }

    // the mouse moved onto a card, it grows a tiny bit
    public static async Task HoverInAsync(VisualElement view)
    {
        await view.ScaleToAsync(1.03, 120, Easing.CubicOut);
    }

    // the mouse left the card, it goes back to normal size
    public static async Task HoverOutAsync(VisualElement view)
    {
        await view.ScaleToAsync(1, 120, Easing.CubicOut);
    }

    // just fades in, used for pictures once they finish downloading
    public static async Task FadeInAsync(
        VisualElement view,
        uint duration = 180)
    {
        if (view.Handler is null)
        {
            return;
        }

        view.AbortAnimation("PantryPalFadeIn");
        view.Opacity = 0;
        await view.FadeToAsync(1, duration, Easing.CubicOut);
    }
}
