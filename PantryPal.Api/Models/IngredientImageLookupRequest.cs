namespace PantryPal.Api.Models;

/// Ingredient names for which the API should return any stored image URLs.
public sealed class IngredientImageLookupRequest
{
    public List<string>? IngredientNames { get; set; } = [];
}
