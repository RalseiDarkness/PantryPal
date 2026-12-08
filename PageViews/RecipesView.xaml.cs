using PantryPal.Models;
using PantryPal.Services;
using PantryPal.Controls;
using System.Net.Http;
using System.Text.Json;

namespace PantryPal.PageViews;

// the find recipes page, searches with your saved pantry and shows recipe cards
// tapping a card opens the recipe detail page
public partial class RecipesView : ContentPage
{
    // reads the same pantry file the my pantry page saves
    private readonly PantryService pantry_service = new();

    // talks to the api for recipes
    private readonly RecipeApiService api_service;

    // saves and loads favorite recipes
    private readonly FavoriteService _favoriteService;

    // the pantry names used for the search
    private List<string> _ingredients = new List<string>();

    // true while a search is running, so pressing the button twice does nothing
    private bool _isSearching;

    // the pantry names from the last search that worked, so the tab knows when to search again
    private string _lastSearchedPantry = "";

    // recipes whose card already animated, so each card only animates once
    private readonly HashSet<int> _animatedRecipeIds = [];

    // runs once when the page is made, MauiProgram hands in the services
    public RecipesView(
        RecipeApiService apiService,
        FavoriteService favoriteService)
    {
        InitializeComponent();

        api_service = apiService;
        _favoriteService = favoriteService;
    }

    // runs every time the tab opens
    // reloads the pantry names, since they may have changed on the pantry tab
        protected override async void OnAppearing()
    {
        base.OnAppearing();

        // only the names are used, brand price and date stay on the device
        // the plain names go to the api, the start case names are only shown on screen
        _ingredients.Clear();
        var displayNames = new List<string>();
        foreach (PantryItem item in pantry_service.Load())
        {
            _ingredients.Add(item.Name);
            displayNames.Add(item.DisplayName);
        }

        // empty pantry, turn the button off and say why
        if (_ingredients.Count == 0)
        {
            IngredientsLabel.Text = "Your pantry is empty, add ingredients on the pantry tab first.";
            FindButton.IsEnabled = false;
        }
        else
        {
            IngredientsLabel.Text = "Searching with " + string.Join(", ", displayNames);
            FindButton.IsEnabled = true;
        }

        // search on its own when the pantry is different from the last search
        // coming back from a recipe keeps the same cards, so you don't wait again
        string pantryNow = string.Join(",", _ingredients);
        if (_ingredients.Count > 0 && pantryNow != _lastSearchedPantry)
        {
            await SearchAsync();
            return;
        }

        if (RecipeList.ItemsSource is IEnumerable<RecipeSearchResult> recipes)
        {
            // if cards are showing, update their stars in case favorites changed on another tab
            var favorites = await _favoriteService.GetFavoritesAsync();
            var favoriteIds = favorites.Select(f => f.RecipeID).ToHashSet();

            foreach (var recipe in recipes)
            {
                recipe.IsFavorite = favoriteIds.Contains(recipe.RecipeID);
            }
        }
    }

    // the find recipes button still works, it searches again right away
    private async void OnFindClicked(object? sender, EventArgs e)
    {
        await SearchAsync();
    }

