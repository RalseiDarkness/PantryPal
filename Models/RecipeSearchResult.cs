using System.Collections.Specialized;
using System.Net;
using System.Text;
using System.ComponentModel;
using System.Text.RegularExpressions;

namespace PantryPal.Models;

// one recipe that comes back from the api
// the json from the api fills these properties, the pages show them

public class RecipeSearchResult : INotifyPropertyChanged
{
    // the recipe's id in the database, used to ask for its ai analysis
    public int RecipeID { get; set; }
    public string Title { get; set; } = "";
    public string? ImageURL { get; set; }
    public int? ReadyInMinutes { get; set; }
    public int? Servings { get; set; }

    // the website the recipe came from, can be empty
    public string? SourceUrl { get; set; }

    // the cooking steps, stored as html, GetInstructionSteps turns it into plain lines
    public string? Instructions { get; set; }

    // how many ingredients you have and are missing, plus a percent
    public int MatchingIngredientCount { get; set; }
    public int MissingIngredientCount { get; set; }
    public decimal MatchPercentage { get; set; }

    // these come from the ai, they stay empty until the detail page loads them
    public string? Overview { get; set; }
    public string? WhyItMatches { get; set; }
    public string? MatchAssessment { get; set; }
    public string? Difficulty { get; set; }
    public string? RegionOfOrigin { get; set; }
    public string? MealHeaviness { get; set; }
    public string? MealHeavinessExplanation { get; set; }
    public List<string>? PotentialAllergens { get; set; } = new();
    public string? AllergenAssessment { get; set; }
    public List<AllergenExplanation>? AllergenExplanations { get; set; } = new();
    public List<RecipeOriginSource>? OriginSources { get; set; } = new();
    public string? OtherConsiderations { get; set; }
    public List<string> Substitutions { get; set; } = new();

    // ingredients from your pantry that this recipe uses
    public List<string> MatchingIngredients { get; set; } = new List<string>();

    // ingredients you still need to buy
    public List<string> MissingIngredients { get; set; } = new List<string>();

    // things like salt, pepper and oil, we guess you already have them
    public List<string> BasicIngredients { get; set; } = new List<string>();

    // moves salt, pepper, oil and water out of the need list
    // so a recipe that only needs those counts as ready to cook
    public void MoveBasicsOutOfMissing()
    {
        // sort each missing item into one of two new lists
        List<string> stillNeed = new List<string>();
        List<string> basics = new List<string>();

        foreach (string name in MissingIngredients)
        {
            if (IngredientNames.IsKitchenBasic(name))
            {
                basics.Add(name);
            }
            else
            {
                stillNeed.Add(name);
            }
        }

        MissingIngredients = stillNeed;
        BasicIngredients = basics;
        MissingIngredientCount = stillNeed.Count;
    }

    // puts the recipes you can make first, fewest missing ingredients at the top
    // recipes that tie keep the api's order, which already puts the ones that use more of your pantry first
    public static List<RecipeSearchResult> SortByEasiestToMake(List<RecipeSearchResult> recipes)
    {
        foreach (RecipeSearchResult recipe in recipes)
        {
            recipe.MoveBasicsOutOfMissing();
        }

        // OrderBy sorts small to big by the number we give it
        return recipes.OrderBy(recipe => recipe.MissingIngredients.Count).ToList();
    }

    // tells the screen when a value changed so it can redraw
    public event PropertyChangedEventHandler? PropertyChanged;

    // true when the recipe is saved as a favorite
    private bool isFavorite = false;

    // when this changes, tell the screen so the star picture updates too
    public bool IsFavorite
    {
        get => isFavorite;
        set
        {
            if (isFavorite != value)
            {
                isFavorite = value;

                PropertyChanged?.Invoke(this,
                    new PropertyChangedEventArgs(nameof(IsFavorite)));

                PropertyChanged?.Invoke(this,
                    new PropertyChangedEventArgs(nameof(FavoriteStar)));
            }
        }
    }

    // filled rounded star if it's a favorite, outline star if not
    // the files are .svg in Resources/Images, maui turns them into .png when it builds
    public string FavoriteStar
    {
        get
        {
            if(isFavorite)
            {
                return "star_filled.png";
            }
            else
            {
                return "star_outline.png";
            }
        }
    }

