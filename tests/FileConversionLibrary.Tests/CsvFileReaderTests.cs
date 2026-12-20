using System.Text;
using FileConversionLibrary.Readers;

namespace FileConversionLibrary.Tests;

[TestFixture]
public class CsvFileReaderTests
{
    private string _tempDirectory = null!;
    private CsvFileReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "fcl-csvreader-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
        _reader = new CsvFileReader();
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    private string WriteFile(string content, Encoding? encoding = null)
    {
        var path = Path.Combine(_tempDirectory, Guid.NewGuid().ToString("N") + ".csv");
        File.WriteAllText(path, content, encoding ?? new UTF8Encoding(false));
        return path;
    }

    [TestCase(",")]
    [TestCase(";")]
    [TestCase("\t")]
    [TestCase("|")]
    public async Task ReadAsync_DelimiterInFile_IsDetected(string delimiter)
    {
        var path = WriteFile($"Name{delimiter}Age\nAlice{delimiter}30\nBob{delimiter}25\n");

        var result = await _reader.ReadAsync(path);

        Assert.That(result.Headers, Is.EqualTo(new[] { "Name", "Age" }));
        Assert.That(result.Rows, Has.Count.EqualTo(2));
        Assert.That(result.Rows[1], Is.EqualTo(new[] { "Bob", "25" }));
    }

    [Test]
    public async Task ReadAsync_QuotedFieldsWithDelimiterAndNewline_KeepsFieldIntact()
    {
        var path = WriteFile("Name,Note\n\"Doe, John\",\"line1\nline2\"\nJane,plain\n");

        var result = await _reader.ReadAsync(path);

        Assert.That(result.Rows[0][0], Is.EqualTo("Doe, John"));
        Assert.That(result.Rows[0][1], Does.Contain("line1").And.Contain("line2"));
        Assert.That(result.Rows, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task ReadAsync_Utf8BomAndCyrillic_ReadsHeadersWithoutBom()
    {
        var path = WriteFile("Имя,Город\nОлена,Київ\n", new UTF8Encoding(true));

        var result = await _reader.ReadAsync(path);

        Assert.That(result.Headers[0], Is.EqualTo("Имя"));
        Assert.That(result.Rows[0][1], Is.EqualTo("Київ"));
    }

    [Test]
    public async Task ReadAsync_DelimiterOnlyAfterFifthLine_DetectsFromFirstLines()
    {
        var builder = new StringBuilder("A;B\n");
        for (int i = 0; i < 1000; i++)
        {
            builder.Append(i).Append(';').Append(i * 2).Append('\n');
        }

        var path = WriteFile(builder.ToString());

        var result = await _reader.ReadAsync(path);

        Assert.That(result.Headers, Is.EqualTo(new[] { "A", "B" }));
        Assert.That(result.Rows, Has.Count.EqualTo(1000));
    }

    [Test]
    public void ReadAsync_EmptyFile_ThrowsInvalidDataException()
    {
        var path = WriteFile(string.Empty);

        Assert.ThrowsAsync<InvalidDataException>(() => _reader.ReadAsync(path));
    }

    [Test]
    public void ReadAsync_MissingFile_ThrowsFileNotFoundException()
    {
        var path = Path.Combine(_tempDirectory, "missing.csv");

        Assert.ThrowsAsync<FileNotFoundException>(() => _reader.ReadAsync(path));
    }

    // ---- The handler hears about failures only, never about successful recovery ----

    private sealed class CountingHandler : FileConversionLibrary.Interfaces.IExceptionHandler
    {
        public List<Exception> Received { get; } = [];

        public void Handle(Exception exception) => Received.Add(exception);
    }

    [Test]
    public async Task ReadAsync_RaggedRowsRecoveredByCustomParser_DoesNotNotifyHandler()
    {
        var handler = new CountingHandler();
        var path = WriteFile("a,b\n1,2,3\n4\n");

        var result = await new CsvFileReader(handler).ReadAsync(path);

        Assert.That(result.Rows, Is.Not.Empty);
        Assert.That(handler.Received, Is.Empty);
    }

    [Test]
    public void ReadAsync_MissingFile_NotifiesHandlerOnce()
    {
        var handler = new CountingHandler();

        Assert.ThrowsAsync<FileNotFoundException>(
            () => new CsvFileReader(handler).ReadAsync(Path.Combine(_tempDirectory, "missing.csv")));

        Assert.That(handler.Received, Has.Count.EqualTo(1));
    }
}
