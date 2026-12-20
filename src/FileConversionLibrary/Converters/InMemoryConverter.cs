using FileConversionLibrary.Converters.Internal;
using FileConversionLibrary.Enums;
using FileConversionLibrary.Factories;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Converters;

/// <summary>
/// Converts <see cref="Models.CsvData"/> and <see cref="Models.XmlData"/> in memory using the typed options classes.
/// Most callers should use <see cref="FileConverter"/>; this class is planned to become internal in 2.0.
/// </summary>
public class InMemoryConverter : IInMemoryConverter
{
    private readonly ConverterFactory _converterFactory;
    private readonly IExceptionHandler? _exceptionHandler;

    /// <summary>Creates an in-memory converter.</summary>
    /// <param name="converterFactory">Supplies the format converters.</param>
    /// <param name="exceptionHandler">Notified when a conversion fails, or <see langword="null"/>.</param>
    public InMemoryConverter(ConverterFactory converterFactory, IExceptionHandler? exceptionHandler = null)
    {
        _converterFactory = converterFactory;
        _exceptionHandler = exceptionHandler;
    }

    /// <inheritdoc/>
    public string ConvertCsvToJson(CsvData data, JsonConversionOptions? options = null)
    {
        try
        {
            var converter = _converterFactory.GetConverter<CsvData, string>(OutputFormat.Json);
            var optionsDict = ConvertToOptionsDict(options);
            return converter.Convert(data, optionsDict);
        }
        catch (Exception ex)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    /// <inheritdoc/>
    public byte[] ConvertCsvToPdf(CsvData data, PdfConversionOptions? options = null)
    {
        try
        {
            var converter = _converterFactory.GetConverter<CsvData, byte[]>(OutputFormat.Pdf);
            var optionsDict = ConvertToOptionsDict(options);
            return converter.Convert(data, optionsDict);
        }
        catch (Exception ex)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    /// <inheritdoc/>
    public byte[] ConvertCsvToWord(CsvData data, WordConversionOptions? options = null)
    {
        try
        {
            var converter = _converterFactory.GetConverter<CsvData, byte[]>(OutputFormat.Word);
            var optionsDict = ConvertToOptionsDict(options);
            return converter.Convert(data, optionsDict);
        }
        catch (Exception ex)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    /// <inheritdoc/>
    public string ConvertCsvToXml(CsvData data, XmlConversionOptions? options = null)
    {
        try
        {
            var converter = _converterFactory.GetConverter<CsvData, string>(OutputFormat.Xml);
            var optionsDict = ConvertToOptionsDict(options);
            return converter.Convert(data, optionsDict);
        }
        catch (Exception ex)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    /// <inheritdoc/>
    public string ConvertCsvToYaml(CsvData data, YamlConversionOptions? options = null)
    {
        try
        {
            var converter = _converterFactory.GetConverter<CsvData, string>(OutputFormat.Yaml);
            var optionsDict = ConvertToOptionsDict(options);
            return converter.Convert(data, optionsDict);
        }
        catch (Exception ex)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    /// <inheritdoc/>
    public string ConvertXmlToCsv(XmlData data, CsvConversionOptions? options = null)
    {
        try
        {
            var converter = _converterFactory.GetConverter<XmlData, string>(OutputFormat.Csv);
            var optionsDict = ConvertToOptionsDict(options);
            return converter.Convert(data, optionsDict);
        }
        catch (Exception ex)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    /// <inheritdoc/>
    public string ConvertXmlToJson(XmlData data, JsonConversionOptions? options = null)
    {
        try
        {
            var converter = _converterFactory.GetConverter<XmlData, string>(OutputFormat.Json);
            var optionsDict = ConvertToOptionsDict(options);
            return converter.Convert(data, optionsDict);
        }
        catch (Exception ex)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    /// <inheritdoc/>
    public byte[] ConvertXmlToPdf(XmlData data, PdfConversionOptions? options = null)
    {
        try
        {
            var converter = _converterFactory.GetConverter<XmlData, byte[]>(OutputFormat.Pdf);
            var optionsDict = ConvertToOptionsDict(options);
            return converter.Convert(data, optionsDict);
        }
        catch (Exception ex)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    /// <inheritdoc/>
    public byte[] ConvertXmlToWord(XmlData data, WordConversionOptions? options = null)
    {
        try
        {
            var converter = _converterFactory.GetConverter<XmlData, byte[]>(OutputFormat.Word);
            var optionsDict = ConvertToOptionsDict(options);
            return converter.Convert(data, optionsDict);
        }
        catch (Exception ex)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    /// <inheritdoc/>
    public string ConvertXmlToYaml(XmlData data, YamlConversionOptions? options = null)
    {
        try
        {
            var converter = _converterFactory.GetConverter<XmlData, string>(OutputFormat.Yaml);
            var optionsDict = ConvertToOptionsDict(options);
            return converter.Convert(data, optionsDict);
        }
        catch (Exception ex)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    private static Dictionary<string, object>? ConvertToOptionsDict(ConversionOptions? options)
    {
        if (options == null) return null;

        var dict = new Dictionary<string, object>();

        var properties = options.GetType().GetProperties();
        foreach (var prop in properties)
        {
            if (prop.Name == nameof(ConversionOptions.CustomProperties)) continue;

            var value = prop.GetValue(options);
            if (value != null)
            {
                dict[ToCamelCase(prop.Name)] = value;
            }
        }

        var explicitKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in options.ExplicitlySetProperties)
        {
            explicitKeys.Add(ToCamelCase(name));
        }

        foreach (var kvp in options.CustomProperties)
        {
            dict[kvp.Key] = kvp.Value;
            explicitKeys.Add(kvp.Key);
        }

        dict[OptionReader.ExplicitOptionsKey] = explicitKeys;

        return dict;
    }

    private static string ToCamelCase(string input)
    {
        if (string.IsNullOrEmpty(input) || char.IsLower(input[0]))
            return input;

        return char.ToLower(input[0], System.Globalization.CultureInfo.InvariantCulture) + input.Substring(1);
    }
}
