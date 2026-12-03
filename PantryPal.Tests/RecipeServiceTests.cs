using Azure.Core;
using Microsoft.Extensions.Logging.Abstractions;
using PantryPal.Api.Data;
using PantryPal.Api.Services;

namespace PantryPal.Tests;

// Tests SQL service input validation and ID normalization without opening a
// database connection.
public class RecipeServiceTests
{
    // Rejects result limits that cannot produce a useful recipe list.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetMatchingRecipesAsync_RejectsNonPositiveMaximumResults(
        int maximumResults)
    {
        var service = CreateRecipeService();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.GetMatchingRecipesAsync(
                [],
                [],
                maximumResults: maximumResults));
    }

    // Keeps the first-seen order while removing repeated ingredient IDs.
    [Fact]
    public void NormalizeIngredientIds_RemovesDuplicatesAndPreservesOrder()
    {
        var normalized = RecipeService.NormalizeIngredientIds([5, 5, 8, 5]);

        Assert.Equal([5, 8], normalized);
    }

    // Creates the SQL service with a credential that is never used by these validation tests.
    private static RecipeService CreateRecipeService()
    {
        var connectionFactory = new SqlConnectionFactory(
            new UnusedTokenCredential(),
            NullLogger<SqlConnectionFactory>.Instance);
        return new RecipeService(connectionFactory);
    }

    private sealed class UnusedTokenCredential : TokenCredential
    {
        public override AccessToken GetToken(
            TokenRequestContext requestContext,
            CancellationToken cancellationToken)
        {
            throw new InvalidOperationException(
                "The SQL connection must not be opened by this test.");
        }

        public override ValueTask<AccessToken> GetTokenAsync(
            TokenRequestContext requestContext,
            CancellationToken cancellationToken)
        {
            throw new InvalidOperationException(
                "The SQL connection must not be opened by this test.");
        }
    }
}