    // the short line on a card, like "30 min, serves 4"
    public string Summary
    {
        get { return ReadyInMinutes + " min, serves " + Servings; }
    }

    // the line on each card that says what you still need
    // nothing missing says ready, a few missing lists them, lots missing just gives the number
    public string MatchText
    {
        get
        {
            int missing = MissingIngredients.Count;
            if (missing == 0)
            {
                return "Ready to cook!";
            }

            if (missing <= 3)
            {
                return "Just need " + string.Join(", ", MissingIngredients);
            }

            return "Need " + missing + " more ingredients";
        }
    }

    // true when you have everything, the card line turns green
    public bool IsReadyToCook
    {
        get { return MissingIngredients.Count == 0; }
    }

    // the basics line on the detail page, like "salt, olive oil"
    public string BasicsText
    {
        get { return string.Join(", ", BasicIngredients); }
    }

    public bool HasBasics
    {
        get { return BasicIngredients.Count > 0; }
    }

    // the lists as one line with commas, like "eggs, milk"
    public string HaveText
    {
        get { return string.Join(", ", MatchingIngredients); }
    }

    public string NeedText
    {
        get { return string.Join(", ", MissingIngredients); }
    }

    // the Has properties are true or false, the xaml uses them to hide empty sections
    public bool HasImage
    {
        get { return !string.IsNullOrEmpty(ImageURL); }
    }

    public bool HasSource
    {
        get { return !string.IsNullOrEmpty(SourceUrl); }
    }

    public bool HasOverview
    {
        get { return !string.IsNullOrWhiteSpace(Overview); }
    }

    public bool HasWhyItMatches
    {
        get { return !string.IsNullOrWhiteSpace(WhyItMatches); }
    }

    public bool HasMatchAssessment
    {
        get { return !string.IsNullOrWhiteSpace(MatchAssessment); }
    }

    public bool HasDifficulty
    {
        get { return !string.IsNullOrWhiteSpace(Difficulty); }
    }

    public bool HasRegionOfOrigin
    {
        get { return !string.IsNullOrWhiteSpace(RegionOfOrigin); }
    }

    public bool HasOriginSources
    {
        get { return !string.IsNullOrWhiteSpace(OriginSourcesText); }
    }

    // each source on its own line, like "Title: link", skips empty ones
    public string OriginSourcesText
    {
        get
        {
            return string.Join(
                Environment.NewLine,
                OriginSources?
                    .Where(source =>
                        source is not null &&
                        !string.IsNullOrWhiteSpace(source.Title) &&
                        !string.IsNullOrWhiteSpace(source.Url))
                    .Select(source => $"{source.Title}: {source.Url}") ??
                Enumerable.Empty<string>());
        }
    }

    public bool HasMealHeaviness
    {
        get { return !string.IsNullOrWhiteSpace(MealHeavinessText); }
    }

    // like "Heavy: lots of cheese", leaves out whichever part is empty
    public string MealHeavinessText
    {
        get
        {
            var details = new[] { MealHeaviness, MealHeavinessExplanation }
                .Where(value => !string.IsNullOrWhiteSpace(value));
            return string.Join(": ", details);
        }
    }

    public bool HasPotentialAllergens
    {
        get { return !string.IsNullOrWhiteSpace(PotentialAllergensText); }
    }

    // the allergen list then the ai's note about them, either one can be missing
    public string PotentialAllergensText
    {
        get
        {
            var allergens = PotentialAllergens is { Count: > 0 }
                ? string.Join(", ", PotentialAllergens)
                : string.Empty;
            if (string.IsNullOrWhiteSpace(allergens))
            {
                return AllergenAssessment ?? string.Empty;
            }

            return string.IsNullOrWhiteSpace(AllergenAssessment)
                ? allergens
                : allergens + ". " + AllergenAssessment;
        }
    }

    public bool HasAllergenExplanations
    {
        get { return !string.IsNullOrWhiteSpace(AllergenExplanationsText); }
    }

    // one line per allergen, like "Milk (likely) - butter: butter has milk in it"
    public string AllergenExplanationsText
    {
        get
        {
            return string.Join(
                Environment.NewLine,
                AllergenExplanations?
                    .Where(explanation =>
                        explanation is not null &&
                        !string.IsNullOrWhiteSpace(explanation.Allergen) &&
                        !string.IsNullOrWhiteSpace(explanation.TriggeringIngredient) &&
                        !string.IsNullOrWhiteSpace(explanation.Explanation))
                    .Select(explanation =>
                        $"{explanation.Allergen} ({explanation.Certainty}) - " +
                        $"{explanation.TriggeringIngredient}: {explanation.Explanation}") ??
                Enumerable.Empty<string>());
        }
    }

