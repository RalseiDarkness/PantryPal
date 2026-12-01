using System.Text.Json.Serialization;

namespace PantryPal.Models;

/// Ingredient autocomplete result returned by PantryPal.Api.
public sealed class IngredientSuggestion
{
    public string IngredientName { get; set; } = string.Empty;

    [JsonPropertyName("ingredientIDs")]
    public List<int> IngredientIds { get; set; } = [];

    public string? ImageURL { get; set; }
}
