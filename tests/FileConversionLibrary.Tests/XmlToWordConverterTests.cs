using System.IO.Compression;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Wordprocessing;
using FileConversionLibrary.Converters;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Tests;

public class XmlToWordConverterTests
{
    private XmlToWordConverter _converter = null!;
    private XmlData _simpleXmlData = null!;
    private XmlData _complexXmlData = null!;
    public XmlToWordConverterTests()
    {
        _converter = new XmlToWordConverter();

        // Simple XML
        var simpleXml = @"<?xml version=""1.0""?>
<products>
    <product id=""1"">
        <name>Widget</name>
        <price>19.99</price>
    </product>
    <product id=""2"">
        <name>Gadget</name>
        <price>29.99</price>
    </product>
</products>";
        _simpleXmlData = new XmlData { Document = XDocument.Parse(simpleXml) };

        // Complex nested XML
        var complexXml = @"<?xml version=""1.0""?>
<company>
    <department name=""Engineering"">
        <employee id=""101"">
            <name>John Doe</name>
            <role>Developer</role>
        </employee>
    </department>
</company>";
        _complexXmlData = new XmlData { Document = XDocument.Parse(complexXml) };
    }

    // ---- Argument guards ----

    [Fact]
    public void Convert_NullInput_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => _converter.Convert(null!));
    }

    [Fact]
    public void Convert_NullDocument_ThrowsArgumentException()
    {
        var data = new XmlData { Document = null! };
        Assert.Throws<ArgumentException>(() => _converter.Convert(data));
    }

    // ---- Default behaviour ----

    [Fact]
    public void Convert_DefaultOptions_ReturnsByteArray()
    {
        var result = _converter.Convert(_simpleXmlData);
        Assert.NotNull(result);
        Assert.NotEmpty(result);
    }

    [Fact]
    public void Convert_DefaultOptions_IsValidZipFile()
    {
        var result = _converter.Convert(_simpleXmlData);
        // ZIP/DOCX magic bytes: PK (0x50 0x4B)
        Assert.Equal(0x50, result[0]); // P
        Assert.Equal(0x4B, result[1]); // K
    }

    [Fact]
    public void Convert_DefaultOptions_ContainsWordDocumentXml()
    {
        var result = _converter.Convert(_simpleXmlData);
        using var stream = new MemoryStream(result);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        var documentEntry = archive.GetEntry("word/document.xml");
        Assert.NotNull(documentEntry); // word/document.xml must exist

        using var reader = new StreamReader(documentEntry!.Open());
        var content = reader.ReadToEnd();
        Assert.Contains("<w:document", content);
    }

    [Fact]
    public void Convert_DefaultOptions_ValidDocumentStructure()
    {
        var result = _converter.Convert(_simpleXmlData);
        using var stream = new MemoryStream(result);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        var documentEntry = archive.GetEntry("word/document.xml");
        using var docStream = documentEntry!.Open();
        var doc = XDocument.Load(docStream);

        Assert.NotNull(doc.Root);
        Assert.Equal("document", doc.Root!.Name.LocalName);
    }

    // ---- Options testing ----

    [Fact]
    public void Convert_UseTableTrue_ProducesValidDocx()
    {
        var options = new Dictionary<string, object>
        {
            ["useTable"] = true
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.Equal(0x50, result[0]); // Still valid ZIP/DOCX
    }

    [Fact]
    public void Convert_LandscapeOrientation_ProducesValidDocx()
    {
        var options = new Dictionary<string, object>
        {
            ["orientation"] = "landscape"
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.Equal(0x50, result[0]); // Still valid ZIP/DOCX
    }

    [Fact]
    public void Convert_CustomFontSize_ProducesValidDocx()
    {
        var options = new Dictionary<string, object>
        {
            ["fontSize"] = 14
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.Equal(0x50, result[0]); // Still valid ZIP/DOCX
    }

    [Fact]
    public void Convert_HierarchicalView_ProducesValidDocx()
    {
        var options = new Dictionary<string, object>
        {
            ["hierarchicalView"] = true
        };
        var result = _converter.Convert(_complexXmlData, options);
        Assert.Equal(0x50, result[0]); // Still valid ZIP/DOCX
    }

    // ---- Edge cases ----

    [Fact]
    public void Convert_EmptyXml_ProducesValidDocx()
    {
        var emptyXml = @"<?xml version=""1.0""?><root></root>";
        var data = new XmlData { Document = XDocument.Parse(emptyXml) };
        var result = _converter.Convert(data);
        Assert.Equal(0x50, result[0]); // Still valid ZIP/DOCX
    }

    [Fact]
    public void Convert_SingleElement_ProducesValidDocx()
    {
        var singleXml = @"<?xml version=""1.0""?><root><value>Test</value></root>";
        var data = new XmlData { Document = XDocument.Parse(singleXml) };
        var result = _converter.Convert(data);
        Assert.Equal(0x50, result[0]); // Still valid ZIP/DOCX
    }

    [Fact]
    public void Convert_ComplexNesting_ProducesValidDocx()
    {
        var result = _converter.Convert(_complexXmlData);
        using var stream = new MemoryStream(result);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        var documentEntry = archive.GetEntry("word/document.xml");
        Assert.NotNull(documentEntry);
    }

    // ---- Typed options (1.9: title, timestamp, orientation, table styling) ----

#pragma warning disable CS0618 // Headers/Rows are how in-memory callers feed tabular XML to Word
    private static XmlData TabularDocument() => new()
    {
        Document = XDocument.Parse("<items><item><name>Widget</name></item><item><name>Gadget</name></item><item><name>Gizmo</name></item></items>"),
        Headers = ["name"],
        Rows = [["Widget"], ["Gadget"], ["Gizmo"]]
    };
#pragma warning restore CS0618

    [Fact]
    public void Convert_ExplicitTitle_ReplacesDefaultTitle()
    {
        var docx = new FileConverter().ConvertXmlToWord(TabularDocument(), new WordConversionOptions { Title = "Inventory" });

        var text = OutputInspector.WordText(docx);
        Assert.Contains("Inventory", text);
        Assert.DoesNotContain("XML Data Export", text);
    }

    [Fact]
    public void Convert_DefaultTypedOptions_KeepsXmlTitleWithoutTimestamp()
    {
        var docx = new FileConverter().ConvertXmlToWord(TabularDocument(), new WordConversionOptions());

        var text = OutputInspector.WordText(docx);
        Assert.Contains("XML Data Export", text);
        Assert.DoesNotContain("CSV Data Export", text);
        Assert.DoesNotContain("Generated on", text);
    }

    [Fact]
    public void Convert_ExplicitTimestamp_AddsUtcStamp()
    {
        var converter = new XmlToWordConverter(new FixedTimeProvider(new DateTimeOffset(2026, 12, 20, 7, 33, 0, TimeSpan.Zero)));

        var docx = converter.Convert(TabularDocument(), new Dictionary<string, object> { ["includeTimestamp"] = true });

        Assert.Contains("Generated on: 2026-12-20 07:33:00 UTC", OutputInspector.WordText(docx));
    }

    [Fact]
    public void Convert_LandscapeOrientation_AddsLandscapeSectionAtEnd()
    {
        var docx = new FileConverter().ConvertXmlToWord(TabularDocument(), new WordConversionOptions { PageOrientation = "Landscape" });

        var (lastIsSection, orientation) = OutputInspector.WithWordBody(docx, body =>
            (body.LastChild is SectionProperties, body.Descendants<PageSize>().Single().Orient?.Value));
        Assert.True(lastIsSection);
        Assert.Equal(PageOrientationValues.Landscape, orientation);
    }

    [Fact]
    public void Convert_IncludeRowNumbers_AddsNumberColumn()
    {
        var docx = new FileConverter().ConvertXmlToWord(TabularDocument(), new WordConversionOptions { IncludeRowNumbers = true });

        var firstColumn = OutputInspector.WithWordBody(docx, body =>
            body.Descendants<TableRow>().Select(r => r.Elements<TableCell>().First().InnerText).ToList());
        Assert.Equal(new[] { "#", "1", "2", "3" }, firstColumn);
    }

    [Fact]
    public void Convert_AlternateRowColors_ShadesEverySecondDataRow()
    {
        var docx = new FileConverter().ConvertXmlToWord(TabularDocument(), new WordConversionOptions { AlternateRowColors = true });

        var shaded = OutputInspector.WithWordBody(docx, body => body.Descendants<TableRow>().Skip(1)
            .Select(r => r.Descendants<Shading>().Any(s => s.Fill?.Value == "F2F2F2")).ToList());
        Assert.Equal(new[] { false, true, false }, shaded);
    }

    [Fact]
    public void Convert_AddBordersFalse_TableHasNoBorders()
    {
        var docx = new FileConverter().ConvertXmlToWord(TabularDocument(), new WordConversionOptions { AddBorders = false });

        var hasBorders = OutputInspector.WithWordBody(docx, body => body.Descendants<TableBorders>().Any());
        Assert.False(hasBorders);
    }
}
