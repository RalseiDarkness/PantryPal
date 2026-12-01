namespace PantryPal.Controls;

public static class ViewAnimations
{
    public static async Task FadeSlideInAsync(
        VisualElement view,
        uint duration = 220,
        double verticalOffset = 8)
    {
        if (!view.IsVisible || view.Handler is null)
        {
            return;
        }

        view.AbortAnimation("PantryPalFadeSlideIn");
        view.Opacity = 0;
        view.TranslationY = verticalOffset;
        await Task.WhenAll(
            view.FadeToAsync(1, duration, Easing.CubicOut),
            view.TranslateToAsync(0, 0, duration, Easing.CubicOut));
    }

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
