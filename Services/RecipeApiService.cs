using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using PantryPal.Models;

namespace PantryPal.Services;

// Sends app requests to PantryPal.Api; only the API connects to Azure SQL.
public class RecipeApiService
{
    // Share one client and allow time for database and AI requests to complete.
    private static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };
    private readonly Uri _apiBaseAddress;
    private readonly ILogger<RecipeApiService> _logger;

    // Creates the client using the platform-selected API base address.
    public RecipeApiService(
        Uri apiBaseAddress,
        ILogger<RecipeApiService> logger)
    {
        _apiBaseAddress = apiBaseAddress;
        _logger = logger;
    }

    // Requests SQL-backed ingredient suggestions for the user's current search text.
    public async Task<List<IngredientSuggestion>> SearchIngredientsAsync(string text)
    {
        // EscapeDataString makes spaces and symbols safe to put in a web address
        var url = new Uri(
            _apiBaseAddress,
            "api/ingredients/search?query=" + Uri.EscapeDataString(text));

        return await Client.GetFromJsonAsync<List<IngredientSuggestion>>(url) ?? [];
    }

    // Sends only pantry names in one batch; the API performs the SQL lookup and
    // returns a name-to-URL map without exposing database access to the app.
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

    // Searches for recipes using the supplied pantry ingredient names.
    public async Task<List<RecipeSearchResult>> FindRecipesAsync(List<string> ingredientNames)
    {
        var url = new Uri(_apiBaseAddress, "api/recipes/search");

        // Send the pantry names as JSON to the SQL-backed search endpoint.
        var request = new RecipeRequest { IngredientNames = ingredientNames };
        HttpResponseMessage response = await Client.PostAsJsonAsync(url, request);

        // Fail before deserialization when the API reports an unsuccessful response.
        response.EnsureSuccessStatusCode();

        // Convert matching recipe rows into models used by the result cards.
        List<RecipeSearchResult>? recipes = await response.Content.ReadFromJsonAsync<List<RecipeSearchResult>>();
        if (recipes == null) return new List<RecipeSearchResult>();
        return recipes;
    }

    // Retrieves the full recipe catalog from the API.
    public async Task<List<RecipeSearchResult>> FindRecipeTitleAsync()
    {
        var url = new Uri(_apiBaseAddress, "api/recipes");

        // Request the complete catalog used by this legacy search path.
        HttpResponseMessage response = await Client.GetAsync(url);

        if (!response.IsSuccessStatusCode)
            {
                string errorBody = await response.Content.ReadAsStringAsync();
                Console.WriteLine($"Failed': {response.StatusCode} - {errorBody}");
                response.EnsureSuccessStatusCode();
            }

        // Do not attempt to deserialize an unsuccessful response as recipe data.
        response.EnsureSuccessStatusCode();

        // Convert the response into models that the recipe pages can display.
        List<RecipeSearchResult>? recipes = await response.Content.ReadFromJsonAsync<List<RecipeSearchResult>>();
        if (recipes == null) return new List<RecipeSearchResult>();
        return recipes;
    }
    // Requests ranked SQL matches with optional lightweight difficulty ratings.
    // Names are resolved through the API first; full analysis is deferred until
    // a recipe is opened so the initial list stays useful if AI is unavailable.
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
        // The API owns ingredient-to-ID resolution and SQL access; the app never
        // connects directly to the database.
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
            // Log request context, then rethrow so the page can show a real
            // service error instead of treating a failed request as empty results.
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

    // Resolves each pantry name through the autocomplete endpoint, then requires
    // an exact canonical-name match; a fuzzy suggestion must not silently change
    // which ingredients the SQL recommendation query uses.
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

    // Requests full analysis only after a recipe is opened. The pantry names are
    // the search-time context used by the API to personalize and cache the result;
    // the response is the recipe model enriched with analysis fields.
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

    // Matches the API's ingredient search response, including its legacy ID field name.
    private class IngredientResult
    {
        public string IngredientName { get; set; } = "";

        [JsonPropertyName("ingredientIDs")]
        public List<int> IngredientIds { get; set; } = new();
    }
    // Request body for the SQL recipe-search endpoint.
    private class RecipeRequest
    {
        public List<string> IngredientNames { get; set; } = new List<string>();
    }

    // Request body for recommendation searches that have been resolved to database IDs.
    private class RecommendationRequest
    {
        public List<int> IngredientIds { get; set; } = new();
    }

    // Pantry context sent when requesting a selected recipe's full AI analysis.
    private class RecipeDetailAnalysisRequest
    {
        public List<string> IngredientNames { get; set; } = new();
    }

    // Ingredient names sent to the API's pantry image lookup endpoint.
    private class IngredientImageLookupRequest
    {
        public List<string> IngredientNames { get; set; } = new();
    }
}