    public bool HasOtherConsiderations
    {
        get { return !string.IsNullOrWhiteSpace(OtherConsiderations); }
    }

    // true if there's anything to show under the show more button
    public bool HasExpandableAnalysis
    {
        get
        {
            return HasRegionOfOrigin ||
                HasOriginSources ||
                HasMealHeaviness ||
                HasPotentialAllergens ||
                HasAllergenExplanations ||
                HasOtherConsiderations;
        }
    }

    public bool HasSubstitutions
    {
        get { return Substitutions.Count > 0; }
    }

    public bool HasMatchingIngredients
    {
        get { return MatchingIngredients.Count > 0; }
    }

    public bool HasMissingIngredients
    {
        get { return MissingIngredients.Count > 0; }
    }

    public string SubstitutionsText
    {
        get { return string.Join(", ", Substitutions); }
    }

    // the steps with numbers in front, like "1. Boil the milk."
    public List<string> Steps
    {
        get
        {
            return GetInstructionSteps()
                .Select((step, index) => $"{index + 1}. {step}")
                .ToList();
        }
    }

    // a website the ai used to find where the dish comes from
    public sealed class RecipeOriginSource
    {
        public string Title { get; set; } = string.Empty;

        public string Url { get; set; } = string.Empty;
    }

    // one allergen, which ingredient causes it, and how sure the ai is
    public sealed class AllergenExplanation
    {
        public string Allergen { get; set; } = string.Empty;

        public string TriggeringIngredient { get; set; } = string.Empty;

        public string Explanation { get; set; } = string.Empty;

        public string Certainty { get; set; } = string.Empty;
    }

    // turns the html instructions into a list of plain text steps
    public List<string> GetInstructionSteps()
    {
        // no instructions means no steps
        if (string.IsNullOrWhiteSpace(Instructions))
        {
            return [];
        }

        // 1, take out the html so only plain text is left
        var text = RemoveHtml(Instructions);

        // 2, put back line breaks the website lost
        text = AddMissingLineBreaks(text);

        // 3, look at each line, clean it up, and add it as a step
        var steps = new List<string>();
        string heading = "";

        foreach (var rawLine in text.Split('\n'))
        {
            var line = CleanLine(rawLine);

            // nothing left on this line, skip it
            if (line == "")
            {
                continue;
            }

            // save a heading like "For the cake" to put in front of the next step
            if (IsSectionHeading(line))
            {
                // two headings in a row means the first one was really a step, so keep it
                if (heading != "")
                {
                    steps.Add(heading);
                }

                heading = line.TrimEnd(':');
                continue;
            }

            if (heading != "")
            {
                line = heading + ": " + line;
                heading = "";
            }

            // a really long step gets cut into smaller ones
            steps.AddRange(SplitLongStep(line));
        }

        // a heading left over at the very end is kept as the last step
        if (heading != "")
        {
            steps.Add(heading);
        }

        return steps;
    }

    // takes out the html, like <li>Boil water</li> becomes Boil water on its own line
    private static string RemoveHtml(string html)
    {
        // these tags start a new line, <br> <li> <p> <div> <ol> <ul> <h1> to <h6> and <tr>
        var text = Regex.Replace(html, @"<(br|li|p|div|ol|ul|h\d|tr)\b[^>]*>", "\n", RegexOptions.IgnoreCase);

        // every other tag gets deleted, like <strong> or </li>
        text = Regex.Replace(text, @"<[^>]*>", "");

        // codes like &amp; turn back into &
        return WebUtility.HtmlDecode(text);
    }

