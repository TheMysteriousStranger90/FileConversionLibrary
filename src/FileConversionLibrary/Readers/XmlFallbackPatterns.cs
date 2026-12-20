using System.Text.RegularExpressions;

namespace FileConversionLibrary.Readers;

/// <summary>
/// Patterns for the lenient fallback parser of malformed XML. Every pattern has a match timeout,
/// so crafted input cannot make the lazy, backtracking element pattern run unbounded (ReDoS).
/// </summary>
internal static partial class XmlFallbackPatterns
{
    private const int TimeoutMilliseconds = 2000;

    [GeneratedRegex(@"[^\u0009\u000A\u000D\u0020-\uFFFF]", RegexOptions.None, TimeoutMilliseconds)]
    internal static partial Regex InvalidXmlCharacters();

    [GeneratedRegex(@"<([a-zA-Z0-9_:\-\.]+)(?:\s+[^>]*)?>(.*?)</\1>", RegexOptions.Singleline, TimeoutMilliseconds)]
    internal static partial Regex ElementWithContent();

    [GeneratedRegex(@"\s+([a-zA-Z0-9_:\-\.]+)=(?:'([^']*)'|""([^""]*)"")", RegexOptions.None, TimeoutMilliseconds)]
    internal static partial Regex Attribute();
}
