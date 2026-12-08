using System.Text.Json;
using PantryPal.Models;

namespace PantryPal.Services;

// saves favorite recipes in a file on this device, favorites.json
public sealed class FavoriteService
{
    // json settings, ignore capitals when reading, skip the get only properties, and make the file easy to read
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        IgnoreReadOnlyProperties = true,
        WriteIndented = true
    };

    // where the file lives, AppDataDirectory is the app's own folder on the device
    private readonly string _favoritesPath =
        Path.Combine(FileSystem.AppDataDirectory, "favorites.json");

    // a lock so only one read or save happens at a time
    // without it two fast star taps could save over each other
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    // loads all favorites and marks each one as a favorite so the star shows gold
    public async Task<List<RecipeSearchResult>> GetFavoritesAsync()
    {
        // wait for the lock, and always let go of it in finally
        await _fileLock.WaitAsync();
        try
        {
            List<RecipeSearchResult> favorites = await ReadFavoritesAsync();
            foreach (RecipeSearchResult recipe in favorites)
            {
                recipe.IsFavorite = true;
            }

            return favorites;
        }
        finally
        {
            _fileLock.Release();
        }
    }

    // adds a recipe to favorites, if it's already there it gets replaced
    public async Task AddFavoriteAsync(RecipeSearchResult recipe)
    {
        // stop early if there's no recipe or its id is bad
        ArgumentNullException.ThrowIfNull(recipe);
        ValidateRecipeId(recipe.RecipeID);

        await _fileLock.WaitAsync();
        try
        {
            // FindIndex gives the spot of the matching recipe, or -1 if it isn't there
            List<RecipeSearchResult> favorites = await ReadFavoritesAsync();
            int existingIndex = favorites.FindIndex(
                favorite => favorite.RecipeID == recipe.RecipeID);
            if (existingIndex >= 0)
            {
                favorites[existingIndex] = recipe;
            }
            else
            {
                favorites.Add(recipe);
            }

            await WriteFavoritesAsync(favorites);
        }
        finally
        {
            _fileLock.Release();
        }
    }

    // takes a recipe out of favorites by its id and saves
    public async Task RemoveFavoriteAsync(int recipeId)
    {
        ValidateRecipeId(recipeId);

        await _fileLock.WaitAsync();
        try
        {
            List<RecipeSearchResult> favorites = await ReadFavoritesAsync();
            favorites.RemoveAll(recipe => recipe.RecipeID == recipeId);
            await WriteFavoritesAsync(favorites);
        }
        finally
        {
            _fileLock.Release();
        }
    }

    // reads the file, no file yet means no favorites
    private async Task<List<RecipeSearchResult>> ReadFavoritesAsync()
    {
        if (!File.Exists(_favoritesPath))
        {
            return [];
        }

        // turn the json into a list, if the file is broken throw a clearer error
        string json = await File.ReadAllTextAsync(_favoritesPath);
        try
        {
            return JsonSerializer.Deserialize<List<RecipeSearchResult>>(
                json,
                JsonOptions) ?? [];
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(
                "The saved favorites file contains invalid recipe data.",
                exception);
        }
    }

    // writes the whole list to the file, makes the folder first if it's missing
    private async Task WriteFavoritesAsync(List<RecipeSearchResult> favorites)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_favoritesPath)!);
        string json = JsonSerializer.Serialize(favorites, JsonOptions);
        await File.WriteAllTextAsync(_favoritesPath, json);
    }

    // a real recipe id is always above 0, so throw an error for anything else
    private static void ValidateRecipeId(int recipeId)
    {
        if (recipeId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(recipeId),
                "A favorite recipe must have a positive recipe ID.");
        }
    }
}
