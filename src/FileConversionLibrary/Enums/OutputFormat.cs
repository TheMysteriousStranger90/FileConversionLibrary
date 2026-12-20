namespace FileConversionLibrary.Enums;

/// <summary>Target format of a conversion, used by <see cref="Factories.ConverterFactory"/>.</summary>
public enum OutputFormat
{
    /// <summary>JSON text.</summary>
    Json,
    /// <summary>PDF document.</summary>
    Pdf,
    /// <summary>Word document (.docx).</summary>
    Word,
    /// <summary>XML text.</summary>
    Xml,
    /// <summary>YAML text.</summary>
    Yaml,
    /// <summary>CSV text.</summary>
    Csv
}
