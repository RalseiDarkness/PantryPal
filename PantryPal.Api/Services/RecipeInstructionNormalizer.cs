using System.Net;
using System.Text.RegularExpressions;

namespace PantryPal.Api.Services;

internal static class RecipeInstructionNormalizer
{
    private static readonly Regex AnchorElement = new(
        @"<a\b[^>]*>.*?</a>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

    private static readonly Regex ParagraphTag = new(
        @"</?\s*p\b[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex LineBreakTag = new(
        @"<\s*br\b[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex OpeningListItemTag = new(
        @"<\s*li\b[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex ClosingListItemTag = new(
        @"</\s*li\s*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex ListContainerTag = new(
        @"</?\s*(?:ol|ul|div|section|article|h[1-6]|blockquote|pre|tr|td)\b[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex HtmlTag = new(
        @"<[^>]*>",
        RegexOptions.Singleline | RegexOptions.CultureInvariant);

    private static readonly Regex NonNewlineWhitespace = new(
        @"[^\S\n]+",
        RegexOptions.CultureInvariant);

    private static readonly Regex SpacesAroundNewlines = new(
        @" *\n *",
        RegexOptions.CultureInvariant);

    private static readonly Regex RepeatedNewlines = new(
        @"\n{3,}",
        RegexOptions.CultureInvariant);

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

        if (ContainsOnlyLinks(source))
        {
            return null;
        }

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
