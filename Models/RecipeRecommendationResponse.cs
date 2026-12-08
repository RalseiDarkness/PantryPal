namespace PantryPal.Models;

// what the api sends back when you press find recipes
// the recipes plus a few notes about whether the ai worked
public class RecipeRecommendationResponse
{
    // the pantry names the api actually searched with
    public List<string> SelectedIngredients { get; set; } = new();

    // the matching recipes, best first
    public List<RecipeSearchResult> Recipes { get; set; } = new();

    // extra ai fields, they can be empty and the recipes still show
    public int? BestRecipeId { get; set; }
    public string? Recommendation { get; set; }
    public bool AiAvailable { get; set; }
    public string? AiError { get; set; }

    // whether the ai difficulty ratings worked, and the error if they didn't
    public bool ComplexityAvailable { get; set; }
    public string? ComplexityError { get; set; }
}
