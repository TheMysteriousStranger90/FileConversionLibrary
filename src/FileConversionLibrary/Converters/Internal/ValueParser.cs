using System.Globalization;

namespace FileConversionLibrary.Converters.Internal;

/// <summary>
/// Culture-invariant inference of typed values from text cells. The result never depends on the
/// machine's culture, and numbers are tried before dates, so "1.5" or "3.14" can never become a date.
/// </summary>
internal static class ValueParser
{
    private const DateTimeStyles DateStyles = DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.RoundtripKind;

    /// <summary>
    /// Returns an <see cref="int"/>, <see cref="long"/>, <see cref="double"/>, <see cref="bool"/> or
    /// <see cref="DateTime"/> when the text unambiguously is one, otherwise the original string.
    /// </summary>
    /// <param name="value">The cell text.</param>
    /// <param name="dateFormat">An exact date format to try first, or <see langword="null"/>.</param>
    /// <param name="parseDates">Whether dates are inferred at all.</param>
    internal static object Parse(string value, string? dateFormat = null, bool parseDates = true)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        if (parseDates && !string.IsNullOrEmpty(dateFormat) &&
            DateTime.TryParseExact(value, dateFormat, CultureInfo.InvariantCulture, DateStyles, out var exactDate))
        {
            return exactDate;
        }

        if (TryParseInteger(value, out var integer))
        {
            return integer;
        }

        if (IsPlainInteger(value))
        {
            // Integer-looking text that must stay text: leading zeros ("007", zip codes) or
            // too many digits for a long (IDs, card-like numbers) would be corrupted as numbers.
            return value;
        }

        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
            double.IsFinite(number))
        {
            return number;
        }

        if (bool.TryParse(value, out var boolean))
        {
            return boolean;
        }

        if (parseDates && string.IsNullOrEmpty(dateFormat) && LooksLikeDate(value) &&
            DateTime.TryParse(value, CultureInfo.InvariantCulture, DateStyles, out var date))
        {
            return date;
        }

        return value;
    }

    /// <summary>Whether <paramref name="value"/> is a number by the same rules as <see cref="Parse"/>.</summary>
    internal static bool IsNumber(string value) =>
        Parse(value, parseDates: false) is int or long or double;

    /// <summary>Whether <paramref name="value"/> is an integer by the same rules as <see cref="Parse"/>.</summary>
    internal static bool IsInteger(string value) =>
        Parse(value, parseDates: false) is int or long;

    /// <summary>Whether <paramref name="value"/> is a date by the same rules as <see cref="Parse"/>.</summary>
    internal static bool IsDate(string value, string? dateFormat = null) =>
        Parse(value, dateFormat) is DateTime;

    /// <summary>Formats a parsed value for text output (XML, YAML) independently of the current culture.</summary>
    internal static string Format(object? value, string? dateFormat = null) => value switch
    {
        null => string.Empty,
        bool b => b ? "true" : "false",
        DateTime d when !string.IsNullOrEmpty(dateFormat) => d.ToString(dateFormat, CultureInfo.InvariantCulture),
        DateTime d => FormatIsoDate(d),
        double d => d.ToString("R", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };

    /// <summary>
    /// ISO 8601: the "Z" suffix only for UTC values, a date-only value without a time part when it has none.
    /// </summary>
    internal static string FormatIsoDate(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
        DateTimeKind.Local => value.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture),
        _ => value.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)
    };

    private static bool TryParseInteger(string value, out object result)
    {
        result = value;
        var trimmed = value.Trim();
        var digits = trimmed.TrimStart('+', '-');
        if (digits.Length > 1 && digits[0] == '0')
        {
            return false;
        }

        if (!long.TryParse(trimmed, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
        {
            return false;
        }

        result = number is >= int.MinValue and <= int.MaxValue ? (int)number : number;
        return true;
    }

    private static bool IsPlainInteger(string value)
    {
        var digits = value.Trim().TrimStart('+', '-');
        return digits.Length > 0 && digits.All(char.IsAsciiDigit);
    }

    // A date must carry a four-digit year: "1,5", "10/12" or "3.14" are never dates,
    // while "2024-01-15", "01/15/2024" and "15 Jan 2024 10:30" still are.
    private static bool LooksLikeDate(string value)
    {
        int run = 0;
        foreach (var c in value)
        {
            run = char.IsAsciiDigit(c) ? run + 1 : 0;
            if (run == 4)
            {
                return true;
            }
        }

        return false;
    }
}
