
using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using PantryPal.Api.Data;
using PantryPal.Api.Models;

namespace PantryPal.Api.Services;

// Defines the SQL-backed ingredient resolution and recipe lookup operations used
// by the recommendation and detail-analysis services.

public interface IRecipeRecommendationDataSource
{
    // Returns database names for the supplied ingredient IDs.
    Task<List<string>> GetIngredientNamesAsync(
        IReadOnlyCollection<int> ingredientIds,
        CancellationToken cancellationToken = default);

    // Resolves submitted pantry names to database IDs and reports names that did
    // not match, so callers can reject incomplete ingredient context.
    Task<ResolvedIngredientNames> ResolveIngredientNamesAsync(
        IReadOnlyCollection<string> ingredientNames,
        CancellationToken cancellationToken = default);

    // Returns recipes ranked by pantry overlap, with both matched and missing
    // ingredient names populated.
    Task<List<RecipeSearchResult>> GetMatchingRecipesAsync(
        IReadOnlyCollection<int> ingredientIds,
        IReadOnlyCollection<string> ingredientNames,
        CancellationToken cancellationToken = default,
        int? maximumResults = null);
}

// The result of resolving pantry ingredient names against the database.
public sealed class ResolvedIngredientNames
{
    // Database IDs associated with the submitted names.
    public List<int> IngredientIds { get; set; } = [];

    // Canonical ingredient names returned by SQL.
    public List<string> ResolvedNames { get; set; } = [];

    // Submitted names that did not match a database ingredient.
    public List<string> UnknownNames { get; set; } = [];
}

// Performs ingredient and recipe queries against Azure SQL. The MAUI client
// communicates through the API and never opens these connections directly.
public class RecipeService : IRecipeRecommendationDataSource
{
    private readonly SqlConnectionFactory _sqlFactory;

    // Creates the data source with the shared SQL connection factory.
    public RecipeService(SqlConnectionFactory sqlFactory)
    {
        _sqlFactory = sqlFactory;
    }

    // Removes repeated IDs without changing their first-seen order.
    internal static int[] NormalizeIngredientIds(
        IReadOnlyCollection<int> ingredientIds)
    {
        ArgumentNullException.ThrowIfNull(ingredientIds);
        return ingredientIds.Distinct().ToArray();
    }

    // Finds up to ten matching ingredient names, ranked so exact and prefix
    // matches appear before general contains-matches.
    public async Task<List<IngredientSuggestion>> SearchIngredientsAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        var suggestions = new List<IngredientSuggestion>();
        await using var connection =
            await _sqlFactory.CreateConnectionAsync(cancellationToken);

