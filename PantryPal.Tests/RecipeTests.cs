using PantryPal.Models;
using System.Text.Json;

namespace PantryPal.Tests;

// Verifies recipe instruction parsing and pantry-match text without network access.
public class RecipeTests
{
    // Converts stored ordered-list HTML into numbered text for the cooking guide.
    [Fact]
    public void Steps_TurnsHtmlIntoNumberedSteps()
    {
        var recipe = new RecipeSearchResult
        {
            Instructions = "<ol><li>Boil the milk.</li><li>Add salt &amp; pepper.</li></ol>"
        };

        Assert.Equal(["1. Boil the milk.", "2. Add salt & pepper."], recipe.Steps);
    }

    // Confirms markup, entities, and line breaks are normalized into readable steps.
    [Fact]
    public void GetInstructionSteps_HandlesHtmlFormattingAndEntities()
    {
        var recipe = new RecipeSearchResult
        {
            Instructions =
                "<ol><li>Mix <strong>flour</strong> &amp; water.</li>" +
                "<li>Heat for 5 minutes.<br>Stir often.</li></ol>" +
                "<p>Serve&nbsp;warm.</p>"
        };

        Assert.Equal(
            ["Mix flour & water.", "Heat for 5 minutes.", "Stir often.", "Serve warm."],
            recipe.GetInstructionSteps());
    }

    // Ensures API deserialization preserves the original instructions and parsed steps.
    [Fact]
    public void Instructions_ArePreservedWhenDeserializingApiRecipeResponse()
    {
        const string json = """
            {
              "recipeID": 123,
              "title": "Soup",
              "instructions": "<ol><li>Simmer for 20 minutes.</li></ol>"
            }
            """;

        var recipe = JsonSerializer.Deserialize<RecipeSearchResult>(
            json,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(recipe);
        Assert.Equal(
            "<ol><li>Simmer for 20 minutes.</li></ol>",
            recipe.Instructions);
        Assert.Equal(["Simmer for 20 minutes."], recipe.GetInstructionSteps());
    }

    // An "Instructions" heading at the start is dropped, even when glued to step one.
    [Theory]
    [InlineData("Instructions\n\nHeat oven to 350.\n\nServe.")]
    [InlineData("InstructionsHeat oven to 350.Serve.")]
    public void GetInstructionSteps_DropsLeadingInstructionsHeading(string instructions)
    {
        var recipe = new RecipeSearchResult { Instructions = instructions };

        Assert.Equal(["Heat oven to 350.", "Serve."], recipe.GetInstructionSteps());
    }

    // Source numbering is removed because the cooking page adds its own numbers.
    [Fact]
    public void GetInstructionSteps_RemovesSourceNumbering()
    {
        var recipe = new RecipeSearchResult
        {
            Instructions = "Step 1: Boil water.Step 2: Add pasta.\n3. Drain and add 1.5 cups sauce."
        };

        Assert.Equal(
            ["Boil water.", "Add pasta.", "Drain and add 1.5 cups sauce."],
            recipe.GetInstructionSteps());
    }

    // Section headings are joined to the following step instead of becoming their own step.
    [Fact]
    public void GetInstructionSteps_JoinsSectionHeadingsToNextStep()
    {
        var recipe = new RecipeSearchResult
        {
            Instructions = "<ol><li>For the cake:</li><li>Mix the flour.</li><li>FROSTING</li><li>Beat the butter.</li></ol>"
        };

        Assert.Equal(
            ["For the cake: Mix the flour.", "FROSTING: Beat the butter."],
            recipe.GetInstructionSteps());
    }

    // Very long paragraphs are cut into smaller groups of whole sentences.
    [Fact]
    public void GetInstructionSteps_SplitsVeryLongParagraphs()
    {
        var sentence = "Stir the sauce slowly over low heat until it thickens a little more.";
        var recipe = new RecipeSearchResult
        {
            Instructions = string.Join(" ", Enumerable.Repeat(sentence, 10))
        };

        var steps = recipe.GetInstructionSteps();

        Assert.True(steps.Count > 1);
        Assert.All(steps, step => Assert.True(step.Length <= 300));
        Assert.All(steps, step => Assert.EndsWith(".", step));
    }

    // Pantry names show in start case on screen but the saved name is unchanged.
    [Fact]
    public void PantryItem_DisplayNameUsesStartCase()
    {
        var item = new PantryItem { Name = "bread crumbs" };

        Assert.Equal("Bread Crumbs", item.DisplayName);
        Assert.Equal("bread crumbs", item.Name);
    }

    // Missing instructions produce an empty step list instead of a parsing error.
    [Fact]
    public void Steps_IsEmptyWithoutInstructions()
    {
        Assert.Empty(new RecipeSearchResult().Steps);
    }

    // Empty or non-readable HTML should not create blank instruction cards.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<p> &nbsp; </p>")]
    public void GetInstructionSteps_IsEmptyWithoutReadableInstructions(string? instructions)
    {
        var recipe = new RecipeSearchResult { Instructions = instructions };

        Assert.Empty(recipe.GetInstructionSteps());
    }

    // Confirms the recipe card reports pantry matches and missing ingredients accurately.
    [Fact]
    public void MatchText_CountsIngredients()
    {
        var recipe = new RecipeSearchResult
        {
            MatchingIngredients = ["eggs", "milk"],
            MissingIngredients = ["flour"]
        };

        Assert.Equal("Uses 2 of your ingredients, needs 1 more", recipe.MatchText);
    }
}
