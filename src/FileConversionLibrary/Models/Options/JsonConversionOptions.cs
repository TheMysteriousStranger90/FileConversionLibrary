namespace FileConversionLibrary.Models.Options;

/// <summary>
/// Options for CSV to JSON and XML to JSON conversions. XML to JSON converts the whole document tree and
/// uses only <see cref="ConvertValues"/> and <see cref="UseIndentation"/>; the other options shape tabular
/// CSV data and apply to CSV to JSON only.
/// </summary>
public class JsonConversionOptions : ConversionOptions
{
    /// <summary>
    /// Whether numbers, booleans and (CSV only) ISO-like dates are written as typed JSON values instead of strings.
    /// Parsing is culture-invariant; text such as "1,5", "007" or very long digit strings stays a string. Default: <see langword="true"/>.
    /// </summary>
    public bool ConvertValues { get; set; } = true;

    /// <summary>Whether the JSON is indented. Default: <see langword="true"/>.</summary>
    public bool UseIndentation { get; set; } = true;

    /// <summary>Whether each object gets a "_rowNumber" property. CSV to JSON only. Default: <see langword="false"/>.</summary>
    public bool IncludeRowNumbers { get; set; } = false;

    /// <summary>Whether rows are grouped by <see cref="GroupByColumnName"/>. CSV to JSON only. Default: <see langword="false"/>.</summary>
    public bool GroupByColumn { get; set; } = false;

    /// <summary>The column to group by when <see cref="GroupByColumn"/> is set. CSV to JSON only.</summary>
    public string? GroupByColumnName { get; set; }

    /// <summary>
    /// Whether headers containing <see cref="NestedSeparator"/> ("address.city") become nested objects.
    /// CSV to JSON only. Default: <see langword="false"/>.
    /// </summary>
    public bool CreateNestedObjects { get; set; } = false;

    /// <summary>Separator for <see cref="CreateNestedObjects"/>. CSV to JSON only. Default: ".".</summary>
    public string NestedSeparator { get; set; } = ".";

    /// <summary>Whether empty cells are written (as empty strings) instead of omitted. CSV to JSON only. Default: <see langword="false"/>.</summary>
    public bool PreserveEmptyValues { get; set; } = false;

    /// <summary>
    /// An exact date format (for example "dd.MM.yyyy") tried before any other type inference. CSV to JSON only.
    /// </summary>
    public string? DateFormat { get; set; }

    /// <summary>Whether cells containing <see cref="ArrayDelimiter"/> become JSON arrays. CSV to JSON only. Default: <see langword="false"/>.</summary>
    public bool ConvertArrays { get; set; } = false;

    /// <summary>Delimiter for <see cref="ConvertArrays"/>. CSV to JSON only. Default: ";".</summary>
    public string ArrayDelimiter { get; set; } = ";";
}
