using System.Text;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;
using FileConversionLibrary.Readers;

namespace FileConversionLibrary.Converters;

/// <summary>
/// Converts CSV or XML streams, picking the conversion from <see cref="Models.Options.ConversionOptions.SourceFormat"/>
/// and <see cref="Models.Options.ConversionOptions.TargetFormat"/>. Most callers should use
/// <see cref="FileConverter"/>; this class is planned to become internal in 2.0.
/// </summary>
public class StreamConverter : IStreamConverter
{
    private readonly IInMemoryConverter _inMemoryConverter;
    private readonly IExceptionHandler? _exceptionHandler;

    /// <summary>Creates a stream converter.</summary>
    /// <param name="inMemoryConverter">Performs the conversion once the stream is parsed.</param>
    /// <param name="exceptionHandler">Notified when a conversion fails, or <see langword="null"/>.</param>
    public StreamConverter(IInMemoryConverter inMemoryConverter, IExceptionHandler? exceptionHandler = null)
    {
        _inMemoryConverter = inMemoryConverter;
        _exceptionHandler = exceptionHandler;
    }

    /// <inheritdoc/>
    public Task<Stream> ConvertAsync(Stream input, ConversionOptions options) =>
        ConvertAsync(input, options, CancellationToken.None);

    /// <inheritdoc/>
    public Task<byte[]> ConvertToBytesAsync(Stream input, ConversionOptions options) =>
        ConvertToBytesAsync(input, options, CancellationToken.None);

    /// <inheritdoc/>
    public Task<string> ConvertToStringAsync(Stream input, ConversionOptions options) =>
        ConvertToStringAsync(input, options, CancellationToken.None);

    internal async Task<Stream> ConvertAsync(Stream input, ConversionOptions options,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await ConvertToBytesCoreAsync(input, options, cancellationToken).ConfigureAwait(false);
            return new MemoryStream(result);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    internal async Task<byte[]> ConvertToBytesAsync(Stream input, ConversionOptions options,
        CancellationToken cancellationToken)
    {
        try
        {
            return await ConvertToBytesCoreAsync(input, options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    internal async Task<string> ConvertToStringAsync(Stream input, ConversionOptions options,
        CancellationToken cancellationToken)
    {
        try
        {
            var data = await ReadDataFromStreamAsync(input, options.SourceFormat, cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return ConvertToText(data, options);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    private async Task<byte[]> ConvertToBytesCoreAsync(Stream input, ConversionOptions options,
        CancellationToken cancellationToken)
    {
        var data = await ReadDataFromStreamAsync(input, options.SourceFormat, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        return options.TargetFormat.ToLowerInvariant() switch
        {
            "pdf" => ConvertToPdfBytes(data, options),
            "word" or "docx" => ConvertToWordBytes(data, options),
            _ => Encoding.UTF8.GetBytes(ConvertToText(data, options))
        };
    }

    private string ConvertToText(object data, ConversionOptions options)
    {
        return options.TargetFormat.ToLowerInvariant() switch
        {
            "json" => ConvertToJsonString(data, options),
            "xml" => ConvertToXmlString(data, options),
            "yaml" or "yml" => ConvertToYamlString(data, options),
            "csv" => ConvertToCsvString(data, options),
            _ => throw new NotSupportedException(
                $"Target format {options.TargetFormat} is not supported for string conversion")
        };
    }

    // The input is read exactly once: from the start when the stream can seek (as in 1.8), from the current
    // position otherwise, so forward-only streams such as HTTP request bodies work too. Nothing touches disk.
    private static async Task<object> ReadDataFromStreamAsync(Stream input, string sourceFormat,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);

        var format = sourceFormat.ToLowerInvariant();
        if (format is not ("csv" or "xml"))
        {
            throw new NotSupportedException($"Source format {sourceFormat} is not supported");
        }

        if (input.CanSeek)
        {
            input.Position = 0;
        }

        using var buffer = new MemoryStream();
        await input.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        buffer.Position = 0;

        if (format == "xml")
        {
            return await new XmlFileReader().ReadFromStreamAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        using var reader = new StreamReader(buffer, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var content = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        return await new CsvFileReader().ReadFromTextAsync(content, cancellationToken).ConfigureAwait(false);
    }

    private string ConvertToJsonString(object data, ConversionOptions options)
    {
        return data switch
        {
            CsvData csvData => _inMemoryConverter.ConvertCsvToJson(csvData, options as JsonConversionOptions),
            XmlData xmlData => _inMemoryConverter.ConvertXmlToJson(xmlData, options as JsonConversionOptions),
            _ => throw new ArgumentException("Unsupported data type for JSON conversion")
        };
    }

    private string ConvertToXmlString(object data, ConversionOptions options)
    {
        return data switch
        {
            CsvData csvData => _inMemoryConverter.ConvertCsvToXml(csvData, options as XmlConversionOptions),
            _ => throw new ArgumentException("XML conversion only supported from CSV data")
        };
    }

    private string ConvertToYamlString(object data, ConversionOptions options)
    {
        return data switch
        {
            CsvData csvData => _inMemoryConverter.ConvertCsvToYaml(csvData, options as YamlConversionOptions),
            XmlData xmlData => _inMemoryConverter.ConvertXmlToYaml(xmlData, options as YamlConversionOptions),
            _ => throw new ArgumentException("Unsupported data type for YAML conversion")
        };
    }

    private string ConvertToCsvString(object data, ConversionOptions options)
    {
        return data switch
        {
            XmlData xmlData => _inMemoryConverter.ConvertXmlToCsv(xmlData, options as CsvConversionOptions),
            _ => throw new ArgumentException("CSV conversion only supported from XML data")
        };
    }

    private byte[] ConvertToPdfBytes(object data, ConversionOptions options)
    {
        return data switch
        {
            CsvData csvData => _inMemoryConverter.ConvertCsvToPdf(csvData, options as PdfConversionOptions),
            XmlData xmlData => _inMemoryConverter.ConvertXmlToPdf(xmlData, options as PdfConversionOptions),
            _ => throw new ArgumentException("Unsupported data type for PDF conversion")
        };
    }

    private byte[] ConvertToWordBytes(object data, ConversionOptions options)
    {
        return data switch
        {
            CsvData csvData => _inMemoryConverter.ConvertCsvToWord(csvData, options as WordConversionOptions),
            XmlData xmlData => _inMemoryConverter.ConvertXmlToWord(xmlData, options as WordConversionOptions),
            _ => throw new ArgumentException("Unsupported data type for Word conversion")
        };
    }
}
