using System.Text.Json;
using PantryPal.Models;

namespace PantryPal.Services;

// Stores pantry details on this device; only ingredient names are sent to the API.
public class PantryService
{
    private readonly string pantry_path = Path.Combine(FileSystem.AppDataDirectory, "pantry.json");

    // Loads saved items, preserving malformed JSON as a backup before starting with an empty pantry.
    public List<PantryItem> Load()
    {
        if (!File.Exists(pantry_path)) return new List<PantryItem>();

        try
        {
            string json = File.ReadAllText(pantry_path);
            return JsonSerializer.Deserialize<List<PantryItem>>(json) ?? new List<PantryItem>();
        }
        catch (JsonException)
        {
            // Keep the unreadable file so its contents can be recovered instead of overwriting it.
            File.Move(pantry_path, pantry_path + ".bak", overwrite: true);
            return new List<PantryItem>();
        }
    }

    // Replaces the saved JSON with the current pantry items.
    public void Save(IEnumerable<PantryItem> items)
    {
        File.WriteAllText(pantry_path, JsonSerializer.Serialize(items));
    }
}
