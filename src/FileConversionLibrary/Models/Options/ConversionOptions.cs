namespace FileConversionLibrary.Models.Options;

/// <summary>
/// Base class of the per-format conversion options. The stream API uses <see cref="SourceFormat"/> and
/// <see cref="TargetFormat"/> to pick the conversion; file and in-memory conversions ignore them.
/// </summary>
public class ConversionOptions
{
    private readonly HashSet<string> _explicitlySet = new(StringComparer.Ordinal);

    /// <summary>Source format for the stream API: <c>csv</c> or <c>xml</c>.</summary>
    public string SourceFormat { get; set; } = string.Empty;

    /// <summary>Target format for the stream API: <c>json</c>, <c>xml</c>, <c>yaml</c>, <c>csv</c>, <c>pdf</c> or <c>word</c>.</summary>
    public string TargetFormat { get; set; } = string.Empty;

    /// <summary>
    /// Extra converter-specific settings that have no typed property, keyed by camelCase name
    /// (for example <c>rootElementName</c> for CSV to XML). They override typed properties with the same name.
    /// </summary>
    public Dictionary<string, object> CustomProperties { get; set; } = new();

    /// <summary>Names (PascalCase) of the tracked properties the caller assigned, whatever the value.</summary>
    internal IReadOnlySet<string> ExplicitlySetProperties => _explicitlySet;

    /// <summary>
    /// Records that a property was assigned. Only properties whose default would otherwise add output
    /// to a conversion that did not produce it in 1.8 are tracked.
    /// </summary>
    private protected void MarkExplicitlySet(string propertyName) => _explicitlySet.Add(propertyName);
}
