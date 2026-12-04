using System.Text.Json;
using PantryPal.Models;
using System;
using PantryPal.Controls;
using PantryPal.Services;

namespace PantryPal.PageViews;

// Displays SQL recipe details immediately, then loads pantry-specific AI analysis
// when the page first appears.
public partial class RecipeDetailView : ContentPage
{
    // Holds the recipe displayed here and updated by the analysis response.
    private RecipeSearchResult _recipe;
    private readonly RecipeApiService _apiService;
    private readonly List<string> _pantryIngredients;
    private bool _analysisRequested;
    private bool _recipeContentAnimated;

    // Binds the already-loaded SQL recipe immediately, then retains the API
    // service and pantry snapshot for the optional detail-analysis request.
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

        if(_recipe.MatchingIngredients.Count == 0)
        {
            IngredientsMatching.IsVisible = false;
        }

        if(_recipe.MissingIngredients.Count == 0)
        {
            IngredientsMissing.IsVisible = false;
        }

        AnalysisExpandButton.IsVisible = _recipe.HasExpandableAnalysis;
    }

    // Requests full AI analysis once when the detail page opens. The base SQL
    // recipe remains bound while the API works, so analysis is an enhancement
    // rather than a requirement for viewing the recipe.
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        // Avoid regenerating analysis if this page reappears after opening the
        // cooking guide; the API also caches successful analyses by pantry context.
        if (_analysisRequested)
        {
            return;
        }

        _analysisRequested = true;
        if (_pantryIngredients.Count == 0)
        {
            // Saved recipe data remains viewable when analysis has no pantry context.
            return;
        }

        AnalysisLoading.IsVisible = true;
        AnalysisStatus.IsVisible = false;

        try
        {
            _recipe = await _apiService.GetRecipeAnalysisAsync(
                _recipe.RecipeID,
                _pantryIngredients);
            BindingContext = _recipe;
            AnalysisDetails.IsVisible = false;
            AnalysisExpandButton.Text = "Show more";
            AnalysisExpandButton.IsVisible = _recipe.HasExpandableAnalysis;
            AnalysisLoading.IsVisible = false;
            if (HasAnalysisPreviewOrDetails())
            {
                await ViewAnimations.FadeSlideInAsync(AnalysisContent);
            }
        }
        // Keep the SQL recipe visible if the optional on-demand AI request fails.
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

    // Reveals the recipe content and image after the page has entered the visual tree.
    private async void OnRecipeContentLoaded(object? sender, EventArgs e)
    {
        if (_recipeContentAnimated)
        {
            return;
        }

        _recipeContentAnimated = true;
        await ViewAnimations.FadeSlideInAsync(RecipeContent, verticalOffset: 5);
        await ViewAnimations.FadeScaleInAsync(RecipeImageContainer);

        if (_pantryIngredients.Count == 0 && HasAnalysisPreviewOrDetails())
        {
            await ViewAnimations.FadeSlideInAsync(AnalysisContent);
        }
    }

    // Determines whether any preview or expandable analysis content is available.
    private bool HasAnalysisPreviewOrDetails()
    {
        return _recipe.HasWhyItMatches ||
            _recipe.HasMatchAssessment ||
            _recipe.HasExpandableAnalysis;
    }

    // Expands or collapses the analysis already loaded on this page without another request.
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

    // Opens the recipe source only when its URL is available.
    private async void OnOpenSourceClicked(object? sender, EventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_recipe.SourceUrl))
        {
            await Launcher.OpenAsync(_recipe.SourceUrl);
        }
    }

    // Reuses this recipe's instructions in the cooking guide; no second recipe
    // lookup is needed because the detail model already contains them.
    private async void OnCookAlongClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new CookingStepsView(_recipe));
    }
}
