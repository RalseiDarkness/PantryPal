using PantryPal.Api.Services;

namespace PantryPal.Tests;

// Covers heading cleanup and HTML-to-readable-text behavior used by recipe responses.
public class RecipeInstructionNormalizerTests
{
    // Removes a standalone heading and trims surrounding whitespace.
    [Fact]
    public void Normalize_RemovesStandaloneHeadingAndExtraWhitespace()
    {
        Assert.Equal(
            "Mix all 3 packages of cornbread mix.",
            RecipeInstructionNormalizer.Normalize(
                "  Instructions \r\n\r\n Mix all 3 packages of cornbread mix.  "));
    }

    // Removes a heading that is directly joined to the first cooking step.
    [Fact]
    public void Normalize_RemovesHeadingImmediatelyBeforeRecipeText()
    {
        Assert.Equal(
            "Heat oven to 350. Whisk eggs together.",
            RecipeInstructionNormalizer.Normalize(
                "InstructionsHeat oven to 350. Whisk eggs together."));
    }

    // Accepts a colon and tab between the heading and recipe text.
    [Fact]
    public void Normalize_RemovesHeadingWithColon()
    {
        Assert.Equal(
            "Press the Saute button on the Instant Pot.",
            RecipeInstructionNormalizer.Normalize(
                "Instructions:\tPress the Saute button on the Instant Pot."));
    }

    // Trims plain instructions without requiring or removing a heading.
    [Fact]
    public void Normalize_LeavesInstructionsWithoutHeadingUnchanged()
    {
        Assert.Equal(
            "Mix the ingredients, then bake.",
            RecipeInstructionNormalizer.Normalize(
                "  Mix the ingredients, then bake.  "));
    }

    // Leaves occurrences of "instructions" in the recipe body unchanged.
    [Fact]
    public void Normalize_LeavesNaturalUseOfInstructionsInsideRecipe()
    {
        const string recipe =
            "Mix the ingredients. Follow the package instructions, then bake.";

        Assert.Equal(recipe, RecipeInstructionNormalizer.Normalize(recipe));
    }

    // Preserves ordered-list item boundaries and decodes HTML entities.
    [Fact]
    public void Normalize_PreservesOrderedListStepsAndDecodesEntities()
    {
        Assert.Equal(
            "Boil the milk.\nAdd salt & pepper.",
            RecipeInstructionNormalizer.Normalize(
                "<ol><li>Boil the milk.</li><li>Add salt &amp; pepper.</li></ol>"));
    }

    // Keeps separate numbered lines that appear inside a paragraph.
    [Fact]
    public void Normalize_PreservesNumberedStepsInsideParagraphs()
    {
        Assert.Equal(
            "1. Whisk the eggs.\n2. Cook until set.",
            RecipeInstructionNormalizer.Normalize(
                "<p>1. Whisk the eggs.<br>2. Cook until set.</p>"));
    }

    // Preserves paragraph separation and each ordered or unordered list item.
    [Fact]
    public void Normalize_PreservesParagraphAndListBoundaries()
    {
        Assert.Equal(
            "Prepare the sauce.\n\nWhisk until smooth.\nCook for five minutes.\n\nServe warm.\nGarnish with parsley.",
            RecipeInstructionNormalizer.Normalize(
                "<p>Prepare the sauce.</p>" +
                "<ol><li>Whisk until smooth.</li><li>Cook for five minutes.</li></ol>" +
                "<ul><li>Serve warm.</li><li>Garnish with parsley.</li></ul>"));
    }

    // Does not expose a link label or standalone recipe URL as a cooking step.
    [Theory]
    [InlineData("<a href=\"https://example.com/recipe\">View the full recipe</a>")]
    [InlineData("https://example.com/recipe")]
    public void Normalize_DoesNotReturnLinkOnlyContentAsCookingInstructions(
        string instructions)
    {
        Assert.Null(RecipeInstructionNormalizer.Normalize(instructions));
    }

    // Returns null for null input and an empty string for whitespace-only input.
    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData(" \t\r\n ", "")]
    public void Normalize_HandlesNullAndEmptyInput(
        string? instructions,
        string? expected)
    {
        Assert.Equal(expected, RecipeInstructionNormalizer.Normalize(instructions));
    }
}
