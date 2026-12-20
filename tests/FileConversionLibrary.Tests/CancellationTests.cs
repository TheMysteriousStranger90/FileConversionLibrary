using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using FileConversionLibrary.Factories;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models.Options;
using FileConversionLibrary.Readers;
using FileConversionLibrary.Writers;

namespace FileConversionLibrary.Tests;

[TestFixture]
public class CancellationTests
{
    private string _tempDirectory = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "fcl-cancel-" + Guid.NewGuid().ToString("N"));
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

    private string WriteLargeCsv(int rows)
    {
        var builder = new StringBuilder("id,name,price\n");
        for (int i = 0; i < rows; i++)
        {
            builder.Append(i).Append(",item").Append(i).Append(",1.5\n");
        }

        return WriteFile("large.csv", builder.ToString());
    }

    [Test]
    public void ConvertCsvToJsonAsync_AlreadyCanceled_ThrowsOperationCanceledAndWritesNothing()
    {
        var handler = new RecordingHandler();
        var input = WriteFile("in.csv", "a,b\n1,2\n");
        var output = Path.Combine(_tempDirectory, "out.json");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.That(() => WithHandler(handler).ConvertCsvToJsonAsync(input, output, null, cts.Token),
            Throws.InstanceOf<OperationCanceledException>());

        Assert.That(File.Exists(output), Is.False);
        Assert.That(handler.Received, Is.Empty);
    }

    [Test]
    public void ConvertCsvToJsonAsync_CanceledWhileReadingLargeFile_LeavesNoPartialOrTemporaryFiles()
    {
        var input = WriteLargeCsv(300_000);
        var output = Path.Combine(_tempDirectory, "out.json");
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(20));

        Assert.That(() => new FileConverter().ConvertCsvToJsonAsync(input, output, null, cts.Token),
            Throws.InstanceOf<OperationCanceledException>());

        Assert.That(Directory.GetFiles(_tempDirectory).Select(Path.GetFileName), Is.EqualTo(new[] { "large.csv" }));
    }

    [Test]
    public async Task ConvertXmlToCsvAsync_CanceledWithExistingOutput_KeepsPreviousOutput()
    {
        var input = WriteFile("in.xml", "<r><i><v>1</v></i><i><v>2</v></i></r>");
        var output = WriteFile("out.csv", "PREVIOUS");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.That(() => new FileConverter().ConvertXmlToCsvAsync(input, output, null, cts.Token),
            Throws.InstanceOf<OperationCanceledException>());

        Assert.That(await File.ReadAllTextAsync(output), Is.EqualTo("PREVIOUS"));
    }

    [Test]
    public async Task ConvertCsvToJsonAsync_WithToken_ReplacesOutputWithoutLeavingTemporaryFiles()
    {
        var input = WriteFile("in.csv", "a,b\n1,2\n");
        var output = WriteFile("out.json", "PREVIOUS");

        await new FileConverter().ConvertCsvToJsonAsync(input, output, null, CancellationToken.None);

        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(output));
        Assert.That(json.RootElement[0].GetProperty("a").GetInt32(), Is.EqualTo(1));
        Assert.That(Directory.GetFiles(_tempDirectory).Select(Path.GetFileName),
            Is.EquivalentTo(new[] { "in.csv", "out.json" }));
    }

    [TestCase("pdf")]
    [TestCase("word")]
    [TestCase("yaml")]
    public async Task FileConversions_WithToken_ProduceOutput(string target)
    {
        var input = WriteFile("in.csv", "a,b\n1,2\n");
        var converter = new FileConverter();
        var output = Path.Combine(_tempDirectory, "out." + target);

        await (target switch
        {
            "pdf" => converter.ConvertCsvToPdfAsync(input, output, null, CancellationToken.None),
            "word" => converter.ConvertCsvToWordAsync(input, Path.ChangeExtension(output, ".docx"), null,
                CancellationToken.None),
            _ => converter.ConvertCsvToYamlAsync(input, output, new YamlConversionOptions(), CancellationToken.None)
        });

        Assert.That(Directory.GetFiles(_tempDirectory).Length, Is.EqualTo(2));
    }

    [Test]
    public void ConvertStreamToStringAsync_AlreadyCanceled_ThrowsOperationCanceledWithoutNotifyingHandler()
    {
        var handler = new RecordingHandler();
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("a,b\n1,2\n"));
        var options = new JsonConversionOptions { SourceFormat = "csv", TargetFormat = "json" };
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.That(() => WithHandler(handler).ConvertStreamToStringAsync(input, options, cts.Token),
            Throws.InstanceOf<OperationCanceledException>());

        Assert.That(handler.Received, Is.Empty);
    }

    [Test]
    public async Task ConvertStreamToBytesAsync_WithToken_ConvertsNormally()
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("a,b\n1,2\n"));
        var options = new PdfConversionOptions { SourceFormat = "csv", TargetFormat = "pdf" };

        var pdf = await new FileConverter().ConvertStreamToBytesAsync(input, options, CancellationToken.None);

        Assert.That(Encoding.ASCII.GetString(pdf, 0, 5), Is.EqualTo("%PDF-"));
    }
}
