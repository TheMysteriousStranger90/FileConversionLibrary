using FileConversionLibrary.Converters;
using FileConversionLibrary.Exceptions;
using FileConversionLibrary.Factories;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;
using FileConversionLibrary.Readers;
using FileConversionLibrary.Writers;

namespace FileConversionLibrary;

/// <summary>
/// Converts CSV and XML to JSON, PDF, Word, XML, YAML and CSV, from files, streams or in-memory data.
/// Instances are stateless and thread-safe; register one with
/// <c>services.AddFileConverter()</c> or create one with <see cref="FileConverter()"/>.
/// </summary>
public class FileConverter
{
    private static readonly Lazy<FileConverter> SharedInstance = new(() => new FileConverter());

    private readonly IExceptionHandler? _exceptionHandler;
    private readonly IFileReader<XmlData> _xmlReader;
    private readonly IFileWriter<string> _csvWriter;
    private readonly IFileReader<CsvData> _csvReader;
    private readonly IFileWriter<string> _jsonWriter;
    private readonly IFileWriter<string> _xmlWriter;
    private readonly IFileWriter<string> _yamlWriter;
    private readonly IFileWriter<byte[]> _pdfWriter;
    private readonly IFileWriter<byte[]> _wordWriter;
    private readonly StreamConverter _streamConverter; // CA1859: concrete type for performance
    private readonly InMemoryConverter _inMemoryConverter; // CA1859: concrete type for performance

    // Since 1.9 the default instance reports errors only through exceptions; a library must not write to the
    // caller's console. Pass a ConsoleExceptionHandler to the other constructor to get the 1.8 output back.
    /// <summary>Creates a converter with the library's own readers and writers and no exception handler.</summary>
    public FileConverter()
        : this(exceptionHandler: null)
    {
    }

    // The library's own readers and writers with an optional handler; used by AddFileConverter().
    internal FileConverter(IExceptionHandler? exceptionHandler)
        : this(new CsvFileReader(), new JsonFileWriter(), new XmlFileWriter(), new YamlFileWriter(),
            new PdfFileWriter(), new WordFileWriter(), new XmlFileReader(), new CsvFileWriter(),
            new ConverterFactory(), exceptionHandler)
    {
    }

    /// <summary>Creates a converter from custom readers and writers.</summary>
    /// <param name="csvReader">Reads CSV files.</param>
    /// <param name="jsonWriter">Writes JSON files.</param>
    /// <param name="xmlWriter">Writes XML files.</param>
    /// <param name="yamlWriter">Writes YAML files.</param>
    /// <param name="pdfWriter">Writes PDF files.</param>
    /// <param name="wordWriter">Writes Word files.</param>
    /// <param name="xmlReader">Reads XML files.</param>
    /// <param name="csvWriter">Writes CSV files.</param>
    /// <param name="converterFactory">Supplies the format converters.</param>
    /// <param name="exceptionHandler">Notified once per failed conversion, or <see langword="null"/>.</param>
    public FileConverter(
        IFileReader<CsvData> csvReader,
        IFileWriter<string> jsonWriter,
        IFileWriter<string> xmlWriter,
        IFileWriter<string> yamlWriter,
        IFileWriter<byte[]> pdfWriter,
        IFileWriter<byte[]> wordWriter,
        IFileReader<XmlData> xmlReader,
        IFileWriter<string> csvWriter,
        ConverterFactory converterFactory,
        IExceptionHandler? exceptionHandler)
    {
        _csvReader = csvReader;
        _jsonWriter = jsonWriter;
        _xmlWriter = xmlWriter;
        _yamlWriter = yamlWriter;
        _pdfWriter = pdfWriter;
        _wordWriter = wordWriter;
        _xmlReader = xmlReader;
        _csvWriter = csvWriter;
        _exceptionHandler = exceptionHandler;

        // The facade notifies the handler itself, once per failure; inner converters must not notify again.
        _inMemoryConverter = new InMemoryConverter(converterFactory);
        _streamConverter = new StreamConverter(_inMemoryConverter);
    }