        // Rank exact names and prefixes before contains-matches, then expand a
        // displayed name to all IDs that share that exact database spelling.
        var escapedQuery = EscapeLikePattern(query.Trim());
        const string sql = """
            WITH MatchingNames AS (
                SELECT
                    IngredientName COLLATE Latin1_General_100_BIN2 AS NameKey,
                    DATALENGTH(IngredientName) AS NameByteLength,
                    MIN(CASE
                        WHEN IngredientName COLLATE Latin1_General_100_CI_AS =
                                @ExactQuery COLLATE Latin1_General_100_CI_AS
                            AND DATALENGTH(IngredientName) = DATALENGTH(@ExactQuery)
                            THEN 0
                        WHEN IngredientName COLLATE Latin1_General_100_CI_AS
                            LIKE @PrefixPattern ESCAPE '\' THEN 1
                        WHEN IngredientName COLLATE Latin1_General_100_CI_AS
                            LIKE @WordPrefixPattern ESCAPE '\' THEN 2
                        ELSE 3
                    END) AS MatchRank,
                    MIN(IngredientID) AS DisplayIngredientID
                FROM Ingredients
                WHERE IngredientName COLLATE Latin1_General_100_CI_AS
                    LIKE @ContainsPattern ESCAPE '\'
                GROUP BY
                    IngredientName COLLATE Latin1_General_100_BIN2,
                    DATALENGTH(IngredientName)
            ),
            TopNames AS (
                SELECT TOP (10)
                    NameKey,
                    NameByteLength,
                    MatchRank,
                    DisplayIngredientID
                FROM MatchingNames
                ORDER BY MatchRank, NameKey, NameByteLength, DisplayIngredientID
            ),
            SelectedNames AS (
                SELECT
                    ROW_NUMBER() OVER (
                        ORDER BY
                            names.MatchRank,
                            names.NameKey,
                            names.NameByteLength,
                            names.DisplayIngredientID
                    ) AS NameOrdinal,
                    displayName.IngredientName,
                    names.NameKey,
                    names.NameByteLength
                FROM TopNames AS names
                INNER JOIN Ingredients AS displayName
                    ON displayName.IngredientID = names.DisplayIngredientID
            )
            SELECT
                selected.NameOrdinal,
                selected.IngredientName,
                ingredient.IngredientID,
                ingredient.ImageURL
            FROM SelectedNames AS selected
            INNER JOIN Ingredients AS ingredient
                ON ingredient.IngredientName COLLATE Latin1_General_100_BIN2
                    = selected.NameKey
                    AND DATALENGTH(ingredient.IngredientName) =
                        selected.NameByteLength
            ORDER BY selected.NameOrdinal, ingredient.IngredientID;
            """;

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@ExactQuery", SqlDbType.NVarChar, 100)
            .Value = query.Trim();
        command.Parameters.Add("@PrefixPattern", SqlDbType.NVarChar, 202)
            .Value = $"{escapedQuery}%";
        command.Parameters.Add("@WordPrefixPattern", SqlDbType.NVarChar, 214)
            .Value = $"%[^a-zA-Z0-9]{escapedQuery}%";
        command.Parameters.Add("@ContainsPattern", SqlDbType.NVarChar, 402)
            .Value = $"%{escapedQuery}%";

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        long currentNameOrdinal = 0;
        string? currentName = null;
        string? currentImageURL = null;
        List<int>? currentIngredientIds = null;

        while (await reader.ReadAsync(cancellationToken))
        {
            var nameOrdinal = reader.GetInt64(0);
            if (nameOrdinal != currentNameOrdinal)
            {
                if (currentName is not null && currentIngredientIds is not null)
                {
                    suggestions.Add(new IngredientSuggestion(
                        currentName,
                        currentIngredientIds,
                        currentImageURL));
                }

                currentNameOrdinal = nameOrdinal;
                currentName = reader.GetString(1);
                currentImageURL = null;
                currentIngredientIds = [];
            }

            currentIngredientIds!.Add(reader.GetInt32(2));
            if (currentImageURL is null && !reader.IsDBNull(3))
            {
                string imageURL = reader.GetString(3);
                if (!string.IsNullOrWhiteSpace(imageURL))
                {
                    currentImageURL = imageURL;
                }
            }
        }

        if (currentName is not null && currentIngredientIds is not null)
        {
            suggestions.Add(new IngredientSuggestion(
                currentName,
                currentIngredientIds,
                currentImageURL));
        }

