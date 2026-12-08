using System.Globalization;
using System.Text.Json.Serialization;

namespace PantryPal.Models;

// one suggestion from the api while typing in the pantry box
public sealed class IngredientSuggestion
{
    public string IngredientName { get; set; } = string.Empty;

    // the name with a capital at the start of each word, only for the suggestion list on screen
    [JsonIgnore]
    public string DisplayName
    {
        get { return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(IngredientName); }
    }

    // the database id numbers for this name, JsonPropertyName matches the api's spelling
    [JsonPropertyName("ingredientIDs")]
    public List<int> IngredientIds { get; set; } = [];

    // a picture of the ingredient, can be empty
    public string? ImageURL { get; set; }
}