    /// <summary>Returns a shared instance; safe to call from several threads at once.</summary>
    /// <returns>The same <see cref="FileConverter"/> on every call.</returns>
    [Obsolete("Register FileConverter with services.AddFileConverter() and inject it, or create one with " +
              "new FileConverter(). GetInstance() will be removed in 2.0.")]
    public static FileConverter GetInstance() => SharedInstance.Value;

    /// <inheritdoc cref="ConvertCsvToJsonAsync(string, string, JsonConversionOptions, CancellationToken)"/>
    public Task ConvertCsvToJsonAsync(string csvFilePath, string jsonOutputPath,
        JsonConversionOptions? options = null) =>
        ConvertCsvToJsonAsync(csvFilePath, jsonOutputPath, options, CancellationToken.None);

    /// <summary>Converts a CSV file to JSON and writes it to <paramref name="jsonOutputPath"/>.</summary>
    /// <param name="csvFilePath">Path of the CSV file to read.</param>
    /// <param name="jsonOutputPath">Path of the file to write; missing folders are created. The file is replaced only
    /// when the conversion succeeds.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels reading, conversion between rows and writing.</param>
    /// <returns>A task that completes when the output file is written.</returns>
    /// <exception cref="FileConversionException">The input is missing or invalid, or the conversion or IO failed;
    /// the cause is the inner exception.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task ConvertCsvToJsonAsync(string csvFilePath, string jsonOutputPath,
        JsonConversionOptions? options, CancellationToken cancellationToken) =>
        ConvertFileAsync(csvFilePath, jsonOutputPath, "CSV",
            ct => ReadCsvAsync(csvFilePath, ct),
            data => _inMemoryConverter.ConvertCsvToJson(data, options),
            (output, ct) => WriteAsync(_jsonWriter, jsonOutputPath, output, options, ct),
            cancellationToken);

    /// <inheritdoc cref="ConvertCsvToPdfAsync(string, string, PdfConversionOptions, CancellationToken)"/>
    public Task ConvertCsvToPdfAsync(string csvFilePath, string pdfOutputPath,
        PdfConversionOptions? options = null) =>
        ConvertCsvToPdfAsync(csvFilePath, pdfOutputPath, options, CancellationToken.None);

    /// <summary>Converts a CSV file to PDF and writes it to <paramref name="pdfOutputPath"/>.</summary>
    /// <param name="csvFilePath">Path of the CSV file to read.</param>
    /// <param name="pdfOutputPath">Path of the file to write; missing folders are created. The file is replaced only
    /// when the conversion succeeds.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels reading, conversion between rows and writing.</param>
    /// <returns>A task that completes when the output file is written.</returns>
    /// <exception cref="FileConversionException">The input is missing or invalid, or the conversion or IO failed;
    /// the cause is the inner exception.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task ConvertCsvToPdfAsync(string csvFilePath, string pdfOutputPath,
        PdfConversionOptions? options, CancellationToken cancellationToken) =>
        ConvertFileAsync(csvFilePath, pdfOutputPath, "CSV",
            ct => ReadCsvAsync(csvFilePath, ct),
            data => _inMemoryConverter.ConvertCsvToPdf(data, options),
            (output, ct) => WriteAsync(_pdfWriter, pdfOutputPath, output, null, ct),
            cancellationToken);

    /// <inheritdoc cref="ConvertCsvToWordAsync(string, string, WordConversionOptions, CancellationToken)"/>
    public Task ConvertCsvToWordAsync(string csvFilePath, string wordOutputPath,
        WordConversionOptions? options = null) =>
        ConvertCsvToWordAsync(csvFilePath, wordOutputPath, options, CancellationToken.None);

    /// <summary>Converts a CSV file to Word (.docx) and writes it to <paramref name="wordOutputPath"/>.</summary>
    /// <param name="csvFilePath">Path of the CSV file to read.</param>
    /// <param name="wordOutputPath">Path of the file to write; missing folders are created. The file is replaced only
    /// when the conversion succeeds.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels reading, conversion between rows and writing.</param>
    /// <returns>A task that completes when the output file is written.</returns>
    /// <exception cref="FileConversionException">The input is missing or invalid, or the conversion or IO failed;
    /// the cause is the inner exception.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task ConvertCsvToWordAsync(string csvFilePath, string wordOutputPath,
        WordConversionOptions? options, CancellationToken cancellationToken) =>
        ConvertFileAsync(csvFilePath, wordOutputPath, "CSV",
            ct => ReadCsvAsync(csvFilePath, ct),
            data => _inMemoryConverter.ConvertCsvToWord(data, options),
            (output, ct) => WriteAsync(_wordWriter, wordOutputPath, output, null, ct),
            cancellationToken);

    /// <inheritdoc cref="ConvertCsvToXmlAsync(string, string, XmlConversionOptions, CancellationToken)"/>
    public Task ConvertCsvToXmlAsync(string csvFilePath, string xmlOutputPath,
        XmlConversionOptions? options = null) =>
        ConvertCsvToXmlAsync(csvFilePath, xmlOutputPath, options, CancellationToken.None);

    /// <summary>Converts a CSV file to XML and writes it to <paramref name="xmlOutputPath"/>.</summary>
    /// <param name="csvFilePath">Path of the CSV file to read.</param>
    /// <param name="xmlOutputPath">Path of the file to write; missing folders are created. The file is replaced only
    /// when the conversion succeeds.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels reading, conversion between rows and writing.</param>
    /// <returns>A task that completes when the output file is written.</returns>
    /// <exception cref="FileConversionException">The input is missing or invalid, or the conversion or IO failed;
    /// the cause is the inner exception.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task ConvertCsvToXmlAsync(string csvFilePath, string xmlOutputPath,
        XmlConversionOptions? options, CancellationToken cancellationToken) =>
        ConvertFileAsync(csvFilePath, xmlOutputPath, "CSV",
            ct => ReadCsvAsync(csvFilePath, ct),
            data => _inMemoryConverter.ConvertCsvToXml(data, options),
            (output, ct) => WriteAsync(_xmlWriter, xmlOutputPath, output, options, ct),
            cancellationToken);

    /// <inheritdoc cref="ConvertCsvToYamlAsync(string, string, YamlConversionOptions, CancellationToken)"/>
    public Task ConvertCsvToYamlAsync(string csvFilePath, string yamlOutputPath,
        YamlConversionOptions? options = null) =>
        ConvertCsvToYamlAsync(csvFilePath, yamlOutputPath, options, CancellationToken.None);

    /// <summary>Converts a CSV file to YAML and writes it to <paramref name="yamlOutputPath"/>.</summary>
    /// <param name="csvFilePath">Path of the CSV file to read.</param>
    /// <param name="yamlOutputPath">Path of the file to write; missing folders are created. The file is replaced only
    /// when the conversion succeeds.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels reading, conversion between rows and writing.</param>
    /// <returns>A task that completes when the output file is written.</returns>
    /// <exception cref="FileConversionException">The input is missing or invalid, or the conversion or IO failed;
    /// the cause is the inner exception.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task ConvertCsvToYamlAsync(string csvFilePath, string yamlOutputPath,
        YamlConversionOptions? options, CancellationToken cancellationToken) =>
        ConvertFileAsync(csvFilePath, yamlOutputPath, "CSV",
            ct => ReadCsvAsync(csvFilePath, ct),
            data => _inMemoryConverter.ConvertCsvToYaml(data, options),
            (output, ct) => WriteAsync(_yamlWriter, yamlOutputPath, output, null, ct),
            cancellationToken);

    /// <inheritdoc cref="ConvertXmlToCsvAsync(string, string, CsvConversionOptions, CancellationToken)"/>
    public Task ConvertXmlToCsvAsync(string xmlFilePath, string csvOutputPath,
        CsvConversionOptions? options = null) =>
        ConvertXmlToCsvAsync(xmlFilePath, csvOutputPath, options, CancellationToken.None);

    /// <summary>Converts a XML file to CSV and writes it to <paramref name="csvOutputPath"/>.</summary>
    /// <param name="xmlFilePath">Path of the XML file to read.</param>
    /// <param name="csvOutputPath">Path of the file to write; missing folders are created. The file is replaced only
    /// when the conversion succeeds.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels reading, conversion between rows and writing.</param>
    /// <returns>A task that completes when the output file is written.</returns>
    /// <exception cref="FileConversionException">The input is missing or invalid, or the conversion or IO failed;
    /// the cause is the inner exception.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task ConvertXmlToCsvAsync(string xmlFilePath, string csvOutputPath,
        CsvConversionOptions? options, CancellationToken cancellationToken) =>
        ConvertFileAsync(xmlFilePath, csvOutputPath, "XML",
            ct => ReadXmlAsync(xmlFilePath, options, ct),
            data => _inMemoryConverter.ConvertXmlToCsv(data, options),
            (output, ct) => WriteAsync(_csvWriter, csvOutputPath, output, null, ct),
            cancellationToken);

    /// <inheritdoc cref="ConvertXmlToJsonAsync(string, string, JsonConversionOptions, CancellationToken)"/>
    public Task ConvertXmlToJsonAsync(string xmlFilePath, string jsonOutputPath,
        JsonConversionOptions? options = null) =>
        ConvertXmlToJsonAsync(xmlFilePath, jsonOutputPath, options, CancellationToken.None);

    /// <summary>Converts a XML file to JSON and writes it to <paramref name="jsonOutputPath"/>.</summary>
    /// <param name="xmlFilePath">Path of the XML file to read.</param>
    /// <param name="jsonOutputPath">Path of the file to write; missing folders are created. The file is replaced only
    /// when the conversion succeeds.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels reading, conversion between rows and writing.</param>
    /// <returns>A task that completes when the output file is written.</returns>
    /// <exception cref="FileConversionException">The input is missing or invalid, or the conversion or IO failed;
    /// the cause is the inner exception.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task ConvertXmlToJsonAsync(string xmlFilePath, string jsonOutputPath,
        JsonConversionOptions? options, CancellationToken cancellationToken) =>
        ConvertFileAsync(xmlFilePath, jsonOutputPath, "XML",
            ct => ReadXmlAsync(xmlFilePath, options, ct),
            data => _inMemoryConverter.ConvertXmlToJson(data, options),
            (output, ct) => WriteAsync(_jsonWriter, jsonOutputPath, output, options, ct),
            cancellationToken);

    /// <inheritdoc cref="ConvertXmlToPdfAsync(string, string, PdfConversionOptions, CancellationToken)"/>
    public Task ConvertXmlToPdfAsync(string xmlFilePath, string pdfOutputPath,
        PdfConversionOptions? options = null) =>
        ConvertXmlToPdfAsync(xmlFilePath, pdfOutputPath, options, CancellationToken.None);

    /// <summary>Converts a XML file to PDF and writes it to <paramref name="pdfOutputPath"/>.</summary>
    /// <param name="xmlFilePath">Path of the XML file to read.</param>
    /// <param name="pdfOutputPath">Path of the file to write; missing folders are created. The file is replaced only
    /// when the conversion succeeds.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels reading, conversion between rows and writing.</param>
    /// <returns>A task that completes when the output file is written.</returns>
    /// <exception cref="FileConversionException">The input is missing or invalid, or the conversion or IO failed;
    /// the cause is the inner exception.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task ConvertXmlToPdfAsync(string xmlFilePath, string pdfOutputPath,
        PdfConversionOptions? options, CancellationToken cancellationToken) =>
        ConvertFileAsync(xmlFilePath, pdfOutputPath, "XML",
            ct => ReadXmlAsync(xmlFilePath, options, ct),
            data => _inMemoryConverter.ConvertXmlToPdf(data, options),
            (output, ct) => WriteAsync(_pdfWriter, pdfOutputPath, output, null, ct),
            cancellationToken);

    /// <inheritdoc cref="ConvertXmlToWordAsync(string, string, WordConversionOptions, CancellationToken)"/>
    public Task ConvertXmlToWordAsync(string xmlFilePath, string wordOutputPath,
        WordConversionOptions? options = null) =>
        ConvertXmlToWordAsync(xmlFilePath, wordOutputPath, options, CancellationToken.None);

    /// <summary>Converts a XML file to Word (.docx) and writes it to <paramref name="wordOutputPath"/>.</summary>
    /// <param name="xmlFilePath">Path of the XML file to read.</param>
    /// <param name="wordOutputPath">Path of the file to write; missing folders are created. The file is replaced only
    /// when the conversion succeeds.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels reading, conversion between rows and writing.</param>
    /// <returns>A task that completes when the output file is written.</returns>
    /// <exception cref="FileConversionException">The input is missing or invalid, or the conversion or IO failed;
    /// the cause is the inner exception.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task ConvertXmlToWordAsync(string xmlFilePath, string wordOutputPath,
        WordConversionOptions? options, CancellationToken cancellationToken) =>
        ConvertFileAsync(xmlFilePath, wordOutputPath, "XML",
            ct => ReadXmlAsync(xmlFilePath, options, ct),
            data => _inMemoryConverter.ConvertXmlToWord(data, options),
            (output, ct) => WriteAsync(_wordWriter, wordOutputPath, output, null, ct),
            cancellationToken);

    /// <inheritdoc cref="ConvertXmlToYamlAsync(string, string, YamlConversionOptions, CancellationToken)"/>
    public Task ConvertXmlToYamlAsync(string xmlFilePath, string yamlOutputPath,
        YamlConversionOptions? options = null) =>
        ConvertXmlToYamlAsync(xmlFilePath, yamlOutputPath, options, CancellationToken.None);

    /// <summary>Converts a XML file to YAML and writes it to <paramref name="yamlOutputPath"/>.</summary>
    /// <param name="xmlFilePath">Path of the XML file to read.</param>
    /// <param name="yamlOutputPath">Path of the file to write; missing folders are created. The file is replaced only
    /// when the conversion succeeds.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels reading, conversion between rows and writing.</param>
    /// <returns>A task that completes when the output file is written.</returns>
    /// <exception cref="FileConversionException">The input is missing or invalid, or the conversion or IO failed;
    /// the cause is the inner exception.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task ConvertXmlToYamlAsync(string xmlFilePath, string yamlOutputPath,
        YamlConversionOptions? options, CancellationToken cancellationToken) =>
        ConvertFileAsync(xmlFilePath, yamlOutputPath, "XML",
            ct => ReadXmlAsync(xmlFilePath, options, ct),
            data => _inMemoryConverter.ConvertXmlToYaml(data, options),
            (output, ct) => WriteAsync(_yamlWriter, yamlOutputPath, output, null, ct),
            cancellationToken);

    /// <inheritdoc cref="ConvertStreamAsync(Stream, ConversionOptions, CancellationToken)"/>
    public Task<Stream> ConvertStreamAsync(Stream input, ConversionOptions options) =>
        ConvertStreamAsync(input, options, CancellationToken.None);

    /// <summary>
    /// Converts <paramref name="input"/> from <see cref="ConversionOptions.SourceFormat"/> to
    /// <see cref="ConversionOptions.TargetFormat"/>. The stream is read once: from the start when it can seek,
    /// from its current position otherwise. It is left open.
    /// </summary>
    /// <param name="input">The CSV or XML content.</param>
    /// <param name="options">Formats and conversion options; pass the options class of the target format.</param>
    /// <param name="cancellationToken">Cancels reading the stream and the conversion.</param>
    /// <returns>the converted content in a new <see cref="MemoryStream"/> positioned at the start.</returns>
    /// <exception cref="NotSupportedException">The source or target format is not supported.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public async Task<Stream> ConvertStreamAsync(Stream input, ConversionOptions options, CancellationToken cancellationToken)
    {
        try
        {
            return await _streamConverter.ConvertAsync(input, options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (NotifyHandler(ex))
        {
            throw;
        }
    }

    /// <inheritdoc cref="ConvertStreamToBytesAsync(Stream, ConversionOptions, CancellationToken)"/>
    public Task<byte[]> ConvertStreamToBytesAsync(Stream input, ConversionOptions options) =>
        ConvertStreamToBytesAsync(input, options, CancellationToken.None);

    /// <summary>
    /// Converts <paramref name="input"/> from <see cref="ConversionOptions.SourceFormat"/> to
    /// <see cref="ConversionOptions.TargetFormat"/>. The stream is read once: from the start when it can seek,
    /// from its current position otherwise. It is left open.
    /// </summary>
    /// <param name="input">The CSV or XML content.</param>
    /// <param name="options">Formats and conversion options; pass the options class of the target format.</param>
    /// <param name="cancellationToken">Cancels reading the stream and the conversion.</param>
    /// <returns>the converted content as bytes (UTF-8 for text formats).</returns>
    /// <exception cref="NotSupportedException">The source or target format is not supported.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public async Task<byte[]> ConvertStreamToBytesAsync(Stream input, ConversionOptions options, CancellationToken cancellationToken)
    {
        try
        {
            return await _streamConverter.ConvertToBytesAsync(input, options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (NotifyHandler(ex))
        {
            throw;
        }
    }

    /// <inheritdoc cref="ConvertStreamToStringAsync(Stream, ConversionOptions, CancellationToken)"/>
    public Task<string> ConvertStreamToStringAsync(Stream input, ConversionOptions options) =>
        ConvertStreamToStringAsync(input, options, CancellationToken.None);

    /// <summary>
    /// Converts <paramref name="input"/> from <see cref="ConversionOptions.SourceFormat"/> to
    /// <see cref="ConversionOptions.TargetFormat"/>. The stream is read once: from the start when it can seek,
    /// from its current position otherwise. It is left open.
    /// </summary>
    /// <param name="input">The CSV or XML content.</param>
    /// <param name="options">Formats and conversion options; pass the options class of the target format.</param>
    /// <param name="cancellationToken">Cancels reading the stream and the conversion.</param>
    /// <returns>the converted content as text (JSON, XML, YAML or CSV only).</returns>
    /// <exception cref="NotSupportedException">The source or target format is not supported.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public async Task<string> ConvertStreamToStringAsync(Stream input, ConversionOptions options, CancellationToken cancellationToken)
    {
        try
        {
            return await _streamConverter.ConvertToStringAsync(input, options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (NotifyHandler(ex))
        {
            throw;
        }
    }

    /// <summary>Converts CSV data to JSON in memory.</summary>
    /// <param name="data">The CSV data; it needs at least one header.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The JSON text.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    public string ConvertCsvToJson(CsvData data, JsonConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertCsvToJson(data, options));

    /// <summary>Converts CSV data to PDF in memory.</summary>
    /// <param name="data">The CSV data; it needs at least one header.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The PDF document bytes.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    public byte[] ConvertCsvToPdf(CsvData data, PdfConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertCsvToPdf(data, options));

    /// <summary>Converts CSV data to Word (.docx) in memory.</summary>
    /// <param name="data">The CSV data; it needs at least one header.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The .docx document bytes.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    public byte[] ConvertCsvToWord(CsvData data, WordConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertCsvToWord(data, options));

    /// <summary>Converts CSV data to XML in memory.</summary>
    /// <param name="data">The CSV data; it needs at least one header.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The XML text.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    public string ConvertCsvToXml(CsvData data, XmlConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertCsvToXml(data, options));

    /// <summary>Converts CSV data to YAML in memory.</summary>
    /// <param name="data">The CSV data; it needs at least one header.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The YAML text.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    public string ConvertCsvToYaml(CsvData data, YamlConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertCsvToYaml(data, options));

    /// <summary>Converts XML data to CSV in memory.</summary>
    /// <param name="data">The XML data: the <see cref="Models.XmlData.Document"/> and, for table output, the parsed headers and rows.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The CSV text.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    public string ConvertXmlToCsv(XmlData data, CsvConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertXmlToCsv(data, options));

    /// <summary>Converts XML data to JSON in memory.</summary>
    /// <param name="data">The XML data: the <see cref="Models.XmlData.Document"/> and, for table output, the parsed headers and rows.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The JSON text.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    public string ConvertXmlToJson(XmlData data, JsonConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertXmlToJson(data, options));

    /// <summary>Converts XML data to PDF in memory.</summary>
    /// <param name="data">The XML data: the <see cref="Models.XmlData.Document"/> and, for table output, the parsed headers and rows.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The PDF document bytes.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    public byte[] ConvertXmlToPdf(XmlData data, PdfConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertXmlToPdf(data, options));

    /// <summary>Converts XML data to Word (.docx) in memory.</summary>
    /// <param name="data">The XML data: the <see cref="Models.XmlData.Document"/> and, for table output, the parsed headers and rows.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The .docx document bytes.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    public byte[] ConvertXmlToWord(XmlData data, WordConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertXmlToWord(data, options));

    /// <summary>Converts XML data to YAML in memory.</summary>
    /// <param name="data">The XML data: the <see cref="Models.XmlData.Document"/> and, for table output, the parsed headers and rows.</param>
    /// <param name="options">Conversion options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The YAML text.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is invalid or an option value is not recognized.</exception>
    public string ConvertXmlToYaml(XmlData data, YamlConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertXmlToYaml(data, options));

    // The single file pipeline: check the input, create the output folder, read, convert, write.
    // A failure reaches the handler once and surfaces as FileConversionException with the cause inside;
    // cancellation is not a failure and surfaces unchanged.
    private async Task ConvertFileAsync<TData, TOutput>(string inputPath, string outputPath, string inputKind,
        Func<CancellationToken, Task<TData>> read, Func<TData, TOutput> convert,
        Func<TOutput, CancellationToken, Task> write, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!File.Exists(inputPath))
            {
                throw new FileNotFoundException($"Input {inputKind} file not found: {inputPath}", inputPath);
            }

            var outputDirectory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            var data = await read(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var output = convert(data);
            cancellationToken.ThrowIfCancellationRequested();
            await write(output, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _exceptionHandler?.Handle(ex);
            throw new FileConversionException($"Failed to convert {inputPath} to {outputPath}", ex);
        }
    }

    // The library's own readers and writers honour the token; custom IFileReader/IFileWriter implementations
    // passed to the constructor cannot receive it through the 1.x interfaces.
    private Task<CsvData> ReadCsvAsync(string path, CancellationToken cancellationToken) =>
        _csvReader is ICancellableFileReader<CsvData> reader
            ? reader.ReadAsync(path, null, cancellationToken)
            : _csvReader.ReadAsync(path);

    private Task<XmlData> ReadXmlAsync(string path, object? options, CancellationToken cancellationToken) =>
        _xmlReader is ICancellableFileReader<XmlData> reader
            ? reader.ReadAsync(path, options, cancellationToken)
            : _xmlReader.ReadAsync(path, options);

    private static Task WriteAsync<T>(IFileWriter<T> writer, string path, T data, object? options,
        CancellationToken cancellationToken) =>
        writer is ICancellableFileWriter<T> cancellable
            ? cancellable.WriteAsync(path, data, options, cancellationToken)
            : writer.WriteAsync(path, data, options);

    private T Notifying<T>(Func<T> convert)
    {
        try
        {
            return convert();
        }
        catch (Exception ex) when (NotifyHandler(ex))
        {
            throw;
        }
    }

    // Used as an exception filter: it notifies the handler and returns false, so the exception keeps
    // propagating untouched (no catch, no rethrow, original stack trace).
    private bool NotifyHandler(Exception exception)
    {
        if (exception is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(exception);
        }

        return false;
    }
}
