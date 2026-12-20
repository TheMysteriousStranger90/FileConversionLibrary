namespace FileConversionLibrary.Models.Options;

/// <summary>Options for CSV to YAML and XML to YAML conversions.</summary>
public class YamlConversionOptions : ConversionOptions
{
    /// <summary>
    /// Shape of the CSV to YAML document: "Array", "Dictionary", "Hierarchical" or "Grouped" (needs the
    /// "groupByColumn" custom property). Case-insensitive; an unknown value throws <see cref="ArgumentException"/>.
    /// CSV to YAML only; XML to YAML always mirrors the document tree. Default: "Array".
    /// </summary>
    public string Structure { get; set; } = "Array";

    /// <summary>
    /// Naming of keys: "Original", "CamelCase", "SnakeCase", "KebabCase" or "LowerCase".
    /// Case-insensitive; an unknown value throws <see cref="ArgumentException"/>. Default: "Original".
    /// </summary>
    public string NamingConvention { get; set; } = "Original";

    /// <summary>
    /// Whether numbers, booleans and (CSV only) ISO-like dates are written as typed YAML scalars. Parsing is
    /// culture-invariant. Default: <see langword="true"/>.
    /// </summary>
    public bool ConvertDataTypes { get; set; } = true;

    /// <summary>Whether XML comments are kept. XML to YAML only. Default: <see langword="true"/>.</summary>
    public bool IncludeComments { get; set; } = true;

    /// <summary>
    /// Whether a "metadata" block (source, row and column counts, column types, UTC timestamp) is written
    /// before the data. CSV to YAML only. Default: <see langword="false"/> (in 1.8 the default was
    /// <see langword="true"/>, but the block was never written).
    /// </summary>
    public bool IncludeMetadata { get; set; } = false;

    /// <summary>Indentation in spaces, from 2 to 9. Default: 2.</summary>
    public int IndentSize { get; set; } = 2;

    /// <summary>Whether keys are sorted alphabetically (ordinal). Default: <see langword="false"/>.</summary>
    public bool SortKeys { get; set; } = false;
}
