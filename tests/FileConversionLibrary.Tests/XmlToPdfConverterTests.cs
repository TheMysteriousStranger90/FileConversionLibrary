using System.Xml.Linq;
using FileConversionLibrary.Converters;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Tests;

public class XmlToPdfConverterTests
{
    private XmlToPdfConverter _converter = null!;
    private XmlData _simpleXmlData = null!;
    private XmlData _complexXmlData = null!;
    public XmlToPdfConverterTests()
    {
        _converter = new XmlToPdfConverter();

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
        <employee id=""102"">
            <name>Jane Smith</name>
            <role>Manager</role>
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
    public void Convert_DefaultOptions_StartsWithPdfMagicBytes()
    {
        var result = _converter.Convert(_simpleXmlData);
        // PDF magic bytes: %PDF (0x25 0x50 0x44 0x46)
        Assert.Equal(0x25, result[0]); // %
        Assert.Equal(0x50, result[1]); // P
        Assert.Equal(0x44, result[2]); // D
        Assert.Equal(0x46, result[3]); // F
    }

    [Fact]
    public void Convert_DefaultOptions_ValidPdfStructure()
    {
        var result = _converter.Convert(_simpleXmlData);
        var pdfString = System.Text.Encoding.ASCII.GetString(result);
        Assert.Contains("%PDF", pdfString);
        Assert.Contains("%%EOF", pdfString);
    }

    // ---- Options testing ----

    [Fact]
    public void Convert_LandscapeOrientation_ProducesValidPdf()
    {
        var options = new Dictionary<string, object>
        {
            ["orientation"] = "landscape"
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.Equal(0x25, result[0]); // Still valid PDF
        Assert.NotEmpty(result);
    }

    [Fact]
    public void Convert_CustomPageSize_ProducesValidPdf()
    {
        var options = new Dictionary<string, object>
        {
            ["pageSize"] = "A3"
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.Equal(0x25, result[0]); // Still valid PDF
    }

    [Fact]
    public void Convert_CustomFontSize_ProducesValidPdf()
    {
        var options = new Dictionary<string, object>
        {
            ["fontSize"] = 14
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.Equal(0x25, result[0]); // Still valid PDF
    }

    [Fact]
    public void Convert_HierarchicalView_ProducesValidPdf()
    {
        var options = new Dictionary<string, object>
        {
            ["hierarchicalView"] = true
        };
        var result = _converter.Convert(_complexXmlData, options);
        Assert.Equal(0x25, result[0]); // Still valid PDF
        Assert.NotEmpty(result);
    }

    // ---- Edge cases ----

    [Fact]
    public void Convert_EmptyXml_ProducesValidPdf()
    {
        var emptyXml = @"<?xml version=""1.0""?><root></root>";
        var data = new XmlData { Document = XDocument.Parse(emptyXml) };
        var result = _converter.Convert(data);
        Assert.Equal(0x25, result[0]); // Still valid PDF
    }

    [Fact]
    public void Convert_SingleElement_ProducesValidPdf()
    {
        var singleXml = @"<?xml version=""1.0""?><root><value>Test</value></root>";
        var data = new XmlData { Document = XDocument.Parse(singleXml) };
        var result = _converter.Convert(data);
        Assert.Equal(0x25, result[0]); // Still valid PDF
    }

    [Fact]
    public void Convert_DeepNesting_ProducesValidPdf()
    {
        var result = _converter.Convert(_complexXmlData);
        var pdfString = System.Text.Encoding.ASCII.GetString(result);
        Assert.Contains("%%EOF", pdfString); // Valid PDF end
    }

    // ---- Typed options (1.9: title, timestamp, row numbers, orientation, font) ----

#pragma warning disable CS0618 // Headers/Rows are how in-memory callers feed tabular XML to PDF
    private static XmlData TabularDocument() => new()
    {
        Document = XDocument.Parse("<items><item><name>Widget</name></item><item><name>Gadget</name></item></items>"),
        Headers = ["name"],
        Rows = [["Widget"], ["Gadget"]]
    };
#pragma warning restore CS0618

    [Fact]
    public void Convert_ExplicitTitle_ShowsTitle()
    {
        var pdf = new FileConverter().ConvertXmlToPdf(TabularDocument(), new PdfConversionOptions { Title = "Product Catalog" });

        Assert.Contains("Product Catalog", OutputInspector.PdfText(pdf));
    }

    [Fact]
    public void Convert_DefaultTypedOptions_ShowsNoTitleAndNoTimestamp()
    {
        var pdf = new FileConverter().ConvertXmlToPdf(TabularDocument(), new PdfConversionOptions());

        var text = OutputInspector.PdfText(pdf);
        Assert.DoesNotContain("Data Export", text);
        Assert.DoesNotContain("Generated on", text);
    }

    [Fact]
    public void Convert_ExplicitTimestamp_ShowsUtcStamp()
    {
        var converter = new XmlToPdfConverter(new FixedTimeProvider(new DateTimeOffset(2026, 12, 20, 7, 33, 0, TimeSpan.Zero)));

        var pdf = converter.Convert(TabularDocument(), new Dictionary<string, object> { ["includeTimestamp"] = true });

        Assert.Contains("Generated on: 2026-12-20 07:33:00 UTC", OutputInspector.PdfText(pdf));
    }

    [Fact]
    public void Convert_IncludeRowNumbers_AddsRowNumberColumn()
    {
        var pdf = new FileConverter().ConvertXmlToPdf(TabularDocument(), new PdfConversionOptions { IncludeRowNumbers = true });

        Assert.Contains("Row #", OutputInspector.PdfText(pdf));
    }

    [Fact]
    public void Convert_LandscapeOrientation_PageIsWiderThanTall()
    {
        var pdf = new FileConverter().ConvertXmlToPdf(TabularDocument(), new PdfConversionOptions { LandscapeOrientation = true });

        var (width, height) = OutputInspector.PdfPageSize(pdf);
        Assert.True(width > height, $"Expected {width} > {height}");
    }

    [Fact]
    public void Convert_FontFamilyCourier_UsesCourier()
    {
        var pdf = new FileConverter().ConvertXmlToPdf(TabularDocument(), new PdfConversionOptions { FontFamily = "Courier" });

        Assert.Contains(OutputInspector.PdfFontNames(pdf), x => x.StartsWith("Courier", StringComparison.Ordinal));
    }
}
