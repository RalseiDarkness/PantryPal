using System.Collections.Specialized;
using System.Net;
using System.ComponentModel;
using System.Text.RegularExpressions;

namespace PantryPal.Models;

// Client-side recipe contract deserialized from PantryPal.Api, including SQL
// matches and optional AI fields used by the recipe detail page.

public class RecipeSearchResult : INotifyPropertyChanged
{
    // Stable database ID used to request the full analysis for this recipe.
    public int RecipeID { get; set; }
    public string Title { get; set; } = "";
    public string? ImageURL { get; set; }
    public int? ReadyInMinutes { get; set; }
    public int? Servings { get; set; }

    // Optional source website displayed on the detail page.
    public string? SourceUrl { get; set; }

    // Instructions may contain HTML from the source recipe; GetInstructionSteps parses it for display.
    public string? Instructions { get; set; }

    // Pantry overlap counts and percentage used on the recipe card.
    public int MatchingIngredientCount { get; set; }
    public int MissingIngredientCount { get; set; }
    public decimal MatchPercentage { get; set; }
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

    // Pantry ingredients used by this recipe.
    public List<string> MatchingIngredients { get; set; } = new List<string>();

    // Recipe ingredients the user still needs.
    public List<string> MissingIngredients { get; set; } = new List<string>();

    // Notifies XAML bindings when a displayed recipe value changes.
    public event PropertyChangedEventHandler? PropertyChanged;

    // Stores favorite state separately so it can be updated by the recipe pages.
    private bool isFavorite = false;

    // Raises notifications for both the favorite flag and its displayed star image.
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

    // Selects the filled or outline star asset for the current favorite state.
    public string FavoriteStar
    {
        get
        {
            if(isFavorite)
            {
                return "golden_star.png";
            }
            else
            {
                return "hollow_star.png";
            }
        }
    }

    // Compact preparation-time and serving summary shown on recipe cards.
    public string Summary
    {
        get { return ReadyInMinutes + " min, serves " + Servings; }
    }

    // Reports how many recipe ingredients are available or still missing.
    public string MatchText
    {
        get { return "Uses " + MatchingIngredients.Count + " of your ingredients, needs " + MissingIngredients.Count + " more"; }
    }

    // Joins pantry matches into the single line shown by the card.
    public string HaveText
    {
        get { return string.Join(", ", MatchingIngredients); }
    }

    public string NeedText
    {
        get { return string.Join(", ", MissingIngredients); }
    }

    // These flags let XAML hide optional sections when the API has no value.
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

    // Numbers the readable instruction lines for the recipe detail page.
    public List<string> Steps
    {
        get
        {
            return GetInstructionSteps()
                .Select((step, index) => $"{index + 1}. {step}")
                .ToList();
        }
    }

    public sealed class RecipeOriginSource
    {
        public string Title { get; set; } = string.Empty;

        public string Url { get; set; } = string.Empty;
    }

    public sealed class AllergenExplanation
    {
        public string Allergen { get; set; } = string.Empty;

        public string TriggeringIngredient { get; set; } = string.Empty;

        public string Explanation { get; set; } = string.Empty;

        public string Certainty { get; set; } = string.Empty;
    }

    // Converts the database's HTML instruction text into readable individual
    // lines for the vertically scrolling cooking page.
    public List<string> GetInstructionSteps()
    {
        if (string.IsNullOrWhiteSpace(Instructions))
        {
            return [];
        }

        // SQL instructions commonly contain list/paragraph markup. Preserve its
        // line boundaries before stripping tags, then decode entities for display.
        var text = Regex.Replace(
            Instructions,
            @"<\s*br\b[^>]*>",
            "\n",
            RegexOptions.IgnoreCase);
        text = Regex.Replace(
            text,
            @"</?\s*(?:li|p|div|ol|ul|section|article|h[1-6]|blockquote|pre|tr|td)\b[^>]*>",
            "\n",
            RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"<[^>]*>", string.Empty);
        text = WebUtility.HtmlDecode(text);

        return text
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(step => Regex.Replace(step, @"\s+", " ").Trim())
            .Where(step => step.Length > 0)
            .ToList();
    }
}
