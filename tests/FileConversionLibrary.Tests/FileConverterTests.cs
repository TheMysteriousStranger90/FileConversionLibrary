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

[Collection(ConsoleRedirection.Name)] // redirects the process-wide Console.Out/Console.Error
public sealed class FileConverterTests : IDisposable
{
    private string _tempDirectory = null!;
    public FileConverterTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "fcl-facade-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
    }
    public void Dispose()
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

    private static async Task<(string Out, string Error)> CaptureConsoleAsync(Func<Task> action)
    {
        var originalOut = Console.Out;
        var originalError = Console.Error;
        var capturedOut = new StringWriter();
        var capturedError = new StringWriter();
        Console.SetOut(capturedOut);
        Console.SetError(capturedError);
        try
        {
            await action();
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }

        return (capturedOut.ToString(), capturedError.ToString());
    }

    // ---- No console output from a library ----

    [Fact]
    public async Task DefaultConstructor_FailingConversion_WritesNothingToConsole()
    {
        var converter = new FileConverter();
        var missing = Path.Combine(_tempDirectory, "missing.csv");
        var output = Path.Combine(_tempDirectory, "out.json");

        var (stdout, stderr) = await CaptureConsoleAsync(() => Assert.ThrowsAsync<FileConversionException>(
            () => converter.ConvertCsvToJsonAsync(missing, output, null, TestContext.Current.CancellationToken)));

        Assert.Empty(stdout + stderr);
    }

    [Fact]
    public async Task DefaultConstructor_MalformedXmlFallback_WritesNothingToConsole()
    {
        var input = WriteFile("malformed.xml", "<root><item><name>A</name></item><item><name>B</name></item>");
        var output = Path.Combine(_tempDirectory, "out.csv");
        var converter = new FileConverter();

        var (stdout, stderr) = await CaptureConsoleAsync(
            () => converter.ConvertXmlToCsvAsync(input, output, null, TestContext.Current.CancellationToken));

        Assert.Empty(stdout + stderr);
    }

    // ---- The exception handler is notified exactly once per failure ----

    [Fact]
    public async Task FileConversion_MissingInput_NotifiesHandlerOnceAndWrapsCause()
    {
        var handler = new RecordingHandler();
        var missing = Path.Combine(_tempDirectory, "missing.csv");
        var output = Path.Combine(_tempDirectory, "out.json");

        var ex = await Assert.ThrowsAsync<FileConversionException>(() => WithHandler(handler).ConvertCsvToJsonAsync(missing, output, null, TestContext.Current.CancellationToken));

        Assert.IsAssignableFrom<FileNotFoundException>(ex!.InnerException);
        Assert.Equal($"Failed to convert {missing} to {output}", ex.Message);
        Assert.Single(handler.Received);
        Assert.Same(ex.InnerException, handler.Received.Single());
    }

    [Fact]
    public async Task FileConversion_DtdInXml_NotifiesHandlerOnce()
    {
        var handler = new RecordingHandler();
        var input = WriteFile("dtd.xml", "<!DOCTYPE r [<!ENTITY e \"x\">]><r><a>&e;</a><a>2</a></r>");

        await Assert.ThrowsAsync<FileConversionException>(
            () => WithHandler(handler).ConvertXmlToJsonAsync(input, Path.Combine(_tempDirectory, "out.json"), null, TestContext.Current.CancellationToken));

        Assert.Single(handler.Received);
    }

    [Fact]
    public void InMemoryConversion_InvalidData_NotifiesHandlerOnce()
    {
        var handler = new RecordingHandler();
        var data = new CsvData { Headers = [], Rows = [] };

        Assert.Throws<ArgumentException>(() => WithHandler(handler).ConvertCsvToJson(data));

        Assert.Single(handler.Received);
    }

    [Fact]
    public async Task StreamConversion_UnsupportedFormat_NotifiesHandlerOnce()
    {
        var handler = new RecordingHandler();
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("a,b\n1,2\n"));
        var options = new ConversionOptions { SourceFormat = "csv", TargetFormat = "toml" };

        await Assert.ThrowsAsync<NotSupportedException>(() => WithHandler(handler).ConvertStreamToStringAsync(input, options, TestContext.Current.CancellationToken));

        Assert.Single(handler.Received);
    }

    [Fact]
    public async Task FileConversion_MalformedXmlRecoveredByFallback_DoesNotNotifyHandler()
    {
        var handler = new RecordingHandler();
        var input = WriteFile("malformed.xml", "<root><item><name>A</name></item><item><name>B</name></item>");
        var output = Path.Combine(_tempDirectory, "out.csv");

        await WithHandler(handler).ConvertXmlToCsvAsync(input, output, null, TestContext.Current.CancellationToken);

        Assert.True(File.Exists(output));
        Assert.Empty(handler.Received);
    }

    [Fact]
    public async Task FileConversion_CsvWithExtraFields_DoesNotNotifyHandler()
    {
        var handler = new RecordingHandler();
        var input = WriteFile("ragged.csv", "a,b\n1,2,3\n4\n");
        var output = Path.Combine(_tempDirectory, "out.json");

        await WithHandler(handler).ConvertCsvToJsonAsync(input, output, null, TestContext.Current.CancellationToken);

        Assert.True(File.Exists(output));
        Assert.Empty(handler.Received);
    }

    // ---- Output directory and file behaviour ----

    [Fact]
    public async Task FileConversion_MissingOutputDirectory_CreatesIt()
    {
        var input = WriteFile("in.csv", "a,b\n1,2\n");
        var output = Path.Combine(_tempDirectory, "nested", "deeper", "out.json");

        await new FileConverter().ConvertCsvToJsonAsync(input, output, null, TestContext.Current.CancellationToken);

        Assert.True(File.Exists(output));
    }

    // ---- Thread safety ----

    [Fact]
    public void GetInstance_ConcurrentCalls_ReturnTheSameInstance()
    {
        var instances = new ConcurrentBag<FileConverter>();

#pragma warning disable CS0618 // GetInstance() is obsolete but stays public API until 2.0 and must stay thread-safe
        Parallel.For(0, 64, _ => instances.Add(FileConverter.GetInstance()));
#pragma warning restore CS0618

        Assert.Single(instances.Distinct());
    }

    [Fact]
    public async Task FileConversion_ParallelConversionsOnOneInstance_AllProduceTheirOwnResult()
    {
        var converter = new FileConverter();
        var jobs = Enumerable.Range(0, 20).Select(async i =>
        {
            var input = WriteFile($"in{i}.csv", $"id,value\n{i},v{i}\n");
            var output = Path.Combine(_tempDirectory, $"out{i}.json");
            await converter.ConvertCsvToJsonAsync(input, output, null, TestContext.Current.CancellationToken);
            using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
            return (Expected: i, Actual: doc.RootElement[0].GetProperty("id").GetInt32());
        });

        var results = await Task.WhenAll(jobs);

        Assert.True(results.All(r => r.Expected == r.Actual));
    }
}
