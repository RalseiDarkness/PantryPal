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
    // the timeout is long because the database can be slow to wake up and the ai takes time
    private static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };

    // the api's web address, picked in ApiBaseAddressSelector
    private readonly Uri _apiBaseAddress;

    // writes messages to the debug output so we can see what went wrong
    private readonly ILogger<RecipeApiService> _logger;

    // MauiProgram makes this and hands in the address and the logger
    public RecipeApiService(
        Uri apiBaseAddress,
        ILogger<RecipeApiService> logger)
    {
        _apiBaseAddress = apiBaseAddress;
        _logger = logger;
    }

    // asks the api for ingredient names that match what the user typed, used for suggestions
    public async Task<List<IngredientSuggestion>> SearchIngredientsAsync(string text)
    {
        // EscapeDataString makes spaces and symbols safe to put in a web address
        var url = new Uri(
            _apiBaseAddress,
            "api/ingredients/search?query=" + Uri.EscapeDataString(text));

        // GetFromJsonAsync downloads the json and turns it into a list, ?? [] means empty list if nothing came back
        return await Client.GetFromJsonAsync<List<IngredientSuggestion>>(url) ?? [];
    }

    // sends all the pantry names at once and gets back a picture link for each one
    public async Task<Dictionary<string, string?>> GetIngredientImageUrlsAsync(
        IEnumerable<string> ingredientNames)
    {
        // clean the names, drop blanks, trim spaces, remove duplicates
        var names = ingredientNames
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // nothing to look up, so give back an empty dictionary
        if (names.Count == 0)
        {
            return new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        }

        // PostAsJsonAsync sends the names to the api as json
        var url = new Uri(_apiBaseAddress, "api/ingredients/images");
        using var response = await Client.PostAsJsonAsync(
            url,
            new IngredientImageLookupRequest { IngredientNames = names });

        // if the api said no, read its message and throw an error with it
        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync();
            throw new HttpRequestException(
                $"Ingredient image lookup failed ({(int)response.StatusCode}): " +
                detail,
                null,
                response.StatusCode);
        }

        // turn the json into a dictionary, name goes in, picture link comes out
        return await response.Content.ReadFromJsonAsync<Dictionary<string, string?>>()
            ?? throw new InvalidDataException(
                "The ingredient image lookup response was empty.");
    }

    // finds recipes that use the given ingredient names
    public async Task<List<RecipeSearchResult>> FindRecipesAsync(List<string> ingredientNames)
    {
        var url = new Uri(_apiBaseAddress, "api/recipes/search");

        // send the names to the api as json
        var request = new RecipeRequest { IngredientNames = ingredientNames };
        HttpResponseMessage response = await Client.PostAsJsonAsync(url, request);

        // throws an error if the api said no, so we don't read bad data
        response.EnsureSuccessStatusCode();

        // turn the json into a list of recipes, empty list if nothing came back
        List<RecipeSearchResult>? recipes = await response.Content.ReadFromJsonAsync<List<RecipeSearchResult>>();
        if (recipes == null) return new List<RecipeSearchResult>();
        return recipes;
    }

    // downloads every recipe in the database, used for searching by title
    public async Task<List<RecipeSearchResult>> FindRecipeTitleAsync()
    {
        var url = new Uri(_apiBaseAddress, "api/recipes");

        // GetAsync asks the api for the page
        HttpResponseMessage response = await Client.GetAsync(url);

        // if it failed, print the api's message then throw an error
        if (!response.IsSuccessStatusCode)
            {
                string errorBody = await response.Content.ReadAsStringAsync();
                Console.WriteLine($"Failed': {response.StatusCode} - {errorBody}");
                response.EnsureSuccessStatusCode();
            }

        // throws an error if the api said no
        response.EnsureSuccessStatusCode();

        // turn the json into a list of recipes, empty list if nothing came back
        List<RecipeSearchResult>? recipes = await response.Content.ReadFromJsonAsync<List<RecipeSearchResult>>();
        if (recipes == null) return new List<RecipeSearchResult>();
        return recipes;
    }

    // the main recipe search, used by the find recipes button
    // gets the best matching recipes plus a quick ai difficulty rating for each
    // the bigger ai analysis waits until you open a recipe, so the list shows up fast
    public async Task<RecipeRecommendationResponse> GetRecommendationsAsync(
        List<string> ingredientNames)
    {
        // can't search with an empty pantry
        if (ingredientNames.Count == 0)
        {
            throw new ArgumentException(
                "At least one pantry ingredient is required.",
                nameof(ingredientNames));
        }

        var url = new Uri(_apiBaseAddress, "api/recipes/recommendations");

        // this endpoint wants ingredient id numbers, not names, so turn each name into its ids first
        var ingredientIds = await ResolveIngredientIdsAsync(ingredientNames);
        var request = new RecommendationRequest
        {
            IngredientIds = ingredientIds
        };

        // turn the request into json text only so we can print it for debugging
        var requestBody = JsonSerializer.Serialize(
            request,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        _logger.LogInformation(
            "Sending recipe recommendations request to {RequestUrl} with body {RequestBody}.",
            url,
            requestBody);
        Console.Error.WriteLine(
            $"[PantryPal] POST {url}\nRequest body: {requestBody}");

        // send the request, if the internet or the api is down this throws
        HttpResponseMessage response;
        try
        {
            response = await Client.PostAsJsonAsync(url, request);
        }
        catch (Exception exception)
        {
            // print what happened, then throw again so the page can show an error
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

        // the api answered but said no, print its message and throw an error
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

        // turn the json into recipes, if the json is broken print it and throw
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

    // turns each pantry name into its database id numbers
    // it uses the same search as the suggestions, but only takes an exact name match
    // so "egg" never quietly turns into "eggplant"
    private async Task<List<int>> ResolveIngredientIdsAsync(
        IEnumerable<string> ingredientNames)
    {
        // a HashSet skips duplicates on its own
        var ingredientIds = new HashSet<int>();
        foreach (string ingredientName in ingredientNames)
        {
            // search the api for this one name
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

            // find the result with exactly the same name, capitals don't matter
            var exactMatch = suggestions?.FirstOrDefault(
                suggestion => string.Equals(
                    suggestion.IngredientName.Trim(),
                    ingredientName.Trim(),
                    StringComparison.OrdinalIgnoreCase));
            // no exact match means we can't search with this ingredient, so stop with an error
            if (exactMatch is null || exactMatch.IngredientIds.Count == 0)
            {
                throw new InvalidDataException(
                    $"The recipe service could not resolve pantry ingredient " +
                    $"'{ingredientName}' to an ingredient ID.");
            }

            // add its ids, a real id is always above 0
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

            // also add close names, so "chicken breast" finds recipes that say "chicken breasts"
            // and "garlic" finds recipes that say "garlic cloves"
            // suggestions can't be empty here, the exact match above came from it
            foreach (IngredientResult suggestion in suggestions!)
            {
                // skip names that are a different food, like "garlic powder"
                if (!IngredientNames.IsSameIngredient(suggestion.IngredientName, ingredientName))
                {
                    continue;
                }

                foreach (int ingredientId in suggestion.IngredientIds)
                {
                    ingredientIds.Add(ingredientId);
                }
            }
        }

        return ingredientIds.ToList();
    }

    // asks the ai for the full write up on one recipe, used when you open a recipe
    // it sends your pantry names so the ai can say how well it fits what you have
    // it gives back the same recipe with the ai parts filled in
    public async Task<RecipeSearchResult> GetRecipeAnalysisAsync(
        int recipeId,
        List<string> ingredientNames)
    {
        // check the inputs before sending anything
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

        // the recipe id goes right in the address, like api/recipes/42/analysis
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

    // the small classes below are the shapes of the json we send and get back
    // they're private because only this file uses them

    // one ingredient search result, JsonPropertyName matches the api's spelling "ingredientIDs"
    private class IngredientResult
    {
        public string IngredientName { get; set; } = "";

        [JsonPropertyName("ingredientIDs")]
        public List<int> IngredientIds { get; set; } = new();
    }

    // what we send to api/recipes/search
    private class RecipeRequest
    {
        public List<string> IngredientNames { get; set; } = new List<string>();
    }

    // what we send to api/recipes/recommendations, id numbers instead of names
    private class RecommendationRequest
    {
        public List<int> IngredientIds { get; set; } = new();
    }

    // what we send when asking for one recipe's ai analysis
    private class RecipeDetailAnalysisRequest
    {
        public List<string> IngredientNames { get; set; } = new();
    }

    // what we send to get the ingredient pictures
    private class IngredientImageLookupRequest
    {
        public List<string> IngredientNames { get; set; } = new();
    }
}
