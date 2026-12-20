namespace FileConversionLibrary.Models.Options;

/// <summary>Options for CSV to Word and XML to Word (.docx) conversions.</summary>
public class WordConversionOptions : ConversionOptions
{
    private string _title = "CSV Data Export";
    private bool _includeTimestamp = true;

    /// <summary>Whether the data is written as a table (otherwise as paragraphs). Default: <see langword="true"/>.</summary>
    public bool UseTable { get; set; } = true;

    /// <summary>Whether the table starts with a header row. Default: <see langword="true"/>.</summary>
    public bool AddHeaderRow { get; set; } = true;

    /// <summary>Whether the data is written as an indented hierarchy instead of a table. Default: <see langword="false"/>.</summary>
    public bool FormatAsHierarchy { get; set; } = false;

    /// <summary>Font family. Default: "Calibri".</summary>
    public string FontFamily { get; set; } = "Calibri";

    /// <summary>Font size in points. Default: 11.</summary>
    public int FontSize { get; set; } = 11;

    /// <summary>Whether every second table row gets a light background. Default: <see langword="false"/>.</summary>
    public bool AlternateRowColors { get; set; } = false;

    /// <summary>"Portrait" or "Landscape". Default: "Portrait".</summary>
    public string PageOrientation { get; set; } = "Portrait";

    /// <summary>
    /// Document title. Default: "CSV Data Export". XML to Word keeps its own "XML Data Export" title
    /// unless this property is set explicitly.
    /// </summary>
    public string Title
    {
        get => _title;
        set
        {
            _title = value;
            MarkExplicitlySet(nameof(Title));
        }
    }

    /// <summary>
    /// Whether a "Generated on ... UTC" line is added. Default: <see langword="true"/> for CSV to Word.
    /// XML to Word adds it only when this property is set to <see langword="true"/> explicitly.
    /// </summary>
    public bool IncludeTimestamp
    {
        get => _includeTimestamp;
        set
        {
            _includeTimestamp = value;
            MarkExplicitlySet(nameof(IncludeTimestamp));
        }
    }

    /// <summary>Whether a "#" column with row numbers is added. Default: <see langword="false"/>.</summary>
    public bool IncludeRowNumbers { get; set; } = false;

    /// <summary>Whether table cells have borders. Default: <see langword="true"/>.</summary>
    public bool AddBorders { get; set; } = true;

    /// <summary>Whether the table width fits the page. CSV to Word only. Default: <see langword="true"/>.</summary>
    public bool AutoFitTable { get; set; } = true;

    /// <summary>Whether long cell text wraps. CSV to Word only. Default: <see langword="true"/>.</summary>
    public bool WrapText { get; set; } = true;

    /// <summary>
    /// Whether a statistics paragraph (row and column counts) is added at the end. CSV to Word only.
    /// Default: <see langword="false"/> (in 1.8 the default was <see langword="true"/>, but the paragraph was never written).
    /// </summary>
    public bool IncludeStatistics { get; set; } = false;
}
