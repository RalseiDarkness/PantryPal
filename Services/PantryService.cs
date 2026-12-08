using System.Text.Json;
using PantryPal.Models;

namespace PantryPal.Services;

// saves and loads the pantry in a file on this device, pantry.json
// only the ingredient names ever get sent to the api
public class PantryService
{
    // fires after every save with the new number of items, the tab badge listens to this
    // static means it's shared, so every page hears it no matter which PantryService saved
    public static event Action<int>? CountChanged;

    // where the file lives, AppDataDirectory is the app's own folder on the device
    private readonly string pantry_path = Path.Combine(FileSystem.AppDataDirectory, "pantry.json");

    // reads the file and gives back the list of items
    public List<PantryItem> Load()
    {
        // no file yet means an empty pantry
        if (!File.Exists(pantry_path)) return new List<PantryItem>();

        try
        {
            // turn the json text back into a list, ?? gives an empty list if the file said null
            string json = File.ReadAllText(pantry_path);
            return JsonSerializer.Deserialize<List<PantryItem>>(json) ?? new List<PantryItem>();
        }
        catch (JsonException)
        {
            // the file is broken, rename it to .bak so it isn't lost, then start empty
            File.Move(pantry_path, pantry_path + ".bak", overwrite: true);
            return new List<PantryItem>();
        }
    }

    // turns the list into json text and writes it over the old file
    public void Save(IEnumerable<PantryItem> items)
    {
        File.WriteAllText(pantry_path, JsonSerializer.Serialize(items));

        // tell the badge the new count, ?. means only if someone is listening
        CountChanged?.Invoke(items.Count());
    }
}
