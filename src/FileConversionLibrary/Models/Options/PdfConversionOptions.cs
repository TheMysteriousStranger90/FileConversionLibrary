namespace FileConversionLibrary.Models.Options;

/// <summary>Options for CSV to PDF and XML to PDF conversions.</summary>
public class PdfConversionOptions : ConversionOptions
{
    private string _title = "Data Export";
    private bool _includeTimestamp = true;

    /// <summary>Base font size in points. Default: 10.</summary>
    public float FontSize { get; set; } = 10f;

    /// <summary>Whether table cells have borders. Default: <see langword="true"/>.</summary>
    public bool AddBorders { get; set; } = true;

    /// <summary>Whether every second table row gets a light background. Default: <see langword="false"/>.</summary>
    public bool AlternateRowColors { get; set; } = false;

    /// <summary>
    /// Title shown above the table. Default: "Data Export". XML to PDF shows a title only when this
    /// property is set explicitly, as XML to PDF output had no title before 1.9.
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
    /// Whether a "Generated on ... UTC" line is shown. Default: <see langword="true"/> for CSV to PDF.
    /// XML to PDF shows it only when this property is set to <see langword="true"/> explicitly.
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

    /// <summary>Whether a "Row #" column is added in front of the data. Default: <see langword="false"/>.</summary>
    public bool IncludeRowNumbers { get; set; } = false;

    /// <summary>Whether the page is landscape instead of portrait. Default: <see langword="false"/>.</summary>
    public bool LandscapeOrientation { get; set; } = false;

    /// <summary>
    /// One of the standard PDF fonts: "Helvetica", "Times-Roman" or "Courier". Default: "Helvetica".
    /// </summary>
    public string FontFamily { get; set; } = "Helvetica";
}
