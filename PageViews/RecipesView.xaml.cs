using PantryPal.Models;
using PantryPal.Services;
using PantryPal.Controls;
using System.Net.Http;
using System.Text.Json;

namespace PantryPal.PageViews;

/// Shows SQL-ranked recipe matches and their lightweight AI complexity ratings,
/// then opens a selected recipe with its current pantry context.
public partial class RecipesView : ContentPage
{
    // reads the same pantry.json the pantry page saves
    private readonly PantryService pantry_service = new();

    // asks the api for recipes from the database
    private readonly RecipeApiService api_service;
    private readonly FavoriteService _favoriteService;

    // the pantry ingredient names that get searched
    private List<string> _ingredients = new List<string>();
    private bool _isSearching;
    private readonly HashSet<int> _animatedRecipeIds = [];

    public RecipesView(
        RecipeApiService apiService,
        FavoriteService favoriteService)
    {
        InitializeComponent();

        api_service = apiService;
        _favoriteService = favoriteService;
    }

    // runs every time this tab is shown, so ingredients added on the pantry page show up right away
    /// Refreshes the names from local storage whenever the tab becomes visible,
    /// so pantry edits are reflected before the next search.
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // gets just the name of every saved pantry item
        // Only ingredient names leave local storage; brand, price, and date stay on the device.
        _ingredients.Clear();
        foreach (PantryItem item in pantry_service.Load())
        {
            _ingredients.Add(item.Name);
        }

        if (_ingredients.Count == 0)
        {
            IngredientsLabel.Text = "Your pantry is empty, add ingredients on the pantry tab first.";
            FindButton.IsEnabled = false;
        }
        else
        {
            IngredientsLabel.Text = "Searching with " + string.Join(", ", _ingredients);
            FindButton.IsEnabled = true;
        }

