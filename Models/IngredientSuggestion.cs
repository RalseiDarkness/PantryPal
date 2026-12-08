using System.Text.Json.Serialization;

namespace PantryPal.Models;

// one suggestion from the api while typing in the pantry box
public sealed class IngredientSuggestion
{
    public string IngredientName { get; set; } = string.Empty;

    // the database id numbers for this name, JsonPropertyName matches the api's spelling
    [JsonPropertyName("ingredientIDs")]
    public List<int> IngredientIds { get; set; } = [];

    // a picture of the ingredient, can be empty
    public string? ImageURL { get; set; }
}