    // asks the api for recipes and shows the cards
    private async Task SearchAsync()
    {
        // already searching, or nothing to search with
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

        // turn the button off and show the loading cards while we wait
        _isSearching = true;
        FindButton.IsEnabled = false;
        FindButton.Text = "Searching...";
        StatusLabel.Text = "";
        RecipeList.IsVisible = false;
        SearchLoading.IsVisible = true;

        try
        {
            // ask the api for the best matches, each with a quick ai difficulty rating
            RecipeRecommendationResponse result =
                await api_service.GetRecommendationsAsync(_ingredients);
            // recipes you can make right now go first, then the ones missing the fewest things
            var recipes = RecipeSearchResult.SortByEasiestToMake(result.Recipes);
            _animatedRecipeIds.Clear();

            // remember which pantry these results are for
            _lastSearchedPantry = string.Join(",", _ingredients);

            // giving the list to ItemsSource makes one card per recipe
            RecipeList.ItemsSource = recipes;

            // pick the message under the button
            if (recipes.Count == 0)
            {
                StatusLabel.Text =
                    "No matching recipes were found. Try adding more pantry ingredients.";
            }
            else
            {
                // how many you can make, then a note about the ai difficulty ratings
                string aiNote;
                if (result.ComplexityAvailable)
                {
                    aiNote = "Complexity ratings are AI-generated.";
                }
                else if (string.IsNullOrWhiteSpace(result.ComplexityError))
                {
                    aiNote = "AI complexity is unavailable.";
                }
                else
                {
                    aiNote = result.ComplexityError;
                }

                string searchStatus = MakeableSummary(recipes) + " " + aiNote;

                // fill in the stars for recipes that are already favorites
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
        // each catch below is a different kind of problem with its own message
        // the full error is printed to the terminal so we can debug it
        // the api answered with an error code
        catch (HttpRequestException exception) when (exception.StatusCode is not null)
        {
            RecipeList.ItemsSource = null;
            Console.Error.WriteLine(
                $"[PantryPal] Recipe request failed: {exception}");
            StatusLabel.Text =
                $"Recipe service returned HTTP {(int)exception.StatusCode.Value}. " +
                "See Terminal output for details.";
        }
        // couldn't reach the api at all
        catch (HttpRequestException exception)
        {
            RecipeList.ItemsSource = null;
            Console.Error.WriteLine(
                $"[PantryPal] Recipe request could not reach the service: {exception}");
            StatusLabel.Text =
                "Couldn't connect to the recipe service. See Terminal output for details.";
        }
        // the api sent back json we couldn't read
        catch (JsonException exception)
        {
            RecipeList.ItemsSource = null;
            Console.Error.WriteLine(
                $"[PantryPal] Recipe response could not be read: {exception}");
            StatusLabel.Text =
                "The recipe service returned data the app couldn't read. " +
                "See Terminal output for details.";
        }
        // a pantry name had no exact match in the database
        catch (InvalidDataException exception)
        {
            RecipeList.ItemsSource = null;
            Console.Error.WriteLine(
                $"[PantryPal] Recipe ingredient resolution failed: {exception}");
            StatusLabel.Text =
                "One or more pantry ingredients couldn't be matched. " +
                "See Terminal output for details.";
        }
        // anything else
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

            // finally always runs, worked or not, so put the button back
            FindButton.Text = "Find recipes";
            FindButton.IsEnabled = _ingredients.Count > 0;
            _isSearching = false;
        }
    }

    // the short line under the button, like "2 recipes you can make now, 4 need 3 things or less."
    private static string MakeableSummary(List<RecipeSearchResult> recipes)
    {
        // count the recipes with nothing missing, and the ones missing 1 to 3 things
        int readyCount = 0;
        int closeCount = 0;
        foreach (RecipeSearchResult recipe in recipes)
        {
            int missing = recipe.MissingIngredients.Count;
            if (missing == 0)
            {
                readyCount++;
            }
            else if (missing <= 3)
            {
                closeCount++;
            }
        }

        if (readyCount == 0 && closeCount == 0)
        {
            return "Nothing is close yet, add a few more pantry items to unlock more recipes.";
        }

        return readyCount + " you can make now, " + closeCount + " need 3 things or less.";
    }

    // these two run when a card gets its recipe or shows up on screen
    // both try the animation because either one can happen last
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

    // slides in a card the first time its recipe shows up
    private async Task AnimateRecipeCardIfNeededAsync(VisualElement? card)
    {
        // Add gives false if the id was already there, meaning it already animated
        if (card?.BindingContext is not RecipeSearchResult recipe ||
            card.Handler is null ||
            !_animatedRecipeIds.Add(recipe.RecipeID))
        {
            return;
        }

        await ViewAnimations.FadeSlideInAsync(card);
    }

    // runs when a star is tapped, flips the favorite on or off and saves it
    private async void OnFavoriteClicked(object? sender, EventArgs e)
    {
        // the star's BindingContext is the recipe on that card
        if (sender is not ImageButton button ||
            button.BindingContext is not RecipeSearchResult recipe)
        {
            return;
        }

        // flip the star right away so it feels quick, then save
        bool wasFavorite = recipe.IsFavorite;
        recipe.IsFavorite = !wasFavorite;

        // the star pops, the _ = means don't wait for it, so saving starts right away
        _ = ViewAnimations.PopAsync(button);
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
        // saving failed, so put the star back how it was
        catch (Exception)
        {
            recipe.IsFavorite = wasFavorite;
            StatusLabel.Text = "Couldn't update favorites. Please try again.";
        }
    }

    // runs when a card is tapped, opens the detail page for that recipe
    private async void OnRecipeTapped(object? sender, TappedEventArgs e)
    {
        // sender is the card, its BindingContext is the recipe on it
        var card = (Border)sender!;
        var recipe = (RecipeSearchResult)card.BindingContext;

        // the card squishes a little before the page opens
        await ViewAnimations.PressAsync(card);

        // PushAsync opens the page on top, ToList makes a copy of the pantry names for it
        await Navigation.PushAsync(new RecipeDetailView(
            recipe,
            api_service,
            _ingredients.ToList()));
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
