
using PantryPal.Models;
using PantryPal.Services;
using PantryPal.Controls;

namespace PantryPal.PageViews;

// the favorites page, shows recipes you starred
// they're saved on the device so this page works without the api
public partial class FavoritesView : ContentPage
{
    // saves and loads favorites
    private readonly FavoriteService _favoriteService;

    // passed along to the detail page for the ai analysis
    private readonly RecipeApiService _apiService;

    // reads the pantry so the detail page knows what you have
    private readonly PantryService _pantryService = new();

    // favorites whose card already animated, so each one only animates once
    private readonly HashSet<int> _animatedFavoriteIds = [];

    // runs once when the page is made, MauiProgram hands in the services
    public FavoritesView(
        FavoriteService favoriteService,
        RecipeApiService apiService)
    {
        InitializeComponent();

        _favoriteService = favoriteService;
        _apiService = apiService;
    }

    // runs every time the tab opens, reloads the favorites from the file
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        try
        {
            List<RecipeSearchResult> favorites =
                await _favoriteService.GetFavoritesAsync();

            _animatedFavoriteIds.Clear();
            FavoriteList.ItemsSource = favorites;
        }
        // the file couldn't be read, show a popup
        catch (Exception)
        {
            FavoriteList.ItemsSource = null;

            await DisplayAlertAsync(
                "Error",
                "Couldn't load your saved recipes. Please try again.",
                "OK");
        }
    }

    // runs when a star is tapped, takes the recipe out of favorites
    private async void OnFavoriteClicked(object? sender, EventArgs e)
    {
        // the star's BindingContext is the recipe on that card
        if (sender is not ImageButton button ||
            button.BindingContext is not RecipeSearchResult recipe)
        {
            return;
        }

        bool wasFavorite = recipe.IsFavorite;
        recipe.IsFavorite = !wasFavorite;
        try
        {
            await _favoriteService.RemoveFavoriteAsync(recipe.RecipeID);
        }
        // saving failed, put the star back
        catch (Exception)
        {
            recipe.IsFavorite = wasFavorite;
        }

        // the star pops, then the card fades away before the list reloads
        // star is inside the inner grid, inside the border, inside the outer grid that holds the whole card
        await ViewAnimations.PopAsync(button);
        if (button.Parent?.Parent?.Parent is VisualElement card)
        {
            await card.FadeToAsync(0, 200, Easing.CubicIn);
        }

        // reload the list so the removed recipe disappears
        OnAppearing();
    }

    // these two run when a card gets its recipe or shows up on screen
    // both try the animation because either one can happen last
    private async void OnFavoriteCardBindingContextChanged(
        object? sender,
        EventArgs e)
    {
        await AnimateFavoriteCardIfNeededAsync(sender as VisualElement);
    }

    private async void OnFavoriteCardLoaded(object? sender, EventArgs e)
    {
        await AnimateFavoriteCardIfNeededAsync(sender as VisualElement);
    }

    // slides in a card the first time its recipe shows up
    private async Task AnimateFavoriteCardIfNeededAsync(VisualElement? card)
    {
        if (card?.BindingContext is not RecipeSearchResult recipe ||
            card.Handler is null ||
            !_animatedFavoriteIds.Add(recipe.RecipeID))
        {
            return;
        }

        await ViewAnimations.FadeSlideInAsync(card);
    }

    // runs when a card is tapped, opens the same detail page the recipes tab uses
    // it reads the pantry now so the ai compares with what you have today
    private async void OnRecipeTapped(
        object? sender,
        TappedEventArgs e)
    {
        if (sender is not Border card ||
            card.BindingContext is not RecipeSearchResult recipe)
        {
            return;
        }

        // the card squishes a little before the page opens
        await ViewAnimations.PressAsync(card);

        List<string> ingredients = _pantryService.Load()
            .Select(item => item.Name)
            .ToList();

        await Navigation.PushAsync(
            new RecipeDetailView(
                recipe,
                _apiService,
                ingredients));
    }

    // the mouse moved onto a card, it grows a tiny bit
    private async void OnCardPointerEntered(object? sender, PointerEventArgs e)
    {
        if (sender is Border card)
        {
            await ViewAnimations.HoverInAsync(card);
        }
    }

    // the mouse left the card, it shrinks back to normal
    private async void OnCardPointerExited(object? sender, PointerEventArgs e)
    {
        if (sender is Border card)
        {
            await ViewAnimations.HoverOutAsync(card);
        }
    }
}
