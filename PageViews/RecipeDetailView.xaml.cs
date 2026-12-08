using System.Text.Json;
using PantryPal.Models;
using System;
using PantryPal.Controls;
using PantryPal.Services;

namespace PantryPal.PageViews;

// the page for one recipe, shows the recipe right away
// then asks the ai for more details and adds them when they arrive
public partial class RecipeDetailView : ContentPage
{
    // the recipe on this page, it gets replaced when the ai answer comes back
    private RecipeSearchResult _recipe;

    // talks to the api for the ai analysis
    private readonly RecipeApiService _apiService;

    // the pantry names, sent to the ai so it knows what you have
    private readonly List<string> _pantryIngredients;

    // so the ai is only asked once, and the page only animates once
    private bool _analysisRequested;
    private bool _recipeContentAnimated;

    // runs when the page is made, the recipes page hands in the recipe it tapped
    public RecipeDetailView(
        RecipeSearchResult recipe,
        RecipeApiService apiService,
        List<string> pantryIngredients)
    {
        InitializeComponent();
        _recipe = recipe;
        _apiService = apiService;
        _pantryIngredients = pantryIngredients;
        BindingContext = recipe; // every {Binding} on this page reads from this recipe

        // hide the you have and you need sections when their list is empty
        if(_recipe.MatchingIngredients.Count == 0)
        {
            IngredientsMatching.IsVisible = false;
        }

        if(_recipe.MissingIngredients.Count == 0)
        {
            IngredientsMissing.IsVisible = false;
        }

        // only show the show more button if there's something to show
        AnalysisExpandButton.IsVisible = _recipe.HasExpandableAnalysis;
    }

    // runs when the page shows, asks the ai for the full analysis
    // the recipe is already on screen, so if the ai fails you can still read it
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // this also runs when coming back from the cooking steps page, so only ask once
        if (_analysisRequested)
        {
            return;
        }

        _analysisRequested = true;
        if (_pantryIngredients.Count == 0)
        {
            // empty pantry, nothing for the ai to compare with, so skip it
            return;
        }

        // show the loading box while the ai works
        AnalysisLoading.IsVisible = true;
        AnalysisStatus.IsVisible = false;

        try
        {
            // get the recipe back with the ai parts filled in, then point the page at it
            _recipe = await _apiService.GetRecipeAnalysisAsync(
                _recipe.RecipeID,
                _pantryIngredients);
            BindingContext = _recipe;

            // start with the extra details closed
            AnalysisDetails.IsVisible = false;
            AnalysisExpandButton.Text = "Show more";
            AnalysisExpandButton.IsVisible = _recipe.HasExpandableAnalysis;
            AnalysisLoading.IsVisible = false;
            if (HasAnalysisPreviewOrDetails())
            {
                await ViewAnimations.FadeSlideInAsync(AnalysisContent);
            }
        }
        // the ai failed, keep the recipe on screen and show a short message
        catch (Exception exception) when (
            exception is HttpRequestException or
                JsonException or
                OperationCanceledException or
                InvalidDataException)
        {
            AnalysisStatus.Text =
                "AI analysis is unavailable. You can still view the recipe information.";
            AnalysisStatus.IsVisible = true;
        }
        finally
        {
            AnalysisLoading.IsVisible = false;
        }
    }

    // runs once the page is on screen, fades in the recipe and its picture
    private async void OnRecipeContentLoaded(object? sender, EventArgs e)
    {
        if (_recipeContentAnimated)
        {
            return;
        }

        _recipeContentAnimated = true;
        await ViewAnimations.FadeSlideInAsync(RecipeContent, verticalOffset: 5);
        await ViewAnimations.FadeScaleInAsync(RecipeImageContainer);

        // with an empty pantry the ai isn't asked, so fade in any analysis the recipe already had
        if (_pantryIngredients.Count == 0 && HasAnalysisPreviewOrDetails())
        {
            await ViewAnimations.FadeSlideInAsync(AnalysisContent);
        }
    }

    // true if the recipe has any ai text to show
    private bool HasAnalysisPreviewOrDetails()
    {
        return _recipe.HasWhyItMatches ||
            _recipe.HasMatchAssessment ||
            _recipe.HasExpandableAnalysis;
    }

    // runs when show more or show less is pressed, opens or closes the extra details
    private void OnToggleAnalysisClicked(object? sender, EventArgs e)
    {
        AnalysisDetails.IsVisible = !AnalysisDetails.IsVisible;
        AnalysisExpandButton.Text = AnalysisDetails.IsVisible
            ? "Show less"
            : "Show more";
    }

    // PopAsync takes this page off the top and shows the recipes page again
    private async void OnBackClicked(object? sender, EventArgs e)
    {
        await Navigation.PopAsync();
    }

    // opens the original recipe website in the browser, if there is one
    private async void OnOpenSourceClicked(object? sender, EventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_recipe.SourceUrl))
        {
            await Launcher.OpenAsync(_recipe.SourceUrl);
        }
    }

    // opens the cooking steps page, the recipe already has its steps so no api call is needed
    private async void OnCookAlongClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new CookingStepsView(_recipe));
    }
}
