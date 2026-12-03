namespace PantryPal.Controls;

// Provides short entrance animations shared by recipe and pantry cards.
public static class ViewAnimations
{
    // Fades a visible view in while moving it upward from a small offset.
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

    // Fades and scales a visible view to its normal size for a subtle entrance.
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

    // Fades a handled view in without changing its position or size.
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
