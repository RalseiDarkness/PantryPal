using PantryPal.Models;
using PantryPal.Services;
using PantryPal.Controls;
using System.Net.Http;
using System.Text.Json;

namespace PantryPal.PageViews;

// Shows SQL-ranked recipe matches and their lightweight AI complexity ratings,
// then opens a selected recipe with its current pantry context.
public partial class RecipesView : ContentPage
{
    // Reads the same local pantry file that the My Pantry page updates.
    private readonly PantryService pantry_service = new();

    // Retrieves recipe matches and full analysis from the API.
    private readonly RecipeApiService api_service;
    private readonly FavoriteService _favoriteService;

    // Snapshot of pantry names used for this search and the recipe detail request.
    private List<string> _ingredients = new List<string>();
    private bool _isSearching;
    private readonly HashSet<int> _animatedRecipeIds = [];

    // Connects the recipe, favorite, and pantry services to the page.
    public RecipesView(
        RecipeApiService apiService,
        FavoriteService favoriteService)
    {
        InitializeComponent();

        api_service = apiService;
        _favoriteService = favoriteService;
    }

    // Reloads pantry names from local storage and refreshes saved-favorite flags
    // whenever the tab appears; recipe searches send names through the API.
        protected override async void OnAppearing()
    {
        base.OnAppearing();

        // Only ingredient names leave local storage; other pantry details remain on the device.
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
            // Refresh the favorite flags so the visible recipe cards match saved data.
            var favorites = await _favoriteService.GetFavoritesAsync(); 
            var favoriteIds = favorites.Select(f => f.RecipeID).ToHashSet();

            foreach (var recipe in recipes)
            {
                recipe.IsFavorite = favoriteIds.Contains(recipe.RecipeID);
            }
        }
    }

    // Loads matching recipes and their favorite state without blocking the UI.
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
        // Prevent duplicate requests while this asynchronous search is in progress.
        FindButton.IsEnabled = false;
        FindButton.Text = "Searching...";
        StatusLabel.Text = "";
        RecipeList.IsVisible = false;
        SearchLoading.IsVisible = true;

        try
        {
            // The API resolves these local pantry names, ranks SQL matches, and
            // adds only compact difficulty ratings. Full analysis is deferred
            // until a card is opened to avoid delaying the list for every recipe.
            RecipeRecommendationResponse result =
                await api_service.GetRecommendationsAsync(_ingredients);
            var recipes = result.Recipes;
            _animatedRecipeIds.Clear();
            // Updating the CollectionView source displays the API response as recipe cards.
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

    // Animates a result card when it receives a recipe binding.
    private async void OnRecipeCardBindingContextChanged(
        object? sender,
        EventArgs e)
    {
        await AnimateRecipeCardIfNeededAsync(sender as VisualElement);
    }

    // Animates a result card when it enters the visual tree.
    private async void OnRecipeCardLoaded(object? sender, EventArgs e)
    {
        await AnimateRecipeCardIfNeededAsync(sender as VisualElement);
    }

    // Plays the entrance animation once for each recipe result.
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

    // Toggles the selected recipe's favorite state and persists the change.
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

    // Pushes the selected model onto the navigation stack and passes a copy of
    // the search pantry context so detail analysis uses the same ingredients.
    private async void OnRecipeTapped(object? sender, TappedEventArgs e)
    {
        // The tapped card's binding context contains the selected recipe.
        var card = (Border)sender!;
        var recipe = (RecipeSearchResult)card.BindingContext;

        // Pass a pantry snapshot so detail analysis uses the same ingredients as this search.
        await Navigation.PushAsync(new RecipeDetailView(
            recipe,
            api_service,
            _ingredients.ToList()));
    }
}
