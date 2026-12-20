namespace FileConversionLibrary.Models.Options;

/// <summary>Options for CSV to XML conversions.</summary>
public class XmlConversionOptions : ConversionOptions
{
    /// <summary>
    /// Layout of each row: "Elements" (one child element per column), "Attributes", "Mixed" or "Hierarchical".
    /// Case-insensitive; an unknown value throws <see cref="ArgumentException"/>. Default: "Elements".
    /// </summary>
    public string OutputFormat { get; set; } = "Elements";

    /// <summary>Whether values with markup characters are written as CDATA sections. Default: <see langword="true"/>.</summary>
    public bool UseCData { get; set; } = true;

    /// <summary>Whether the root element gets a "generated" attribute with the UTC time. Default: <see langword="false"/>.</summary>
    public bool IncludeTimestamp { get; set; } = false;

    /// <summary>Whether each row gets a row-number attribute. Default: <see langword="false"/>.</summary>
    public bool IncludeRowNumbers { get; set; } = false;

    /// <summary>
    /// Naming of element and attribute names: "Original", "CamelCase", "PascalCase", "KebabCase" or "SnakeCase".
    /// Case-insensitive; an unknown value throws <see cref="ArgumentException"/>. Default: "Original".
    /// </summary>
    public string NamingConvention { get; set; } = "Original";

    /// <summary>Whether an XML comment describing the source is added before the root element. Default: <see langword="false"/>.</summary>
    public bool AddComments { get; set; } = false;

    /// <summary>Whether the root element gets "totalRows" and "totalColumns" attributes. Default: <see langword="false"/>.</summary>
    public bool IncludeMetadata { get; set; } = false;
}
