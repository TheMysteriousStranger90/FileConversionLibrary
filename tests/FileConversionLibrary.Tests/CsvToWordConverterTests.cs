using System.IO.Compression;
using DocumentFormat.OpenXml.Wordprocessing;
using FileConversionLibrary.Converters;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Tests;

public class CsvToWordConverterTests
{
    private CsvToWordConverter _converter = null!;
    private CsvData _simpleCsvData = null!;
    public CsvToWordConverterTests()
    {
        _converter = new CsvToWordConverter();

        _simpleCsvData = new CsvData
        {
            Headers = ["Name", "Age", "City"],
            Rows =
            [
                ["Alice", "28", "London"],
                ["Bob", "35", "Paris"],
                ["Carol", "22", "Berlin"]
            ]
        };
    }

    private static string ReadDocumentXml(byte[] docxBytes)
    {
        using var ms = new MemoryStream(docxBytes);
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        var entry = zip.GetEntry("word/document.xml")
                    ?? throw new InvalidDataException("word/document.xml not found");
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }

    // ---- Argument guards ----

    [Fact]
    public void Convert_NullInput_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => _converter.Convert(null!));
    }

    [Fact]
    public void Convert_EmptyHeaders_ThrowsArgumentException()
    {
        var data = new CsvData { Headers = [], Rows = [] };
        Assert.Throws<ArgumentException>(() => _converter.Convert(data));
    }

    // ---- Default behaviour ----

    [Fact]
    public void Convert_DefaultOptions_ReturnsByteArray()
    {
        var result = _converter.Convert(_simpleCsvData);
        Assert.NotNull(result);
        Assert.NotEmpty(result);
    }

    [Fact]
    public void Convert_DefaultOptions_StartsWithZipMagicBytes()
    {
        var result = _converter.Convert(_simpleCsvData);
        // ZIP/OOXML magic bytes: PK (0x50 0x4B)
        Assert.Equal(0x50, result[0]);
        Assert.Equal(0x4B, result[1]);
    }

    [Fact]
    public void Convert_DefaultOptions_ContainsWordDocumentXml()
    {
        var result = _converter.Convert(_simpleCsvData);
        Assert.Null(Record.Exception(() => ReadDocumentXml(result)));
    }

    [Fact]
    public void Convert_DefaultOptions_ContainsTable()
    {
        var result = _converter.Convert(_simpleCsvData);
        var xml = ReadDocumentXml(result);
        Assert.Contains("<w:tbl", xml);
    }

    [Fact]
    public void Convert_DefaultOptions_HeaderCellsPresent()
    {
        var result = _converter.Convert(_simpleCsvData);
        var xml = ReadDocumentXml(result);
        Assert.Contains("Name", xml);
        Assert.Contains("Age", xml);
        Assert.Contains("City", xml);
    }

    // ---- UseTable = false ----

    [Fact]
    public void Convert_UseTableFalse_NoTableInDocument()
    {
        var opts = new Dictionary<string, object> { ["useTable"] = false };
        var result = _converter.Convert(_simpleCsvData, opts);
        var xml = ReadDocumentXml(result);
        Assert.DoesNotContain("<w:tbl", xml);
    }

    // ---- Page orientation ----

    [Fact]
    public void Convert_LandscapeOrientation_DocumentXmlContainsLandscape()
    {
        var opts = new Dictionary<string, object> { ["pageOrientation"] = "landscape" };
        var result = _converter.Convert(_simpleCsvData, opts);
        var xml = ReadDocumentXml(result);
        Assert.Contains("landscape", xml);
    }

    // ---- IncludeRowNumbers ----

    [Fact]
    public void Convert_IncludeRowNumbersTrue_DocumentContainsRowNumber()
    {
        var opts = new Dictionary<string, object> { ["includeRowNumbers"] = true };
        var result = _converter.Convert(_simpleCsvData, opts);
        var xml = ReadDocumentXml(result);
        Assert.Contains("1", xml);
    }

    // ---- FormatAsHierarchy ----

    [Fact]
    public void Convert_FormatAsHierarchyTrue_DocumentContainsRecordText()
    {
        var opts = new Dictionary<string, object> { ["formatAsHierarchy"] = true };
        var result = _converter.Convert(_simpleCsvData, opts);
        var xml = ReadDocumentXml(result);
        Assert.Contains("Record", xml);
    }

    // ---- Title ----

    [Fact]
    public void Convert_CustomTitle_DocumentContainsTitle()
    {
        var opts = new Dictionary<string, object> { ["title"] = "My Custom Report" };
        var result = _converter.Convert(_simpleCsvData, opts);
        var xml = ReadDocumentXml(result);
        Assert.Contains("My Custom Report", xml);
    }

    // ---- Empty rows ----

    [Fact]
    public void Convert_NoRows_ProducesValidDocx()
    {
        var data = new CsvData { Headers = ["A", "B"], Rows = [] };
        var result = _converter.Convert(data);
        Assert.Null(Record.Exception(() => ReadDocumentXml(result)));
    }

    [Fact]
    public void Convert_NoRows_ContainsNoDataMessage()
    {
        var data = new CsvData { Headers = ["A", "B"], Rows = [] };
        var result = _converter.Convert(data);
        var xml = ReadDocumentXml(result);
        Assert.Contains("No data available", xml);
    }

    // ---- Typed options (1.9: explicit statistics, section properties placement) ----

    private static readonly CsvData OptionsData = new()
    {
        Headers = ["Name", "Age"],
        Rows = [["Alice", "30"], ["Bob", "25"]]
    };

    [Fact]
    public void Convert_IncludeStatisticsExplicitly_AddsStatisticsLines()
    {
        var docx = new FileConverter().ConvertCsvToWord(OptionsData, new WordConversionOptions { IncludeStatistics = true });

        var text = OutputInspector.WordText(docx);
        Assert.Contains("Total rows: 2", text);
        Assert.Contains("Total columns: 2", text);
    }

    [Fact]
    public void Convert_DefaultTypedOptions_AddsNoStatistics()
    {
        var docx = new FileConverter().ConvertCsvToWord(OptionsData, new WordConversionOptions());

        Assert.DoesNotContain("Statistics", OutputInspector.WordText(docx));
    }

    [Fact]
    public void Convert_LandscapeOrientation_SectionPropertiesAreLastBodyChild()
    {
        var docx = new FileConverter().ConvertCsvToWord(OptionsData, new WordConversionOptions { PageOrientation = "Landscape" });

        var (lastIsSection, orientation) = OutputInspector.WithWordBody(docx, body =>
            (body.LastChild is SectionProperties,
                body.Descendants<PageSize>().Single().Orient?.Value));
        Assert.True(lastIsSection);
        Assert.Equal(PageOrientationValues.Landscape, orientation);
    }
}
