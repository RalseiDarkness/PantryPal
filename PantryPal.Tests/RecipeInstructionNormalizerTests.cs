using PantryPal.Api.Services;

namespace PantryPal.Tests;

public class RecipeInstructionNormalizerTests
{
    [Fact]
    public void Normalize_RemovesStandaloneHeadingAndExtraWhitespace()
    {
        Assert.Equal(
            "Mix all 3 packages of cornbread mix.",
            RecipeInstructionNormalizer.Normalize(
                "  Instructions \r\n\r\n Mix all 3 packages of cornbread mix.  "));
    }

    [Fact]
    public void Normalize_RemovesHeadingImmediatelyBeforeRecipeText()
    {
        Assert.Equal(
            "Heat oven to 350. Whisk eggs together.",
            RecipeInstructionNormalizer.Normalize(
                "InstructionsHeat oven to 350. Whisk eggs together."));
    }

    [Fact]
    public void Normalize_RemovesHeadingWithColon()
    {
        Assert.Equal(
            "Press the Saute button on the Instant Pot.",
            RecipeInstructionNormalizer.Normalize(
                "Instructions:\tPress the Saute button on the Instant Pot."));
    }

    [Fact]
    public void Normalize_LeavesInstructionsWithoutHeadingUnchanged()
    {
        Assert.Equal(
            "Mix the ingredients, then bake.",
            RecipeInstructionNormalizer.Normalize(
                "  Mix the ingredients, then bake.  "));
    }

    [Fact]
    public void Normalize_LeavesNaturalUseOfInstructionsInsideRecipe()
    {
        const string recipe =
            "Mix the ingredients. Follow the package instructions, then bake.";

        Assert.Equal(recipe, RecipeInstructionNormalizer.Normalize(recipe));
    }

    [Fact]
    public void Normalize_PreservesOrderedListStepsAndDecodesEntities()
    {
        Assert.Equal(
            "Boil the milk.\nAdd salt & pepper.",
            RecipeInstructionNormalizer.Normalize(
                "<ol><li>Boil the milk.</li><li>Add salt &amp; pepper.</li></ol>"));
    }

    [Fact]
    public void Normalize_PreservesNumberedStepsInsideParagraphs()
    {
        Assert.Equal(
            "1. Whisk the eggs.\n2. Cook until set.",
            RecipeInstructionNormalizer.Normalize(
                "<p>1. Whisk the eggs.<br>2. Cook until set.</p>"));
    }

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

    [Theory]
    [InlineData("<a href=\"https://example.com/recipe\">View the full recipe</a>")]
    [InlineData("https://example.com/recipe")]
    public void Normalize_DoesNotReturnLinkOnlyContentAsCookingInstructions(
        string instructions)
    {
        Assert.Null(RecipeInstructionNormalizer.Normalize(instructions));
    }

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
