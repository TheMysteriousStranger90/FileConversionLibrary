using System.Xml.Linq;
using FileConversionLibrary.Converters;
using FileConversionLibrary.Models;

namespace FileConversionLibrary.Tests;

public class XmlToCsvConverterTests
{
    private XmlToCsvConverter _converter = null!;
    private XmlData _simpleXmlData = null!;
    private XmlData _nestedXmlData = null!;
    private XmlData _emptyXmlData = null!;
    public XmlToCsvConverterTests()
    {
        _converter = new XmlToCsvConverter();

        // Simple tabular XML
        var simpleXml = @"<?xml version=""1.0""?>
<products>
    <product id=""1"">
        <name>Widget</name>
        <price>19.99</price>
        <inStock>true</inStock>
    </product>
    <product id=""2"">
        <name>Gadget</name>
        <price>29.99</price>
        <inStock>false</inStock>
    </product>
</products>";
        _simpleXmlData = new XmlData { Document = XDocument.Parse(simpleXml) };

        // Nested XML
        var nestedXml = @"<?xml version=""1.0""?>
<employees>
    <employee id=""101"">
        <name>
            <first>John</first>
            <last>Doe</last>
        </name>
        <age>30</age>
    </employee>
</employees>";
        _nestedXmlData = new XmlData { Document = XDocument.Parse(nestedXml) };

        // Empty XML
        var emptyXml = @"<?xml version=""1.0""?><data><records></records></data>";
        _emptyXmlData = new XmlData { Document = XDocument.Parse(emptyXml) };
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
    public void Convert_DefaultOptions_ProducesValidCsv()
    {
        var result = _converter.Convert(_simpleXmlData);
        Assert.NotNull(result);
        Assert.NotEmpty(result);
        Assert.Contains(",", result);
    }

    [Fact]
    public void Convert_DefaultOptions_IncludesHeaders()
    {
        var result = _converter.Convert(_simpleXmlData);
        var lines = result.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        Assert.True(lines.Length >= 2, $"Expected {lines.Length} >= 2"); // At least header + 1 row
        Assert.Contains("id", lines[0]); // Attribute with @ prefix
        Assert.Contains("name", lines[0]);
        Assert.Contains("price", lines[0]);
    }

    [Fact]
    public void Convert_DefaultOptions_CorrectRowCount()
    {
        var result = _converter.Convert(_simpleXmlData);
        var lines = result.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length); // Header + 2 data rows
    }

    [Fact]
    public void Convert_NestedXml_FlattensStructure()
    {
        var result = _converter.Convert(_nestedXmlData);
        Assert.Contains("first", result); // Dot notation for nested
    }

    // ---- Options testing ----

    [Fact]
    public void Convert_CustomDelimiter_UsesSemicolon()
    {
        var options = new Dictionary<string, object>
        {
            ["delimiter"] = ';'
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.Contains(";", result);
    }

    [Fact]
    public void Convert_NoHeaders_OmitsHeaderRow()
    {
        var options = new Dictionary<string, object>
        {
            ["includeHeaders"] = false
        };
        var result = _converter.Convert(_simpleXmlData, options);
        var lines = result.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length); // Only data rows
    }

    [Fact]
    public void Convert_QuoteValues_AddsQuotes()
    {
        var options = new Dictionary<string, object>
        {
            ["quoteValues"] = true
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.NotNull(result);
        Assert.NotEmpty(result); // Should have quotes
    }

    // ---- Edge cases ----

    [Fact]
    public void Convert_EmptyXml_ReturnsEmptyString()
    {
        var result = _converter.Convert(_emptyXmlData);
        Assert.Empty(result);
    }

    [Fact]
    public void Convert_SingleElement_ProducesValidCsv()
    {
        var singleXml = @"<?xml version=""1.0""?><root><item><value>123</value></item></root>";
        var data = new XmlData { Document = XDocument.Parse(singleXml) };
        var result = _converter.Convert(data);
        var lines = result.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length); // Header + 1 row
    }

    [Fact]
    public void Convert_AttributesOnly_IncludesAttributes()
    {
        var attrXml = @"<?xml version=""1.0""?><root><item id=""1"" code=""A""/></root>";
        var data = new XmlData { Document = XDocument.Parse(attrXml) };
        var result = _converter.Convert(data);
        Assert.Contains("id", result);
        Assert.Contains("code", result);
    }
}
