using FileConversionLibrary.Converters;
using FileConversionLibrary.Exceptions;
using FileConversionLibrary.Factories;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;
using FileConversionLibrary.Readers;
using FileConversionLibrary.Writers;

namespace FileConversionLibrary;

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
    public FileConverter()
        : this(new CsvFileReader(), new JsonFileWriter(), new XmlFileWriter(), new YamlFileWriter(),
            new PdfFileWriter(), new WordFileWriter(), new XmlFileReader(), new CsvFileWriter(),
            new ConverterFactory(), exceptionHandler: null)
    {
    }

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
    public static FileConverter GetInstance() => SharedInstance.Value;

    public Task ConvertCsvToJsonAsync(string csvFilePath, string jsonOutputPath,
        JsonConversionOptions? options = null) =>
        ConvertFileAsync(csvFilePath, jsonOutputPath, "CSV",
            () => _csvReader.ReadAsync(csvFilePath),
            data => _inMemoryConverter.ConvertCsvToJson(data, options),
            json => _jsonWriter.WriteAsync(jsonOutputPath, json, options));

    public Task ConvertCsvToPdfAsync(string csvFilePath, string pdfOutputPath,
        PdfConversionOptions? options = null) =>
        ConvertFileAsync(csvFilePath, pdfOutputPath, "CSV",
            () => _csvReader.ReadAsync(csvFilePath),
            data => _inMemoryConverter.ConvertCsvToPdf(data, options),
            pdf => _pdfWriter.WriteAsync(pdfOutputPath, pdf));

    public Task ConvertCsvToWordAsync(string csvFilePath, string wordOutputPath,
        WordConversionOptions? options = null) =>
        ConvertFileAsync(csvFilePath, wordOutputPath, "CSV",
            () => _csvReader.ReadAsync(csvFilePath),
            data => _inMemoryConverter.ConvertCsvToWord(data, options),
            docx => _wordWriter.WriteAsync(wordOutputPath, docx));

    public Task ConvertCsvToXmlAsync(string csvFilePath, string xmlOutputPath,
        XmlConversionOptions? options = null) =>
        ConvertFileAsync(csvFilePath, xmlOutputPath, "CSV",
            () => _csvReader.ReadAsync(csvFilePath),
            data => _inMemoryConverter.ConvertCsvToXml(data, options),
            xml => _xmlWriter.WriteAsync(xmlOutputPath, xml, options));

    public Task ConvertCsvToYamlAsync(string csvFilePath, string yamlOutputPath,
        YamlConversionOptions? options = null) =>
        ConvertFileAsync(csvFilePath, yamlOutputPath, "CSV",
            () => _csvReader.ReadAsync(csvFilePath),
            data => _inMemoryConverter.ConvertCsvToYaml(data, options),
            yaml => _yamlWriter.WriteAsync(yamlOutputPath, yaml));

    public Task ConvertXmlToCsvAsync(string xmlFilePath, string csvOutputPath,
        CsvConversionOptions? options = null) =>
        ConvertFileAsync(xmlFilePath, csvOutputPath, "XML",
            () => _xmlReader.ReadAsync(xmlFilePath, options),
            data => _inMemoryConverter.ConvertXmlToCsv(data, options),
            csv => _csvWriter.WriteAsync(csvOutputPath, csv));

    public Task ConvertXmlToJsonAsync(string xmlFilePath, string jsonOutputPath,
        JsonConversionOptions? options = null) =>
        ConvertFileAsync(xmlFilePath, jsonOutputPath, "XML",
            () => _xmlReader.ReadAsync(xmlFilePath, options),
            data => _inMemoryConverter.ConvertXmlToJson(data, options),
            json => _jsonWriter.WriteAsync(jsonOutputPath, json, options));

    public Task ConvertXmlToPdfAsync(string xmlFilePath, string pdfOutputPath,
        PdfConversionOptions? options = null) =>
        ConvertFileAsync(xmlFilePath, pdfOutputPath, "XML",
            () => _xmlReader.ReadAsync(xmlFilePath, options),
            data => _inMemoryConverter.ConvertXmlToPdf(data, options),
            pdf => _pdfWriter.WriteAsync(pdfOutputPath, pdf));

    public Task ConvertXmlToWordAsync(string xmlFilePath, string wordOutputPath,
        WordConversionOptions? options = null) =>
        ConvertFileAsync(xmlFilePath, wordOutputPath, "XML",
            () => _xmlReader.ReadAsync(xmlFilePath, options),
            data => _inMemoryConverter.ConvertXmlToWord(data, options),
            docx => _wordWriter.WriteAsync(wordOutputPath, docx));

    public Task ConvertXmlToYamlAsync(string xmlFilePath, string yamlOutputPath,
        YamlConversionOptions? options = null) =>
        ConvertFileAsync(xmlFilePath, yamlOutputPath, "XML",
            () => _xmlReader.ReadAsync(xmlFilePath, options),
            data => _inMemoryConverter.ConvertXmlToYaml(data, options),
            yaml => _yamlWriter.WriteAsync(yamlOutputPath, yaml));

    public async Task<Stream> ConvertStreamAsync(Stream input, ConversionOptions options)
    {
        try
        {
            return await _streamConverter.ConvertAsync(input, options).ConfigureAwait(false);
        }
        catch (Exception ex) when (NotifyHandler(ex))
        {
            throw;
        }
    }

    public async Task<byte[]> ConvertStreamToBytesAsync(Stream input, ConversionOptions options)
    {
        try
        {
            return await _streamConverter.ConvertToBytesAsync(input, options).ConfigureAwait(false);
        }
        catch (Exception ex) when (NotifyHandler(ex))
        {
            throw;
        }
    }

    public async Task<string> ConvertStreamToStringAsync(Stream input, ConversionOptions options)
    {
        try
        {
            return await _streamConverter.ConvertToStringAsync(input, options).ConfigureAwait(false);
        }
        catch (Exception ex) when (NotifyHandler(ex))
        {
            throw;
        }
    }

    public string ConvertCsvToJson(CsvData data, JsonConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertCsvToJson(data, options));

    public byte[] ConvertCsvToPdf(CsvData data, PdfConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertCsvToPdf(data, options));

    public byte[] ConvertCsvToWord(CsvData data, WordConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertCsvToWord(data, options));

    public string ConvertCsvToXml(CsvData data, XmlConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertCsvToXml(data, options));

    public string ConvertCsvToYaml(CsvData data, YamlConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertCsvToYaml(data, options));

    public string ConvertXmlToCsv(XmlData data, CsvConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertXmlToCsv(data, options));

    public string ConvertXmlToJson(XmlData data, JsonConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertXmlToJson(data, options));

    public byte[] ConvertXmlToPdf(XmlData data, PdfConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertXmlToPdf(data, options));

    public byte[] ConvertXmlToWord(XmlData data, WordConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertXmlToWord(data, options));

    public string ConvertXmlToYaml(XmlData data, YamlConversionOptions? options = null) =>
        Notifying(() => _inMemoryConverter.ConvertXmlToYaml(data, options));

    // The single file pipeline: check the input, create the output folder, read, convert, write.
    // Any failure reaches the handler once and surfaces as FileConversionException with the cause inside.
    private async Task ConvertFileAsync<TData, TOutput>(string inputPath, string outputPath, string inputKind,
        Func<Task<TData>> read, Func<TData, TOutput> convert, Func<TOutput, Task> write)
    {
        try
        {
            if (!File.Exists(inputPath))
            {
                throw new FileNotFoundException($"Input {inputKind} file not found: {inputPath}", inputPath);
            }

            var outputDirectory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            var data = await read().ConfigureAwait(false);
            var output = convert(data);
            await write(output).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _exceptionHandler?.Handle(ex);
            throw new FileConversionException($"Failed to convert {inputPath} to {outputPath}", ex);
        }
    }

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
        _exceptionHandler?.Handle(exception);
        return false;
    }
}
