using System.Xml.Linq;
using FileConversionLibrary.Converters;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Tests;

public class CsvToXmlConverterTests
{
    private CsvToXmlConverter _converter = null!;
    private CsvData _simpleCsvData = null!;
    public CsvToXmlConverterTests()
    {
        _converter = new CsvToXmlConverter();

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
    public void Convert_DefaultOptions_ReturnsNonEmptyString()
    {
        var result = _converter.Convert(_simpleCsvData);
        Assert.NotNull(result);
        Assert.NotEmpty(result);
    }

    [Fact]
    public void Convert_DefaultOptions_ProducesValidXml()
    {
        var result = _converter.Convert(_simpleCsvData);
        Assert.Null(Record.Exception(() => XDocument.Parse(result)));
    }

    [Fact]
    public void Convert_DefaultOptions_HasRootElement()
    {
        var result = _converter.Convert(_simpleCsvData);
        var doc = XDocument.Parse(result);
        Assert.NotNull(doc.Root);
        Assert.Equal("root", doc.Root!.Name.LocalName);
    }

    [Fact]
    public void Convert_DefaultOptions_CorrectRowCount()
    {
        var result = _converter.Convert(_simpleCsvData);
        var doc = XDocument.Parse(result);
        var rows = doc.Root!.Descendants("row").ToList();
        Assert.Equal(3, rows.Count);
    }

    [Fact]
    public void Convert_DefaultOptions_DataValuesPresent()
    {
        var result = _converter.Convert(_simpleCsvData);
        Assert.Contains("Alice", result);
        Assert.Contains("London", result);
    }

    // ---- CData ----

    [Fact]
    public void Convert_UseCDataTrue_OutputContainsCData()
    {
        // CData is only added when value contains special XML chars (<, >, &, \n)
        var data = new CsvData
        {
            Headers = ["Name", "Description"],
            Rows = [["Alice", "A & B < C > D"]]
        };
        var opts = new Dictionary<string, object> { ["useCData"] = true };
        var result = _converter.Convert(data, opts);
        Assert.Contains("<![CDATA[", result);
    }

    [Fact]
    public void Convert_UseCDataFalse_OutputDoesNotContainCData()
    {
        var data = new CsvData
        {
            Headers = ["Name", "Description"],
            Rows = [["Alice", "A & B < C > D"]]
        };
        var opts = new Dictionary<string, object> { ["useCData"] = false };
        var result = _converter.Convert(data, opts);
        Assert.DoesNotContain("<![CDATA[", result);
    }

    // ---- IncludeRowNumbers ----

    [Fact]
    public void Convert_IncludeRowNumbersTrue_RowsHaveNumberAttribute()
    {
        var opts = new Dictionary<string, object> { ["includeRowNumbers"] = true };
        var result = _converter.Convert(_simpleCsvData, opts);
        var doc = XDocument.Parse(result);
        var firstRow = doc.Root!.Descendants("row").First();
        var numberAttr = firstRow.Attribute("number");
        Assert.NotNull(numberAttr);
        Assert.Equal("1", numberAttr!.Value);
    }

    // ---- Attributes output format ----
    // The option key is "format" (not "outputFormat")

    [Fact]
    public void Convert_AttributesFormat_ValuesAsAttributes()
    {
        var opts = new Dictionary<string, object> { ["format"] = CsvToXmlConverter.XmlOutputFormat.Attributes };
        var result = _converter.Convert(_simpleCsvData, opts);
        var doc = XDocument.Parse(result);
        var firstRow = doc.Root!.Descendants("row").First();
        Assert.Equal("Alice", firstRow.Attribute("Name")?.Value);
    }

    // ---- Empty rows ----

    [Fact]
    public void Convert_NoRows_ProducesValidXml()
    {
        var data = new CsvData { Headers = ["A", "B"], Rows = [] };
        var result = _converter.Convert(data);
        Assert.Null(Record.Exception(() => XDocument.Parse(result)));
    }

    [Fact]
    public void Convert_NoRows_RootHasNoRowChildren()
    {
        var data = new CsvData { Headers = ["A", "B"], Rows = [] };
        var result = _converter.Convert(data);
        var doc = XDocument.Parse(result);
        var rows = doc.Root!.Descendants("row").ToList();
        Assert.Empty(rows);
    }

    // ---- Typed options (1.9: string enum options, timestamp, metadata, comments) ----

    private static readonly CsvData OptionsData = new()
    {
        Headers = ["First Name", "Age"],
        Rows = [["Alice", "30"], ["Bob", "25"]]
    };

    [Fact]
    public void Convert_OutputFormatAttributesAsString_WritesValuesAsAttributes()
    {
        var xml = new FileConverter().ConvertCsvToXml(OptionsData,
            new XmlConversionOptions { OutputFormat = "attributes" });

        var firstRow = XDocument.Parse(xml).Root!.Elements().First();
        Assert.Contains("Alice", firstRow.Attributes().Select(a => a.Value));
        Assert.False(firstRow.HasElements);
    }

    [Fact]
    public void Convert_NamingConventionCamelCaseAsString_RenamesElements()
    {
        var xml = new FileConverter().ConvertCsvToXml(OptionsData,
            new XmlConversionOptions { NamingConvention = "CamelCase" });

        var names = XDocument.Parse(xml).Descendants().Select(e => e.Name.LocalName).ToList();
        Assert.Contains("firstName", names);
    }

    [Fact]
    public void Convert_UnknownOutputFormat_ThrowsArgumentException()
    {
        var options = new XmlConversionOptions { OutputFormat = "Spreadsheet" };

        var ex = Assert.Throws<ArgumentException>(() => new FileConverter().ConvertCsvToXml(OptionsData, options));

        Assert.Contains("Elements", ex!.Message);
    }

    [Fact]
    public void Convert_IncludeTimestamp_AddsUtcGeneratedAttribute()
    {
        var converter = new CsvToXmlConverter(new FixedTimeProvider(new DateTimeOffset(2026, 12, 20, 7, 33, 0, TimeSpan.Zero)));

        var xml = converter.Convert(OptionsData, new Dictionary<string, object> { ["includeTimestamp"] = true });

        Assert.Equal("2026-12-20T07:33:00Z", XDocument.Parse(xml).Root!.Attribute("generated")!.Value);
    }

    [Fact]
    public void Convert_IncludeMetadata_AddsRowAndColumnCounts()
    {
        var xml = new FileConverter().ConvertCsvToXml(OptionsData, new XmlConversionOptions { IncludeMetadata = true });

        var root = XDocument.Parse(xml).Root!;
        Assert.Equal("2", root.Attribute("totalRows")!.Value);
        Assert.Equal("2", root.Attribute("totalColumns")!.Value);
    }

    [Fact]
    public void Convert_AddComments_AddsSourceComment()
    {
        var xml = new FileConverter().ConvertCsvToXml(OptionsData, new XmlConversionOptions { AddComments = true });

        var comment = XDocument.Parse(xml).Nodes().OfType<XComment>().Single();
        Assert.Contains("2 rows", comment.Value);
        Assert.Contains("2 columns", comment.Value);
    }

    [Fact]
    public void Convert_DefaultTypedOptions_AddsNoTimestampMetadataOrComment()
    {
        var xml = new FileConverter().ConvertCsvToXml(OptionsData, new XmlConversionOptions());

        var doc = XDocument.Parse(xml);
        Assert.Empty(doc.Root!.Attributes());
        Assert.Empty(doc.Nodes().OfType<XComment>());
    }
}