        return suggestions;
    }

    // Returns one optional image URL for each submitted pantry name. Missing
    // database images remain null so the client can keep its existing fallback.
    public async Task<Dictionary<string, string?>> GetIngredientImageUrlsAsync(
        IReadOnlyCollection<string> ingredientNames,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ingredientNames);

        var submittedNames = ingredientNames
            .Select(name => name.Trim())
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var imageUrls = new Dictionary<string, string?>(
            StringComparer.OrdinalIgnoreCase);

        if (submittedNames.Length == 0)
        {
            return imageUrls;
        }

        await using var connection =
            await _sqlFactory.CreateConnectionAsync(cancellationToken);

        const string sql = """
            SELECT submitted.[value] AS IngredientName, matched.ImageURL
            FROM OPENJSON(@IngredientNamesJson) AS submitted
            OUTER APPLY (
                SELECT TOP (1) ingredient.ImageURL
                FROM Ingredients AS ingredient
                WHERE ingredient.IngredientName
                    COLLATE Latin1_General_100_CI_AS =
                    CONVERT(nvarchar(4000), submitted.[value])
                    COLLATE Latin1_General_100_CI_AS
                ORDER BY
                    CASE
                        WHEN NULLIF(LTRIM(RTRIM(ingredient.ImageURL)), N'') IS NULL
                            THEN 1
                        ELSE 0
                    END,
                    ingredient.IngredientID
            ) AS matched
            ORDER BY TRY_CONVERT(int, submitted.[key]);
            """;

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@IngredientNamesJson", SqlDbType.NVarChar, -1)
            .Value = JsonSerializer.Serialize(submittedNames);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            imageUrls[reader.GetString(0)] =
                reader.IsDBNull(1) ? null : reader.GetString(1);
        }

        return imageUrls;
    }

    // Looks up canonical SQL names for a set of ingredient IDs.
    public async Task<List<string>> GetIngredientNamesAsync(
        IReadOnlyCollection<int> ingredientIds,
        CancellationToken cancellationToken = default)
    {
        var distinctIngredientIds = NormalizeIngredientIds(ingredientIds);
        var names = new List<string>();
        await using var connection =
            await _sqlFactory.CreateConnectionAsync(cancellationToken);

        const string sql = """
            SELECT i.IngredientName
            FROM OPENJSON(@IngredientIdsJson)
            WITH (IngredientID int '$') AS selected
            INNER JOIN Ingredients AS i
                ON i.IngredientID = selected.IngredientID
            ORDER BY i.IngredientName;
            """;

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@IngredientIdsJson", SqlDbType.NVarChar, -1)
            .Value = JsonSerializer.Serialize(distinctIngredientIds);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    // Resolves names case-insensitively and returns unknown submissions separately
    // so recommendation callers can provide clear validation feedback.
    public async Task<ResolvedIngredientNames> ResolveIngredientNamesAsync(
        IReadOnlyCollection<string> ingredientNames,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ingredientNames);

        var submittedNames = ingredientNames
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var result = new ResolvedIngredientNames();

        if (submittedNames.Count == 0)
        {
            return result;
        }

        await using var connection =
            await _sqlFactory.CreateConnectionAsync(cancellationToken);

        const string sql = """
            WITH Submitted AS (
                SELECT
                    submittedName,
                    ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS NameOrdinal
                FROM OPENJSON(@SubmittedNamesJson)
                WITH (submittedName nvarchar(4000) '$') AS submitted
            )
            SELECT
                submitted.submittedName,
                submitted.NameOrdinal,
                i.IngredientID,
                i.IngredientName
            FROM Submitted AS submitted
            LEFT JOIN Ingredients AS i
                ON i.IngredientName COLLATE Latin1_General_100_CI_AS =
                    submitted.submittedName COLLATE Latin1_General_100_CI_AS
            ORDER BY submitted.NameOrdinal, i.IngredientID;
            """;

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@SubmittedNamesJson", SqlDbType.NVarChar, -1)
            .Value = JsonSerializer.Serialize(submittedNames);

        var resolvedIds = new HashSet<int>();
        var resolvedNames = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase);
        var matchedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Keep submitted-name matches separate from IDs: one canonical name may
        // map to several database rows, while unknown names must remain reportable.
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var submittedName = reader.GetString(0);
            if (reader.IsDBNull(2))
            {
                continue;
            }

            matchedNames.Add(submittedName);
            resolvedIds.Add(reader.GetInt32(2));
            resolvedNames.TryAdd(
                submittedName,
                reader.GetString(3));
        }

        result.IngredientIds = resolvedIds.ToList();
        result.ResolvedNames = resolvedNames.Values.ToList();
        result.UnknownNames = submittedNames
            .Where(name => !matchedNames.Contains(name))
            .ToList();
        return result;
    }

    // Loads all recipe rows, newest database additions first.
    public async Task<List<Recipe>> GetAllRecipesAsync(
        CancellationToken cancellationToken = default)
    {
        var recipes = new List<Recipe>();

        await using var connection =
            await _sqlFactory.CreateConnectionAsync(cancellationToken);

        const string sql = @"
            SELECT
                RecipeID,
                Title,
                ImageURL,
                ReadyInMinutes,
                Servings,
                SourceUrl,
                Instructions,
                DateAdded
            FROM Recipes
            ORDER BY DateAdded DESC;";

        await using var command = new SqlCommand(sql, connection);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            recipes.Add(new Recipe
            {
                RecipeID = reader.GetInt32(0),
                Title = reader.GetString(1),
                ImageURL = reader.IsDBNull(2) ? null : reader.GetString(2),
                ReadyInMinutes = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                Servings = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                SourceUrl = reader.IsDBNull(5) ? null : reader.GetString(5),
                // Normalize at the API boundary so catalog responses are readable without changing SQL data.
                Instructions = RecipeInstructionNormalizer.Normalize(
                    reader.IsDBNull(6) ? null : reader.GetString(6)),
                DateAdded = reader.GetDateTime(7)
            });
        }

        return recipes;
    }

    // Combines ingredient IDs or names into one selected pantry set, then returns
    // SQL-ranked recipes with matched and missing ingredient names. maximumResults
    // is optional; when supplied it caps the result list without changing ranking.
    public async Task<List<RecipeSearchResult>> GetMatchingRecipesAsync(
        IReadOnlyCollection<int> ingredientIds,
        IReadOnlyCollection<string> ingredientNames,
        CancellationToken cancellationToken = default,
        int? maximumResults = null)
    {
        if (maximumResults is <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumResults),
                maximumResults,
                "Maximum results must be greater than zero.");
        }

        var distinctIngredientIds = NormalizeIngredientIds(ingredientIds);
        var recipes = new List<RecipeSearchResult>();

        await using var connection =
            await _sqlFactory.CreateConnectionAsync(cancellationToken);

        // Compare recipe ingredients by exact name and byte length, then use
        // selected-ingredient overlap to rank results and derive missing items.
        const string sql = """
            -- Resolve submitted IDs or names into canonical ingredient names.
            WITH SelectedIngredientNameRows AS (
                SELECT i.IngredientName
                FROM OPENJSON(@IngredientIdsJson)
                WITH (IngredientID int '$') AS selected
                INNER JOIN Ingredients AS i
                    ON i.IngredientID = selected.IngredientID

                UNION ALL

                SELECT i.IngredientName
                FROM OPENJSON(@IngredientNamesJson)
                WITH (IngredientName nvarchar(4000) '$') AS selected
                INNER JOIN Ingredients AS i
                    ON i.IngredientName = LTRIM(RTRIM(selected.IngredientName))
            ),
            SelectedIngredients AS (
                SELECT
                    IngredientName COLLATE Latin1_General_100_BIN2 AS IngredientName,
                    DATALENGTH(IngredientName) AS IngredientNameByteLength
                FROM SelectedIngredientNameRows
                GROUP BY
                    IngredientName COLLATE Latin1_General_100_BIN2,
                    DATALENGTH(IngredientName)
            ),
            RecipeIngredientsByName AS (
                SELECT DISTINCT
                    ri.RecipeID,
                    i.IngredientName COLLATE Latin1_General_100_BIN2 AS IngredientName,
                    DATALENGTH(i.IngredientName) AS IngredientNameByteLength
                FROM RecipeIngredients AS ri
                INNER JOIN Ingredients AS i
                    ON i.IngredientID = ri.IngredientID
            ),
            -- Only recipes with at least one pantry ingredient are returned.
            MatchingRecipes AS (
                SELECT
                    recipeIngredient.RecipeID,
                    COUNT(*) AS MatchingIngredientCount
                FROM RecipeIngredientsByName AS recipeIngredient
                INNER JOIN SelectedIngredients AS selected
                    ON selected.IngredientName = recipeIngredient.IngredientName
                    AND selected.IngredientNameByteLength =
                        recipeIngredient.IngredientNameByteLength
                GROUP BY recipeIngredient.RecipeID
            ),
            RecipeIngredientCounts AS (
                SELECT
                    mr.RecipeID,
                    mr.MatchingIngredientCount,
                    COUNT(*) AS TotalIngredientCount
                FROM MatchingRecipes AS mr
                INNER JOIN RecipeIngredientsByName AS recipeIngredient
                    ON recipeIngredient.RecipeID = mr.RecipeID
                GROUP BY mr.RecipeID, mr.MatchingIngredientCount
            )
            SELECT
                r.RecipeID,
                r.Title,
                r.ImageURL,
                r.ReadyInMinutes,
                r.Servings,
                r.SourceUrl,
                r.Instructions,
                r.DateAdded,
                ric.MatchingIngredientCount,
                -- Match percentage is recipe coverage; missing count is the remaining recipe ingredients.
                ric.TotalIngredientCount - ric.MatchingIngredientCount
                    AS MissingIngredientCount,
                CAST(
                    ric.MatchingIngredientCount * 100.0 /
                    NULLIF(ric.TotalIngredientCount, 0)
                    AS decimal(5, 2)
                ) AS MatchPercentage,
                -- Return the intersection and complement as itemized ingredient names.
                (
                    SELECT recipeIngredient.IngredientName AS [Name]
                    FROM RecipeIngredientsByName AS recipeIngredient
                    INNER JOIN SelectedIngredients AS selected
                        ON selected.IngredientName = recipeIngredient.IngredientName
                        AND selected.IngredientNameByteLength =
                            recipeIngredient.IngredientNameByteLength
                    WHERE recipeIngredient.RecipeID = r.RecipeID
                    ORDER BY recipeIngredient.IngredientName
                    FOR JSON PATH
                ) AS MatchingIngredientsJson,
                (
                    SELECT recipeIngredient.IngredientName AS [Name]
                    FROM RecipeIngredientsByName AS recipeIngredient
                    WHERE recipeIngredient.RecipeID = r.RecipeID
                      AND NOT EXISTS (
                          SELECT 1
                          FROM SelectedIngredients AS selected
                          WHERE selected.IngredientName =
                              recipeIngredient.IngredientName
                            AND selected.IngredientNameByteLength =
                                recipeIngredient.IngredientNameByteLength
                      )
                    ORDER BY recipeIngredient.IngredientName
                    FOR JSON PATH
                ) AS MissingIngredientsJson
            FROM RecipeIngredientCounts AS ric
            INNER JOIN Recipes AS r
                ON r.RecipeID = ric.RecipeID
            ORDER BY
                ric.MatchingIngredientCount DESC,
                MatchPercentage DESC,
                ric.TotalIngredientCount - ric.MatchingIngredientCount ASC,
                r.DateAdded DESC
            """;

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@IngredientIdsJson", SqlDbType.NVarChar, -1)
            .Value = JsonSerializer.Serialize(distinctIngredientIds);
        command.Parameters.Add("@IngredientNamesJson", SqlDbType.NVarChar, -1)
            .Value = JsonSerializer.Serialize(ingredientNames);

        if (maximumResults is not null)
        {
            command.CommandText += "\nOFFSET 0 ROWS FETCH NEXT @MaximumResults ROWS ONLY;";
            command.Parameters.Add("@MaximumResults", SqlDbType.Int)
                .Value = maximumResults.Value;
        }

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        // SQL orders the rows by pantry overlap; map each row and its ingredient lists into the API result model.
        while (await reader.ReadAsync(cancellationToken))
        {
            recipes.Add(new RecipeSearchResult
            {
                RecipeID = reader.GetInt32(0),
                Title = reader.GetString(1),
                ImageURL = reader.IsDBNull(2) ? null : reader.GetString(2),
                ReadyInMinutes = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                Servings = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                SourceUrl = reader.IsDBNull(5) ? null : reader.GetString(5),
                // Use the same normalization for search and recommendation recipe responses.
                Instructions = RecipeInstructionNormalizer.Normalize(
                    reader.IsDBNull(6) ? null : reader.GetString(6)),
                DateAdded = reader.GetDateTime(7),
                MatchingIngredientCount = reader.GetInt32(8),
                MissingIngredientCount = reader.GetInt32(9),
                MatchPercentage = reader.GetDecimal(10),
                MatchingIngredients = DeserializeIngredientNames(
                    reader.IsDBNull(11) ? "[]" : reader.GetString(11)),
                MissingIngredients = DeserializeIngredientNames(
                    reader.IsDBNull(12) ? "[]" : reader.GetString(12))
            });
        }

        return recipes;
    }

    // Converts the SQL query's JSON ingredient lists into names on the recipe result.
    private static List<string> DeserializeIngredientNames(string json)
    {
        return JsonSerializer.Deserialize<List<IngredientNameJson>>(json)?
            .Select(ingredient => ingredient.Name)
            .ToList() ?? [];
    }

    // Escapes SQL LIKE wildcards so searches treat user-provided text literally.
    private static string EscapeLikePattern(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal)
            .Replace("[", "\\[", StringComparison.Ordinal);
    }

    private sealed class IngredientNameJson
    {
        public string Name { get; set; } = string.Empty;
    }
}
