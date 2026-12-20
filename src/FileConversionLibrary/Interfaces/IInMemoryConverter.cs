using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Interfaces;

/// <summary>Converts <see cref="CsvData"/> and <see cref="XmlData"/> in memory using the typed options classes.</summary>
public interface IInMemoryConverter
{
    /// <summary>Converts CSV data to JSON.</summary>
    /// <param name="data">The CSV data to convert.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The JSON text.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    string ConvertCsvToJson(CsvData data, JsonConversionOptions? options = null);
    /// <summary>Converts CSV data to PDF.</summary>
    /// <param name="data">The CSV data to convert.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The PDF document bytes.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    byte[] ConvertCsvToPdf(CsvData data, PdfConversionOptions? options = null);
    /// <summary>Converts CSV data to Word (.docx).</summary>
    /// <param name="data">The CSV data to convert.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The .docx document bytes.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    byte[] ConvertCsvToWord(CsvData data, WordConversionOptions? options = null);
    /// <summary>Converts CSV data to XML.</summary>
    /// <param name="data">The CSV data to convert.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The XML text.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    string ConvertCsvToXml(CsvData data, XmlConversionOptions? options = null);
    /// <summary>Converts CSV data to YAML.</summary>
    /// <param name="data">The CSV data to convert.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The YAML text.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    string ConvertCsvToYaml(CsvData data, YamlConversionOptions? options = null);

    /// <summary>Converts XML data to CSV.</summary>
    /// <param name="data">The XML data to convert.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The CSV text.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    string ConvertXmlToCsv(XmlData data, CsvConversionOptions? options = null);
    /// <summary>Converts XML data to JSON.</summary>
    /// <param name="data">The XML data to convert.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The JSON text.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    string ConvertXmlToJson(XmlData data, JsonConversionOptions? options = null);
    /// <summary>Converts XML data to PDF.</summary>
    /// <param name="data">The XML data to convert.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The PDF document bytes.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    byte[] ConvertXmlToPdf(XmlData data, PdfConversionOptions? options = null);
    /// <summary>Converts XML data to Word (.docx).</summary>
    /// <param name="data">The XML data to convert.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The .docx document bytes.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    byte[] ConvertXmlToWord(XmlData data, WordConversionOptions? options = null);
    /// <summary>Converts XML data to YAML.</summary>
    /// <param name="data">The XML data to convert.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The YAML text.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    string ConvertXmlToYaml(XmlData data, YamlConversionOptions? options = null);
}
