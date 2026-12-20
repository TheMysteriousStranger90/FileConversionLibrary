namespace FileConversionLibrary.Models.Options;

/// <summary>Options for XML to CSV conversions.</summary>
public class CsvConversionOptions : ConversionOptions
{
    /// <summary>Field delimiter of the CSV output. Default: ",".</summary>
    public char Delimiter { get; set; } = ',';

    /// <summary>Whether every field is quoted. Default: <see langword="true"/>.</summary>
    public bool QuoteValues { get; set; } = true;
}