        if (RecipeList.ItemsSource is IEnumerable<RecipeSearchResult> recipes)
        {
            // Get the updated list of favorites from favorite service
            var favorites = await _favoriteService.GetFavoritesAsync(); 
            var favoriteIds = favorites.Select(f => f.RecipeID).ToHashSet();

            foreach (var recipe in recipes)
            {
                // Setting IsFavorite automatically updates FavoriteStar in the UI
                recipe.IsFavorite = favoriteIds.Contains(recipe.RecipeID);
            }
        }
    }

    private async void OnFindClicked(object? sender, EventArgs e)
    {
        if (_isSearching)
        {
            return;
        }

        if (_ingredients.Count == 0)
        {
            StatusLabel.Text =
                "Your pantry is empty. Add ingredients on the My Pantry tab first.";
            return;
        }

        _isSearching = true;
        // turns the button off so it can't be pressed twice while searching
        FindButton.IsEnabled = false;
        FindButton.Text = "Searching...";
        StatusLabel.Text = "";
        RecipeList.IsVisible = false;
        SearchLoading.IsVisible = true;

        try
        {
            // This endpoint adds only compact difficulty ratings; the detail page
            // requests the more expensive full analysis after a card is opened.
            // The API resolves these pantry names, ranks SQL matches, and returns the recipe cards.
            RecipeRecommendationResponse result =
                await api_service.GetRecommendationsAsync(_ingredients);
            var recipes = result.Recipes;
            _animatedRecipeIds.Clear();
            // RecipeList is the CollectionView, so binding the response displays the returned cards.
            RecipeList.ItemsSource = recipes;

            if (recipes.Count == 0)
            {
                StatusLabel.Text =
                    "No matching recipes were found. Try adding more pantry ingredients.";
            }
            else
            {
                string searchStatus = result.ComplexityAvailable
                    ? $"Found {recipes.Count} matching recipes. Complexity ratings are AI-generated."
                    : string.IsNullOrWhiteSpace(result.ComplexityError)
                        ? "AI complexity is unavailable. Showing database matches."
                        : result.ComplexityError;

                try
                {
                    HashSet<int> favoriteIds = (await _favoriteService.GetFavoritesAsync())
                        .Select(recipe => recipe.RecipeID)
                        .ToHashSet();
                    foreach (RecipeSearchResult recipe in recipes)
                    {
                        recipe.IsFavorite = favoriteIds.Contains(recipe.RecipeID);
                    }

                    StatusLabel.Text = searchStatus;
                }
                catch (Exception)
                {
                    StatusLabel.Text =
                        $"{searchStatus} Saved favorites couldn't be loaded.";
                }
            }
        }
        catch (HttpRequestException exception) when (exception.StatusCode is not null)
        {
            RecipeList.ItemsSource = null;
            Console.Error.WriteLine(
                $"[PantryPal] Recipe request failed: {exception}");
            StatusLabel.Text =
                $"Recipe service returned HTTP {(int)exception.StatusCode.Value}. " +
                "See Terminal output for details.";
        }
        catch (HttpRequestException exception)
        {
            RecipeList.ItemsSource = null;
            Console.Error.WriteLine(
                $"[PantryPal] Recipe request could not reach the service: {exception}");
            StatusLabel.Text =
                "Couldn't connect to the recipe service. See Terminal output for details.";
        }
        catch (JsonException exception)
        {
            RecipeList.ItemsSource = null;
            Console.Error.WriteLine(
                $"[PantryPal] Recipe response could not be read: {exception}");
            StatusLabel.Text =
                "The recipe service returned data the app couldn't read. " +
                "See Terminal output for details.";
        }
        catch (InvalidDataException exception)
        {
            RecipeList.ItemsSource = null;
            Console.Error.WriteLine(
                $"[PantryPal] Recipe ingredient resolution failed: {exception}");
            StatusLabel.Text =
                "One or more pantry ingredients couldn't be matched. " +
                "See Terminal output for details.";
        }
        catch (Exception exception)
        {
            RecipeList.ItemsSource = null;
            Console.Error.WriteLine(
                $"[PantryPal] Unexpected error while loading recipes: {exception}");
            StatusLabel.Text =
                "Couldn't load recipes. See Terminal output for details.";
        }
        finally
        {
            SearchLoading.IsVisible = false;
            RecipeList.IsVisible = true;

            // Restore the controls regardless of whether the request succeeded.
            FindButton.Text = "Find recipes";
            FindButton.IsEnabled = _ingredients.Count > 0;
            _isSearching = false;
        }
    }

    private async void OnRecipeCardBindingContextChanged(
        object? sender,
        EventArgs e)
    {
        await AnimateRecipeCardIfNeededAsync(sender as VisualElement);
    }

    private async void OnRecipeCardLoaded(object? sender, EventArgs e)
    {
        await AnimateRecipeCardIfNeededAsync(sender as VisualElement);
    }

    private async Task AnimateRecipeCardIfNeededAsync(VisualElement? card)
    {
        if (card?.BindingContext is not RecipeSearchResult recipe ||
            card.Handler is null ||
            !_animatedRecipeIds.Add(recipe.RecipeID))
        {
            return;
        }

        await ViewAnimations.FadeSlideInAsync(card);
    }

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
            if (wasFavorite)
            {
                await _favoriteService.RemoveFavoriteAsync(recipe.RecipeID);
            }
            else
            {
                await _favoriteService.AddFavoriteAsync(recipe);
            }
        }
        catch (Exception)
        {
            recipe.IsFavorite = wasFavorite;
            StatusLabel.Text = "Couldn't update favorites. Please try again.";
        }
    }

    private async void OnRecipeTapped(object? sender, TappedEventArgs e)
    {
        // sender is the card that was tapped, its BindingContext is the recipe on that card
        // the ! tells c# sender is never null here
        var card = (Border)sender!;
        var recipe = (RecipeSearchResult)card.BindingContext;

        // Keep the pantry snapshot with the selected recipe for its personalized detail analysis.
        // PushAsync puts the recipe page on top of this one, its back button takes it off again
        await Navigation.PushAsync(new RecipeDetailView(
            recipe,
            api_service,
            _ingredients.ToList()));
    }
}
