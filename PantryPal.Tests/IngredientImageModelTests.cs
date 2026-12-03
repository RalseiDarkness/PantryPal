using System.Text.Json;
using PantryPal.Models;

namespace PantryPal.Tests;

// Verifies image URLs deserialize from the API and are limited to supported web schemes.
public class IngredientImageModelTests
{
    // Confirms the API's JSON field names map to the ingredient suggestion model.
    [Fact]
    public void IngredientSuggestion_DeserializesImageUrlFromApi()
    {
        const string json = """
            {
              "ingredientName":"Tomato",
              "ingredientIDs":[12],
              "imageURL":"https://example.test/tomato.png"
            }
            """;

        var suggestion = JsonSerializer.Deserialize<IngredientSuggestion>(
            json,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(suggestion);
        Assert.Equal("Tomato", suggestion.IngredientName);
        Assert.Equal([12], suggestion.IngredientIds);
        Assert.Equal("https://example.test/tomato.png", suggestion.ImageURL);
    }

    // Rejects missing, malformed, and local-file image URLs while allowing HTTP and HTTPS.
    [Theory]
    [InlineData("https://example.test/tomato.png", true)]
    [InlineData("http://example.test/tomato.png", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("not a URL", false)]
    [InlineData("file:///tmp/tomato.png", false)]
    public void PantryItem_HasValidImageURL_OnlyAcceptsHttpUrls(
        string? imageURL,
        bool expected)
    {
        var item = new PantryItem { ImageURL = imageURL };

        Assert.Equal(expected, item.HasValidImageURL);
    }
}
