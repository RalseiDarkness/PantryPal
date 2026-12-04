namespace PantryPal.Models;

// Client representation of the API's recommendation envelope, including
// per-recipe complexity availability and optional AI status fields.
public class RecipeRecommendationResponse
{
    // Canonical pantry names the API resolved for this search.
    public List<string> SelectedIngredients { get; set; } = new();

    // SQL-ranked matches; each recipe may have an optional AI difficulty rating.
    public List<RecipeSearchResult> Recipes { get; set; } = new();

    // Optional full-recommendation AI metadata; the initial SQL-backed response
    // may leave these fields unset while still returning recipe matches.
    public int? BestRecipeId { get; set; }
    public string? Recommendation { get; set; }
    public bool AiAvailable { get; set; }
    public string? AiError { get; set; }
    public bool ComplexityAvailable { get; set; }
    public string? ComplexityError { get; set; }
}
