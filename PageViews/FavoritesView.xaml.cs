
using PantryPal.Models;
using PantryPal.Services;
using PantryPal.Controls;

namespace PantryPal.PageViews;

// Displays saved recipes and opens their existing detail page.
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

    // Reloads saved favorites whenever this page becomes visible.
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

    // Opens the selected favorite with the current local pantry context for analysis.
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
