
using PantryPal.Models;
using PantryPal.Services;
using PantryPal.Controls;

namespace PantryPal.PageViews;

// Loads saved favorites from local storage and opens the shared detail flow
// when a user selects one; favorites do not require a separate API catalog.
public partial class FavoritesView : ContentPage
{
    private readonly FavoriteService _favoriteService;
    private readonly RecipeApiService _apiService;
    private readonly PantryService _pantryService = new();
    private readonly HashSet<int> _animatedFavoriteIds = [];

    // Supplies favorite storage and recipe API access to this page.
    public FavoritesView(
        FavoriteService favoriteService,
        RecipeApiService apiService)
    {
        InitializeComponent();

        _favoriteService = favoriteService;
        _apiService = apiService;
    }

    // Reloads the device-local favorite snapshots whenever this tab appears.
    // The recipe API is contacted only if the user opens a favorite's details.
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
        catch (Exception)
        {
            FavoriteList.ItemsSource = null;

            await DisplayAlertAsync(
                "Error",
                "Couldn't load your saved recipes. Please try again.",
                "OK");
        }
    }

    // Removes the selected recipe and restores its previous state if saving fails.
    private async void OnFavoriteClicked(object? sender, EventArgs e)
    {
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
        catch (Exception)
        {
            recipe.IsFavorite = wasFavorite;
        }

        OnAppearing();
    }

    // Checks whether a newly bound favorite card needs its one-time entrance animation.
    private async void OnFavoriteCardBindingContextChanged(
        object? sender,
        EventArgs e)
    {
        await AnimateFavoriteCardIfNeededAsync(sender as VisualElement);
    }

    // Checks whether a loaded favorite card needs its one-time entrance animation.
    private async void OnFavoriteCardLoaded(object? sender, EventArgs e)
    {
        await AnimateFavoriteCardIfNeededAsync(sender as VisualElement);
    }

    // Animates each favorite recipe once after the list is loaded.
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

    // Favorites retain recipe data, not a pantry snapshot. Read the current local
    // pantry so the shared detail page can request analysis for today's ingredients.
    private async void OnRecipeTapped(
        object? sender,
        TappedEventArgs e)
    {
        if (sender is not Border card ||
            card.BindingContext is not RecipeSearchResult recipe)
        {
            return;
        }

        List<string> ingredients = _pantryService.Load()
            .Select(item => item.Name)
            .ToList();

        await Navigation.PushAsync(
            new RecipeDetailView(
                recipe,
                _apiService,
                ingredients));
    }
}
