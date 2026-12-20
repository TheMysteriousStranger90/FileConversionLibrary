namespace FileConversionLibrary.Converters.Internal;

/// <summary>Key naming conventions shared by the YAML converters.</summary>
internal static class KeyNaming
{
    private static readonly char[] WordSeparators = [' ', '_', '-'];

    internal static string ToCamelCase(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return input;
        }

        var words = input.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return input;
        }

        if (words.Length == 1)
        {
            // A single word may already be camelCase or PascalCase ("firstName", "FirstName"):
            // only its first letter changes, so the inner word boundaries survive.
            return char.ToLowerInvariant(words[0][0]) + words[0][1..];
        }

        var result = words[0].ToLowerInvariant();
        for (int i = 1; i < words.Length; i++)
        {
            result += char.ToUpperInvariant(words[i][0]) + words[i][1..].ToLowerInvariant();
        }

        return result;
    }

    internal static string ToSnakeCase(string input) =>
        input.ToLowerInvariant().Replace(' ', '_').Replace('-', '_');

    internal static string ToKebabCase(string input) =>
        input.ToLowerInvariant().Replace(' ', '-').Replace('_', '-');
}
