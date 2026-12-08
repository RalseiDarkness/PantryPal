using System.Net;
using System.Text.RegularExpressions;

namespace PantryPal.Api.Services;

// Converts stored recipe instruction text into readable API output without changing recipe content.
internal static class RecipeInstructionNormalizer
{
    // Detect linked source pages so link labels are not mistaken for cooking steps.
    private static readonly Regex AnchorElement = new(
        @"<a\b[^>]*>.*?</a>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

    // Keep paragraph breaks visible after removing the HTML tags.
    private static readonly Regex ParagraphTag = new(
        @"</?\s*p\b[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Turn explicit HTML line breaks into readable line boundaries.
    private static readonly Regex LineBreakTag = new(
        @"<\s*br\b[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Keep list item text together; its closing tag adds the step boundary.
    private static readonly Regex OpeningListItemTag = new(
        @"<\s*li\b[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Separate each list item so individual cooking steps remain distinct.
    private static readonly Regex ClosingListItemTag = new(
        @"</\s*li\s*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Preserve boundaries around lists and other block-level HTML elements.
    private static readonly Regex ListContainerTag = new(
        @"</?\s*(?:ol|ul|div|section|article|h[1-6]|blockquote|pre|tr|td)\b[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Remove remaining inline or unrecognized HTML after preserving block boundaries.
    private static readonly Regex HtmlTag = new(
        @"<[^>]*>",
        RegexOptions.Singleline | RegexOptions.CultureInvariant);

    // Collapse whitespace within a line without collapsing the line boundaries.
    private static readonly Regex NonNewlineWhitespace = new(
        @"[^\S\n]+",
        RegexOptions.CultureInvariant);

    // Remove padding spaces around line breaks introduced from HTML.
    private static readonly Regex SpacesAroundNewlines = new(
        @" *\n *",
        RegexOptions.CultureInvariant);

    // Limit excessive blank lines while retaining paragraph separation.
    private static readonly Regex RepeatedNewlines = new(
        @"\n{3,}",
        RegexOptions.CultureInvariant);

    // Converts HTML and heading-prefixed instructions into trimmed, readable text.
    internal static string? Normalize(string? instructions)
    {
        if (instructions is null)
        {
            return null;
        }

        var source = instructions.Trim();
        if (source.Length == 0)
        {
            return string.Empty;
        }

        // Avoid returning a link label or bare recipe-page URL as though it were a step.
        if (ContainsOnlyLinks(source))
        {
            return null;
        }

        // Replace structural tags with boundaries before stripping markup, then decode entities.
        var text = LineBreakTag.Replace(source, "\n");
        text = ParagraphTag.Replace(text, "\n\n");
        text = OpeningListItemTag.Replace(text, string.Empty);
        text = ClosingListItemTag.Replace(text, "\n");
        text = ListContainerTag.Replace(text, "\n");
        text = HtmlTag.Replace(text, string.Empty);
        text = WebUtility.HtmlDecode(text)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
        text = NonNewlineWhitespace.Replace(text, " ");
        text = SpacesAroundNewlines.Replace(text, "\n");
        text = RepeatedNewlines.Replace(text, "\n\n").Trim();

        return RemoveLeadingHeading(text);
    }

    // Reports whether content contains only linked text or a bare source URL.
    private static bool ContainsOnlyLinks(string content)
    {
        var textWithoutLinks = AnchorElement.Replace(content, string.Empty);
        textWithoutLinks = HtmlTag.Replace(textWithoutLinks, string.Empty);
        if (string.IsNullOrWhiteSpace(WebUtility.HtmlDecode(textWithoutLinks)))
        {
            return true;
        }

        var readableText = WebUtility.HtmlDecode(HtmlTag.Replace(content, string.Empty)).Trim();
        return Uri.TryCreate(readableText, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    // Removes only a heading at the beginning, leaving later uses of "instructions" untouched.
    private static string RemoveLeadingHeading(string text)
    {
        const string heading = "Instructions";
        if (!text.StartsWith(heading, StringComparison.OrdinalIgnoreCase))
        {
            return text;
        }

        if (text.Length == heading.Length)
        {
            return string.Empty;
        }

        var separator = text[heading.Length];
        // Uppercase immediately after the heading supports joined forms like "InstructionsHeat".
        var isHeading = char.IsWhiteSpace(separator) ||
            separator == ':' ||
            char.IsUpper(separator);
        if (!isHeading)
        {
            return text;
        }

        var contentStart = heading.Length;
        if (separator == ':')
        {
            contentStart++;
        }

        return text[contentStart..].Trim();
    }
}