    // some websites lost their line breaks, this puts them back
    private static string AddMissingLineBreaks(string text)
    {
        // "Step 2:" always starts a new line
        text = text.Replace(" Step ", "\nStep ");

        // "the oven.Cut the bread" becomes "the oven." and "Cut the bread"
        var result = new StringBuilder();

        for (int i = 0; i < text.Length; i++)
        {
            result.Append(text[i]);

            bool isEndMark = text[i] == '.' || text[i] == '!' || text[i] == '?';
            bool smallLetterOrNumberBefore = i > 0 && (char.IsLower(text[i - 1]) || char.IsDigit(text[i - 1]));
            bool capitalAfter = i + 1 < text.Length && char.IsUpper(text[i + 1]);

            if (isEndMark && smallLetterOrNumberBefore && capitalAfter)
            {
                result.Append('\n');
            }
        }

        return result.ToString();
    }

    // cleans one line, like "  2.   Add  the salt " becomes "Add the salt"
    private static string CleanLine(string line)
    {
        // lots of spaces in a row become one space
        line = Regex.Replace(line, @"\s+", " ").Trim();

        line = RemoveInstructionsWord(line);
        line = RemoveNumber(line);

        return line;
    }

    // takes the word Instructions off the front, like "InstructionsHeat the oven" becomes "Heat the oven"
    private static string RemoveInstructionsWord(string line)
    {
        foreach (var word in new[] { "Instructions", "Directions", "Method" })
        {
            if (!line.StartsWith(word, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // only when it's a label, so "Method to make the sauce" stays
            var rest = line.Substring(word.Length);
            if (rest == "" || rest.StartsWith(':') || rest.StartsWith('.') || char.IsUpper(rest[0]))
            {
                return rest.TrimStart(':', '.', ' ');
            }
        }

        return line;
    }

    // the page numbers the steps itself, so "1. Boil water" or "Step 1: Boil water" becomes "Boil water"
    private static string RemoveNumber(string line)
    {
        var rest = line;

        // "Step 1: Boil water" becomes "1: Boil water"
        if (rest.StartsWith("Step ", StringComparison.OrdinalIgnoreCase))
        {
            rest = rest.Substring(5);
        }

        // count the digits at the front
        int digits = 0;
        while (digits < rest.Length && char.IsDigit(rest[digits]))
        {
            digits++;
        }

        // needs 1 or 2 digits, then a . ) or :
        bool hasNumber = digits >= 1 && digits <= 2 && digits < rest.Length;
        bool hasMark = hasNumber && (rest[digits] == '.' || rest[digits] == ')' || rest[digits] == ':');

        // a digit right after means it's an amount like "1.5 cups", so leave it
        bool isAmount = hasMark && digits + 1 < rest.Length && char.IsDigit(rest[digits + 1]);

        if (hasMark && !isAmount)
        {
            return rest.Substring(digits + 1).Trim();
        }

        return line;
    }

    // true for short headings like "For the cake:", "FROSTING" or "How to Make the Filling"
    private static bool IsSectionHeading(string line)
    {
        // headings are short and don't end like a sentence
        if (line.Length > 60 || line.EndsWith('.') || line.EndsWith('!') || line.EndsWith('?'))
        {
            return false;
        }

        bool endsWithColon = line.EndsWith(':');
        bool allCaps = line.Count(char.IsLetter) >= 3 && !line.Any(char.IsLower);
        bool startsWithHowTo = line.StartsWith("How to ", StringComparison.OrdinalIgnoreCase);

        return endsWithColon || allCaps || startsWithHowTo;
    }

    // a step over 400 letters is cut into pieces of about 300 letters, always at the end of a sentence
    private static List<string> SplitLongStep(string step)
    {
        if (step.Length <= 400)
        {
            return [step];
        }

        // ". " is where one sentence ends and the next starts
        var sentences = step.Split(". ");

        var pieces = new List<string>();
        var piece = "";

        for (int i = 0; i < sentences.Length; i++)
        {
            // Split took the period off, so put it back, except on the last one which still has its own
            var sentence = i < sentences.Length - 1 ? sentences[i] + "." : sentences[i];

            // this piece is full, save it and start a new one
            // only before a capital letter, so "1 tsp. salt" doesn't get cut after "tsp."
            bool isFull = piece.Length + sentence.Length > 300;
            bool startsWithCapital = sentence != "" && char.IsUpper(sentence[0]);

            if (piece != "" && isFull && startsWithCapital)
            {
                pieces.Add(piece);
                piece = "";
            }

            if (piece == "")
            {
                piece = sentence;
            }
            else
            {
                piece = piece + " " + sentence;
            }
        }

        pieces.Add(piece);
        return pieces;
    }
}
