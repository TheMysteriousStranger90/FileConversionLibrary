using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using FileConversionLibrary.Exceptions;
using FileConversionLibrary.Factories;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;
using FileConversionLibrary.Readers;
using FileConversionLibrary.Writers;

namespace FileConversionLibrary.Tests;

[TestFixture]
[NonParallelizable] // redirects the process-wide Console.Out/Console.Error
public class FileConverterTests
{
    private string _tempDirectory = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "fcl-facade-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    private sealed class RecordingHandler : IExceptionHandler
    {
        public ConcurrentQueue<Exception> Received { get; } = new();

        public void Handle(Exception exception) => Received.Enqueue(exception);
    }

    private static FileConverter WithHandler(IExceptionHandler handler) => new(
        new CsvFileReader(), new JsonFileWriter(), new XmlFileWriter(), new YamlFileWriter(), new PdfFileWriter(),
        new WordFileWriter(), new XmlFileReader(), new CsvFileWriter(), new ConverterFactory(), handler);

    private string WriteFile(string name, string content)
    {
        var path = Path.Combine(_tempDirectory, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static (string Out, string Error) CaptureConsole(Action action)
    {
        var originalOut = Console.Out;
        var originalError = Console.Error;
        var capturedOut = new StringWriter();
        var capturedError = new StringWriter();
        Console.SetOut(capturedOut);
        Console.SetError(capturedError);
        try
        {
            action();
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }

        return (capturedOut.ToString(), capturedError.ToString());
    }

    // ---- No console output from a library ----

    [Test]
    public void DefaultConstructor_FailingConversion_WritesNothingToConsole()
    {
        var converter = new FileConverter();
        var missing = Path.Combine(_tempDirectory, "missing.csv");

        var (output, error) = CaptureConsole(() => Assert.ThrowsAsync<FileConversionException>(
            () => converter.ConvertCsvToJsonAsync(missing, Path.Combine(_tempDirectory, "out.json"))));

        Assert.That(output + error, Is.Empty);
    }

    [Test]
    public void DefaultConstructor_MalformedXmlFallback_WritesNothingToConsole()
    {
        var input = WriteFile("malformed.xml", "<root><item><name>A</name></item><item><name>B</name></item>");
        var converter = new FileConverter();

        var (output, error) = CaptureConsole(() =>
            converter.ConvertXmlToCsvAsync(input, Path.Combine(_tempDirectory, "out.csv")).GetAwaiter().GetResult());

        Assert.That(output + error, Is.Empty);
    }

    // ---- The exception handler is notified exactly once per failure ----

    [Test]
    public void FileConversion_MissingInput_NotifiesHandlerOnceAndWrapsCause()
    {
        var handler = new RecordingHandler();
        var missing = Path.Combine(_tempDirectory, "missing.csv");
        var output = Path.Combine(_tempDirectory, "out.json");

        var ex = Assert.ThrowsAsync<FileConversionException>(() => WithHandler(handler).ConvertCsvToJsonAsync(missing, output));

        Assert.That(ex!.InnerException, Is.InstanceOf<FileNotFoundException>());
        Assert.That(ex.Message, Is.EqualTo($"Failed to convert {missing} to {output}"));
        Assert.That(handler.Received, Has.Count.EqualTo(1));
        Assert.That(handler.Received.Single(), Is.SameAs(ex.InnerException));
    }

    [Test]
    public void FileConversion_DtdInXml_NotifiesHandlerOnce()
    {
        var handler = new RecordingHandler();
        var input = WriteFile("dtd.xml", "<!DOCTYPE r [<!ENTITY e \"x\">]><r><a>&e;</a><a>2</a></r>");

        Assert.ThrowsAsync<FileConversionException>(
            () => WithHandler(handler).ConvertXmlToJsonAsync(input, Path.Combine(_tempDirectory, "out.json")));

        Assert.That(handler.Received, Has.Count.EqualTo(1));
    }

    [Test]
    public void InMemoryConversion_InvalidData_NotifiesHandlerOnce()
    {
        var handler = new RecordingHandler();
        var data = new CsvData { Headers = [], Rows = [] };

        Assert.Throws<ArgumentException>(() => WithHandler(handler).ConvertCsvToJson(data));

        Assert.That(handler.Received, Has.Count.EqualTo(1));
    }

    [Test]
    public void StreamConversion_UnsupportedFormat_NotifiesHandlerOnce()
    {
        var handler = new RecordingHandler();
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("a,b\n1,2\n"));
        var options = new ConversionOptions { SourceFormat = "csv", TargetFormat = "toml" };

        Assert.ThrowsAsync<NotSupportedException>(() => WithHandler(handler).ConvertStreamToStringAsync(input, options));

        Assert.That(handler.Received, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task FileConversion_MalformedXmlRecoveredByFallback_DoesNotNotifyHandler()
    {
        var handler = new RecordingHandler();
        var input = WriteFile("malformed.xml", "<root><item><name>A</name></item><item><name>B</name></item>");
        var output = Path.Combine(_tempDirectory, "out.csv");

        await WithHandler(handler).ConvertXmlToCsvAsync(input, output);

        Assert.That(File.Exists(output), Is.True);
        Assert.That(handler.Received, Is.Empty);
    }

    [Test]
    public async Task FileConversion_CsvWithExtraFields_DoesNotNotifyHandler()
    {
        var handler = new RecordingHandler();
        var input = WriteFile("ragged.csv", "a,b\n1,2,3\n4\n");
        var output = Path.Combine(_tempDirectory, "out.json");

        await WithHandler(handler).ConvertCsvToJsonAsync(input, output);

        Assert.That(File.Exists(output), Is.True);
        Assert.That(handler.Received, Is.Empty);
    }

    // ---- Output directory and file behaviour ----

    [Test]
    public async Task FileConversion_MissingOutputDirectory_CreatesIt()
    {
        var input = WriteFile("in.csv", "a,b\n1,2\n");
        var output = Path.Combine(_tempDirectory, "nested", "deeper", "out.json");

        await new FileConverter().ConvertCsvToJsonAsync(input, output);

        Assert.That(File.Exists(output), Is.True);
    }

    // ---- Thread safety ----

    [Test]
    public void GetInstance_ConcurrentCalls_ReturnTheSameInstance()
    {
        var instances = new ConcurrentBag<FileConverter>();

        Parallel.For(0, 64, _ => instances.Add(FileConverter.GetInstance()));

        Assert.That(instances.Distinct().Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task FileConversion_ParallelConversionsOnOneInstance_AllProduceTheirOwnResult()
    {
        var converter = new FileConverter();
        var jobs = Enumerable.Range(0, 20).Select(async i =>
        {
            var input = WriteFile($"in{i}.csv", $"id,value\n{i},v{i}\n");
            var output = Path.Combine(_tempDirectory, $"out{i}.json");
            await converter.ConvertCsvToJsonAsync(input, output);
            using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(output));
            return (Expected: i, Actual: doc.RootElement[0].GetProperty("id").GetInt32());
        });

        var results = await Task.WhenAll(jobs);

        Assert.That(results.All(r => r.Expected == r.Actual), Is.True);
    }
}
