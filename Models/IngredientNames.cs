namespace PantryPal.Models;

// small helpers for comparing ingredient names
// the database has lots of near copies like "garlic" and "garlic cloves"
public static class IngredientNames
{
    // extra words that don't change what the ingredient is, we skip these
    private static readonly HashSet<string> ExtraWords = new HashSet<string>
    {
        "fresh", "chopped", "minced", "diced", "sliced",
        "large", "small", "whole", "meat",
        "clove", "cloves", "leaf", "leaves", "half", "halves"
    };

    // words that only show up in things almost every kitchen has
    private static readonly HashSet<string> BasicWords = new HashSet<string>
    {
        "salt", "pepper", "black", "ground", "sea", "kosher", "table",
        "and", "water", "oil", "olive", "vegetable", "canola",
        "cooking", "spray", "ice", "extra", "virgin", "freshly", "cracked"
    };

    // true when two names are the same food, like "chicken breast" and "chicken breasts"
    // both names get simplified, then we check if they match
    public static bool IsSameIngredient(string first, string second)
    {
        return Simplify(first) == Simplify(second);
    }

    // true for things like salt, pepper, water and oil
    // every word has to be a basic word, so "bell pepper" is not a basic
    public static bool IsKitchenBasic(string name)
    {
        string[] words = name.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return false;
        }

        foreach (string word in words)
        {
            if (!BasicWords.Contains(word))
            {
                return false;
            }
        }

        return true;
    }

    // makes a name plain so near copies look the same
    // "Garlic Cloves" becomes "garlic", "tomatoes" becomes "tomato"
    private static string Simplify(string name)
    {
        string[] words = name.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        List<string> kept = new List<string>();

        foreach (string word in words)
        {
            // skip extra words like "chopped" or "cloves"
            if (ExtraWords.Contains(word))
            {
                continue;
            }

            kept.Add(MakeSingular(word));
        }

        return string.Join(" ", kept);
    }

    // "tomatoes" becomes "tomato", "eggs" becomes "egg"
    // words ending in ss like "glass" stay the same
    private static string MakeSingular(string word)
    {
        if (word.EndsWith("oes"))
        {
            // take off the "es"
            return word.Substring(0, word.Length - 2);
        }

        if (word.EndsWith("s") && !word.EndsWith("ss"))
        {
            // take off the "s"
            return word.Substring(0, word.Length - 1);
        }

        return word;
    }
}
