using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using PantryPal.Models;

namespace PantryPal.Services;

// talks to the PantryPal.Api website, the api is what reads the azure database
// the app never connects to the database itself, so no passwords or keys live in the app
public class RecipeApiService
{
    // HttpClient sends web requests, one is shared by the whole app
    // Leaves time for the database and the separate AI research and analysis requests.
    private static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };
    private readonly Uri _apiBaseAddress;
    private readonly ILogger<RecipeApiService> _logger;

    /// Creates the client using the platform-selected API base address.
    public RecipeApiService(
        Uri apiBaseAddress,
        ILogger<RecipeApiService> logger)
    {
        _apiBaseAddress = apiBaseAddress;
        _logger = logger;
    }

    // asks the database for ingredient names that match what was typed
    public async Task<List<IngredientSuggestion>> SearchIngredientsAsync(string text)
    {
        // EscapeDataString makes spaces and symbols safe to put in a web address
        var url = new Uri(
            _apiBaseAddress,
            "api/ingredients/search?query=" + Uri.EscapeDataString(text));

        return await Client.GetFromJsonAsync<List<IngredientSuggestion>>(url) ?? [];
    }

    /// Gets optional image URLs for local pantry items in one API request.
    public async Task<Dictionary<string, string?>> GetIngredientImageUrlsAsync(
        IEnumerable<string> ingredientNames)
    {
        var names = ingredientNames
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (names.Count == 0)
        {
            return new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        }

        var url = new Uri(_apiBaseAddress, "api/ingredients/images");
        using var response = await Client.PostAsJsonAsync(
            url,
            new IngredientImageLookupRequest { IngredientNames = names });

        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync();
            throw new HttpRequestException(
                $"Ingredient image lookup failed ({(int)response.StatusCode}): " +
                detail,
                null,
                response.StatusCode);
        }

        return await response.Content.ReadFromJsonAsync<Dictionary<string, string?>>()
            ?? throw new InvalidDataException(
                "The ingredient image lookup response was empty.");
    }

    // finds recipes that use these ingredient names, the api puts the best matches first
    public async Task<List<RecipeSearchResult>> FindRecipesAsync(List<string> ingredientNames)
    {
        var url = new Uri(_apiBaseAddress, "api/recipes/search");

        // PostAsJsonAsync turns the request into json like { "ingredientNames": ["eggs", "milk"] } and sends it
        var request = new RecipeRequest { IngredientNames = ingredientNames };
        HttpResponseMessage response = await Client.PostAsJsonAsync(url, request);

        // stops here with an error if the api didn't send back recipes
        response.EnsureSuccessStatusCode();

        // turns the json reply into a list of RecipeSearchResult objects
        List<RecipeSearchResult>? recipes = await response.Content.ReadFromJsonAsync<List<RecipeSearchResult>>();
        if (recipes == null) return new List<RecipeSearchResult>();
        return recipes;
    }

    // finds recipes that use these specific recipes names, the api gives specific recipe 
    public async Task<List<RecipeSearchResult>> FindRecipeTitleAsync()
    {
        var url = new Uri(_apiBaseAddress, "api/recipes");

        // ask api to send all recipes in database
        HttpResponseMessage response = await Client.GetAsync(url);

        if (!response.IsSuccessStatusCode)
            {
                string errorBody = await response.Content.ReadAsStringAsync();
                Console.WriteLine($"Failed': {response.StatusCode} - {errorBody}");
                response.EnsureSuccessStatusCode();
            }

        // stops here with an error if the api didn't send back recipe
        response.EnsureSuccessStatusCode();

        // turns the json reply into a list of RecipeSearchResult object
        List<RecipeSearchResult>? recipes = await response.Content.ReadFromJsonAsync<List<RecipeSearchResult>>();
        if (recipes == null) return new List<RecipeSearchResult>();
        return recipes;
    }
    /// Requests up to 100 SQL matches with lightweight complexity ratings for the
    /// initial recipe list. The API resolves pantry names, then returns ranked
    /// recipes with an optional Easy/Medium/Hard rating for each.
    public async Task<RecipeRecommendationResponse> GetRecommendationsAsync(
        List<string> ingredientNames)
    {
        if (ingredientNames.Count == 0)
        {
            throw new ArgumentException(
                "At least one pantry ingredient is required.",
                nameof(ingredientNames));
        }

        var url = new Uri(_apiBaseAddress, "api/recipes/recommendations");
        var ingredientIds = await ResolveIngredientIdsAsync(ingredientNames);
        var request = new RecommendationRequest
        {
            IngredientIds = ingredientIds
        };
        var requestBody = JsonSerializer.Serialize(
            request,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        _logger.LogInformation(
            "Sending recipe recommendations request to {RequestUrl} with body {RequestBody}.",
            url,
            requestBody);
        Console.Error.WriteLine(
            $"[PantryPal] POST {url}\nRequest body: {requestBody}");

        HttpResponseMessage response;
        try
        {
            response = await Client.PostAsJsonAsync(url, request);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Recipe recommendations request to {RequestUrl} failed before an HTTP response was received.",
                url);
            Console.Error.WriteLine(
                $"[PantryPal] No HTTP response received from POST {url}.");
            Console.Error.WriteLine(exception.ToString());
            throw;
        }

        Console.Error.WriteLine(
            $"[PantryPal] POST {url} returned HTTP {(int)response.StatusCode} ({response.StatusCode}).");

        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync();
            _logger.LogError(
                "Recipe recommendations request to {RequestUrl} returned HTTP {StatusCode}. Response: {ResponseBody}",
                url,
                (int)response.StatusCode,
                detail);
            Console.Error.WriteLine(
                $"[PantryPal] Error response body from {url}: {detail}");
            throw new HttpRequestException(
                $"Recipe recommendation request failed ({(int)response.StatusCode}): " +
                detail,
                null,
                response.StatusCode);
        }

        try
        {
            var recommendations =
                await response.Content.ReadFromJsonAsync<RecipeRecommendationResponse>();
            return recommendations ?? new RecipeRecommendationResponse();
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Could not read recipe recommendations response from {RequestUrl}.",
                url);
            Console.Error.WriteLine(
                $"[PantryPal] Could not deserialize recipe response from {url}.");
            Console.Error.WriteLine(exception.ToString());
            throw;
        }
    }

    private async Task<List<int>> ResolveIngredientIdsAsync(
        IEnumerable<string> ingredientNames)
    {
        var ingredientIds = new HashSet<int>();
        foreach (string ingredientName in ingredientNames)
        {
            var url = new Uri(
                _apiBaseAddress,
                "api/ingredients/search?query=" +
                Uri.EscapeDataString(ingredientName));
            _logger.LogInformation(
                "Resolving recipe ingredient using {RequestUrl}.",
                url);
            Console.Error.WriteLine($"[PantryPal] GET {url}");

            HttpResponseMessage response;
            try
            {
                response = await Client.GetAsync(url);
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Ingredient lookup to {RequestUrl} failed before an HTTP response was received.",
                    url);
                Console.Error.WriteLine(
                    $"[PantryPal] No HTTP response received from GET {url}.");
                Console.Error.WriteLine(exception.ToString());
                throw;
            }

            Console.Error.WriteLine(
                $"[PantryPal] GET {url} returned HTTP {(int)response.StatusCode} ({response.StatusCode}).");

            if (!response.IsSuccessStatusCode)
            {
                var detail = await response.Content.ReadAsStringAsync();
                _logger.LogError(
                    "Ingredient lookup to {RequestUrl} returned HTTP {StatusCode}. Response: {ResponseBody}",
                    url,
                    (int)response.StatusCode,
                    detail);
                Console.Error.WriteLine(
                    $"[PantryPal] Error response body from {url}: {detail}");
                throw new HttpRequestException(
                    $"Ingredient lookup failed ({(int)response.StatusCode}): " +
                    detail,
                    null,
                    response.StatusCode);
            }

            List<IngredientResult>? suggestions;
            try
            {
                suggestions =
                    await response.Content.ReadFromJsonAsync<List<IngredientResult>>();
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Could not read ingredient lookup response from {RequestUrl}.",
                    url);
                Console.Error.WriteLine(
                    $"[PantryPal] Could not deserialize ingredient lookup response from {url}.");
                Console.Error.WriteLine(exception.ToString());
                throw;
            }

            var exactMatch = suggestions?.FirstOrDefault(
                suggestion => string.Equals(
                    suggestion.IngredientName.Trim(),
                    ingredientName.Trim(),
                    StringComparison.OrdinalIgnoreCase));
            if (exactMatch is null || exactMatch.IngredientIds.Count == 0)
            {
                throw new InvalidDataException(
                    $"The recipe service could not resolve pantry ingredient " +
                    $"'{ingredientName}' to an ingredient ID.");
            }

            foreach (int ingredientId in exactMatch.IngredientIds)
            {
                if (ingredientId <= 0)
                {
                    throw new InvalidDataException(
                        $"The recipe service returned an invalid ingredient ID " +
                        $"for '{ingredientName}'.");
                }

                ingredientIds.Add(ingredientId);
            }
        }

        return ingredientIds.ToList();
    }

    /// Requests full analysis only after a recipe is opened, passing the selected
    /// pantry names so the API can personalize and cache the result.
    public async Task<RecipeSearchResult> GetRecipeAnalysisAsync(
        int recipeId,
        List<string> ingredientNames)
    {
        if (recipeId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(recipeId));
        }

        if (ingredientNames.Count == 0)
        {
            throw new ArgumentException(
                "At least one pantry ingredient is required.",
                nameof(ingredientNames));
        }

        var url = new Uri(
            _apiBaseAddress,
            $"api/recipes/{recipeId}/analysis");
        var request = new RecipeDetailAnalysisRequest
        {
            IngredientNames = ingredientNames
        };
        var response = await Client.PostAsJsonAsync(url, request);

        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync();
            throw new HttpRequestException(
                $"Recipe analysis request failed ({(int)response.StatusCode}): " +
                detail,
                null,
                response.StatusCode);
        }

        var recipe = await response.Content.ReadFromJsonAsync<RecipeSearchResult>();
        return recipe ?? throw new InvalidDataException(
            "The recipe analysis response was empty.");
    }

    // one ingredient from the search, the api also sends ids but only the name is needed
    private class IngredientResult
    {
        public string IngredientName { get; set; } = "";

        [JsonPropertyName("ingredientIDs")]
        public List<int> IngredientIds { get; set; } = new();
    }
    // what gets sent to the api when searching for recipes
    private class RecipeRequest
    {
        public List<string> IngredientNames { get; set; } = new List<string>();
    }

    private class RecommendationRequest
    {
        public List<int> IngredientIds { get; set; } = new();
    }

    private class RecipeDetailAnalysisRequest
    {
        public List<string> IngredientNames { get; set; } = new();
    }

    private class IngredientImageLookupRequest
    {
        public List<string> IngredientNames { get; set; } = new();
    }
}
