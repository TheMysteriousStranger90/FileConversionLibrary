using System.Text;
using FileConversionLibrary.Readers;

namespace FileConversionLibrary.Tests;

public sealed class CsvFileReaderTests : IDisposable
{
    private string _tempDirectory = null!;
    private CsvFileReader _reader = null!;
    public CsvFileReaderTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "fcl-csvreader-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
        _reader = new CsvFileReader();
    }
    public void Dispose()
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

    [Theory]

    [InlineData(",")]

    [InlineData(";")]

    [InlineData("\t")]

    [InlineData("|")]
    public async Task ReadAsync_DelimiterInFile_IsDetected(string delimiter)
    {
        var path = WriteFile($"Name{delimiter}Age\nAlice{delimiter}30\nBob{delimiter}25\n");

        var result = await _reader.ReadAsync(path);

        Assert.Equal(new[] { "Name", "Age" }, result.Headers);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal(new[] { "Bob", "25" }, result.Rows[1]);
    }

    [Fact]
    public async Task ReadAsync_QuotedFieldsWithDelimiterAndNewline_KeepsFieldIntact()
    {
        var path = WriteFile("Name,Note\n\"Doe, John\",\"line1\nline2\"\nJane,plain\n");

        var result = await _reader.ReadAsync(path);

        Assert.Equal("Doe, John", result.Rows[0][0]);
        Assert.Contains("line1", result.Rows[0][1]);
        Assert.Contains("line2", result.Rows[0][1]);
        Assert.Equal(2, result.Rows.Count);
    }

    [Fact]
    public async Task ReadAsync_Utf8BomAndCyrillic_ReadsHeadersWithoutBom()
    {
        var path = WriteFile("Имя,Город\nОлена,Київ\n", new UTF8Encoding(true));

        var result = await _reader.ReadAsync(path);

        Assert.Equal("Имя", result.Headers[0]);
        Assert.Equal("Київ", result.Rows[0][1]);
    }

    [Fact]
    public async Task ReadAsync_DelimiterOnlyAfterFifthLine_DetectsFromFirstLines()
    {
        var builder = new StringBuilder("A;B\n");
        for (int i = 0; i < 1000; i++)
        {
            builder.Append(i).Append(';').Append(i * 2).Append('\n');
        }

        var path = WriteFile(builder.ToString());

        var result = await _reader.ReadAsync(path);

        Assert.Equal(new[] { "A", "B" }, result.Headers);
        Assert.Equal(1000, result.Rows.Count);
    }

    [Fact]
    public async Task ReadAsync_EmptyFile_ThrowsInvalidDataException()
    {
        var path = WriteFile(string.Empty);

        await Assert.ThrowsAsync<InvalidDataException>(() => _reader.ReadAsync(path));
    }

    [Fact]
    public async Task ReadAsync_MissingFile_ThrowsFileNotFoundException()
    {
        var path = Path.Combine(_tempDirectory, "missing.csv");

        await Assert.ThrowsAsync<FileNotFoundException>(() => _reader.ReadAsync(path));
    }

    // ---- The handler hears about failures only, never about successful recovery ----

    private sealed class CountingHandler : FileConversionLibrary.Interfaces.IExceptionHandler
    {
        public List<Exception> Received { get; } = [];

        public void Handle(Exception exception) => Received.Add(exception);
    }

    [Fact]
    public async Task ReadAsync_RaggedRowsRecoveredByCustomParser_DoesNotNotifyHandler()
    {
        var handler = new CountingHandler();
        var path = WriteFile("a,b\n1,2,3\n4\n");

        var result = await new CsvFileReader(handler).ReadAsync(path);

        Assert.NotEmpty(result.Rows);
        Assert.Empty(handler.Received);
    }

    [Fact]
    public async Task ReadAsync_MissingFile_NotifiesHandlerOnce()
    {
        var handler = new CountingHandler();

        await Assert.ThrowsAsync<FileNotFoundException>(
            () => new CsvFileReader(handler).ReadAsync(Path.Combine(_tempDirectory, "missing.csv")));

        Assert.Single(handler.Received);
    }
}
