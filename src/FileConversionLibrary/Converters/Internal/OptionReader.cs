namespace FileConversionLibrary.Converters.Internal;

/// <summary>
/// Helpers for the <c>Dictionary&lt;string, object&gt;</c> option bags that converters receive.
/// </summary>
internal static class OptionReader
{
    /// <summary>
    /// Key under which <see cref="InMemoryConverter"/> passes the names of the typed options the caller set
    /// explicitly. When it is absent (a hand-built dictionary), every present key counts as explicit.
    /// </summary>
    internal const string ExplicitOptionsKey = "__explicitOptions";

    /// <summary>
    /// Reads an enum option given either as the enum value itself or as its name (case-insensitive),
    /// which is how the typed <c>*ConversionOptions</c> classes expose it.
    /// </summary>
    /// <exception cref="ArgumentException">The option is a string that names no value of <typeparamref name="TEnum"/>.</exception>
    internal static bool TryGetEnum<TEnum>(IReadOnlyDictionary<string, object> options, string key, out TEnum value)
        where TEnum : struct, Enum
    {
        value = default;
        if (!options.TryGetValue(key, out var raw))
        {
            return false;
        }

        switch (raw)
        {
            case TEnum typed:
                value = typed;
                return true;
            case string text when Enum.TryParse(text.Trim(), ignoreCase: true, out value) &&
                                  Enum.IsDefined(value):
                return true;
            case string text:
                throw new ArgumentException(
                    $"'{text}' is not a valid value for the '{key}' option. Valid values: " +
                    string.Join(", ", Enum.GetNames<TEnum>()) + ".", nameof(options));
            default:
                return false;
        }
    }

    /// <summary>Whether the caller set <paramref name="key"/> explicitly rather than inheriting a default.</summary>
    internal static bool IsExplicit(IReadOnlyDictionary<string, object> options, string key) =>
        options.TryGetValue(ExplicitOptionsKey, out var marker) && marker is IReadOnlySet<string> explicitKeys
            ? explicitKeys.Contains(key)
            : options.ContainsKey(key);

    /// <summary>A boolean option that is only <see langword="true"/> when the caller asked for it.</summary>
    internal static bool IsExplicitlyTrue(IReadOnlyDictionary<string, object> options, string key) =>
        IsExplicit(options, key) && options.TryGetValue(key, out var raw) && raw is true;

    /// <summary>A string option that is only used when the caller set it explicitly.</summary>
    internal static string? GetExplicitString(IReadOnlyDictionary<string, object> options, string key) =>
        IsExplicit(options, key) && options.TryGetValue(key, out var raw) && raw is string text ? text : null;
}
