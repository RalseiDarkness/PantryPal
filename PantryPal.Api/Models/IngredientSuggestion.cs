using System.Text.Json.Serialization;

namespace PantryPal.Api.Models;

/// Autocomplete result for a canonical ingredient name, including every database
/// ID that shares that displayed name and its optional image URL.
/// <param name="IngredientName">The canonical display name.</param>
/// <param name="IngredientIDs">Matching database IDs, serialized under the legacy API field name.</param>
/// <param name="ImageURL">Optional image URL for the ingredient.</param>
public sealed record IngredientSuggestion(
    string IngredientName,
    [property: JsonPropertyName("ingredientIDs")] IReadOnlyList<int> IngredientIDs,
    [property: JsonPropertyName("imageURL")] string? ImageURL = null);
