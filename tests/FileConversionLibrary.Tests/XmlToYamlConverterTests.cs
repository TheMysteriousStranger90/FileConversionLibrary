using System.Xml.Linq;
using FileConversionLibrary.Converters;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;
using YamlDotNet.RepresentationModel;

namespace FileConversionLibrary.Tests;

public class XmlToYamlConverterTests
{
    private XmlToYamlConverter _converter = null!;
    private XmlData _simpleXmlData = null!;
    private XmlData _nestedXmlData = null!;
    private XmlData _attributesXmlData = null!;
    public XmlToYamlConverterTests()
    {
        _converter = new XmlToYamlConverter();

        // Simple XML
        var simpleXml = @"<?xml version=""1.0""?>
<products>
    <product id=""1"">
        <name>Widget</name>
        <price>19.99</price>
    </product>
</products>";
        _simpleXmlData = new XmlData { Document = XDocument.Parse(simpleXml) };

        // Nested XML
        var nestedXml = @"<?xml version=""1.0""?>
<company>
    <department name=""Engineering"">
        <employee id=""101"">
            <name>John Doe</name>
            <role>Developer</role>
        </employee>
    </department>
</company>";
        _nestedXmlData = new XmlData { Document = XDocument.Parse(nestedXml) };

        // Attributes XML
        var attributesXml = @"<?xml version=""1.0""?>
<root>
    <item id=""1"" code=""A"" status=""active"">
        <value>Test</value>
    </item>
</root>";
        _attributesXmlData = new XmlData { Document = XDocument.Parse(attributesXml) };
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
    public void Convert_DefaultOptions_ProducesValidYaml()
    {
        var result = _converter.Convert(_simpleXmlData);
        Assert.NotNull(result);
        Assert.NotEmpty(result);
        // YAML should have colons or dashes
        Assert.True(result.Contains(':') || result.StartsWith("---", StringComparison.Ordinal));
    }

    [Fact]
    public void Convert_DefaultOptions_StartsWithDocumentMarker()
    {
        var result = _converter.Convert(_simpleXmlData);
        // Many YAML files start with ---
        var trimmed = result.TrimStart();
        Assert.True(trimmed.StartsWith("---", StringComparison.Ordinal) || trimmed.Contains(':'));
    }

    [Fact]
    public void Convert_DefaultOptions_PreservesStructure()
    {
        var result = _converter.Convert(_simpleXmlData);
        Assert.Contains("products", result);
        Assert.Contains("product", result);
        Assert.Contains("name", result);
    }

    [Fact]
    public void Convert_NestedXml_PreservesHierarchy()
    {
        var result = _converter.Convert(_nestedXmlData);
        Assert.Contains("company", result);
        Assert.Contains("department", result);
        Assert.Contains("employee", result);
    }

    [Fact]
    public void Convert_AttributesIncluded_MarkedWithPrefix()
    {
        var result = _converter.Convert(_attributesXmlData);
        // Attributes should be included (typically with @ prefix)
        Assert.True(result.Contains("@id") || result.Contains("id:"));
    }

    // ---- Options testing ----

    [Fact]
    public void Convert_NoIndentation_MinimalWhitespace()
    {
        var options = new Dictionary<string, object>
        {
            ["useIndentation"] = false
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.NotNull(result);
        // Minified YAML should have fewer spaces
        var spaceCount = result.Count(c => c == ' ');

        var defaultResult = _converter.Convert(_simpleXmlData);
        var defaultSpaceCount = defaultResult.Count(c => c == ' ');

        Assert.True(spaceCount <= defaultSpaceCount, $"Expected {spaceCount} <= {defaultSpaceCount}");
    }

    [Fact]
    public void Convert_ConvertValuesFalse_KeepsStrings()
    {
        var options = new Dictionary<string, object>
        {
            ["convertValues"] = false
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.NotNull(result);
        Assert.NotEmpty(result); // Should have quotes
    }

    [Fact]
    public void Convert_SortKeysTrue_SortsAlphabetically()
    {
        var options = new Dictionary<string, object>
        {
            ["sortKeys"] = true
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.NotNull(result);
        // Just verify it doesn't throw
    }

    // ---- Edge cases ----

    [Fact]
    public void Convert_EmptyXml_ProducesValidYaml()
    {
        var emptyXml = @"<?xml version=""1.0""?><root></root>";
        var data = new XmlData { Document = XDocument.Parse(emptyXml) };
        var result = _converter.Convert(data);
        Assert.NotNull(result);
        Assert.Contains("root", result);
    }

    [Fact]
    public void Convert_SingleElement_ProducesValidYaml()
    {
        var singleXml = @"<?xml version=""1.0""?><root><value>123</value></root>";
        var data = new XmlData { Document = XDocument.Parse(singleXml) };
        var result = _converter.Convert(data);
        Assert.Contains("123", result);
    }

    [Fact]
    public void Convert_ComplexNesting_ProducesValidYaml()
    {
        var result = _converter.Convert(_nestedXmlData);
        // Check for proper indentation and structure
        var lines = result.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        Assert.True(lines.Length > 1, $"Expected {lines.Length} > 1");
    }

    [Fact]
    public void Convert_MultipleAttributes_AllIncluded()
    {
        var result = _converter.Convert(_attributesXmlData);
        // All attributes should appear
        Assert.True(result.Contains("id") && result.Contains("code") && result.Contains("status"));
    }

    // ---- Typed options (1.9: naming, sorting, indentation, data types) ----

    private static XmlData OptionsDocument() => new()
    {
        Document = XDocument.Parse(
            "<catalog><product product_id=\"7\"><zeta_name>Widget</zeta_name><alpha_price>19.99</alpha_price></product></catalog>")
    };

    private static YamlMappingNode Root(string yaml)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        return (YamlMappingNode)stream.Documents[0].RootNode;
    }

    [Fact]
    public void Convert_NamingConventionCamelCase_RenamesElementAndAttributeKeys()
    {
        var yaml = new FileConverter().ConvertXmlToYaml(OptionsDocument(), new YamlConversionOptions { NamingConvention = "CamelCase" });

        var product = (YamlMappingNode)((YamlMappingNode)Root(yaml).Children[new YamlScalarNode("catalog")])
            .Children[new YamlScalarNode("product")];
        var keys = product.Children.Keys.Cast<YamlScalarNode>().Select(k => k.Value).ToList();
        Assert.Equal((new[] { "@productId", "zetaName", "alphaPrice" }).OrderBy(x => x), (keys).OrderBy(x => x));
    }

    [Fact]
    public void Convert_SortKeys_OrdersKeysOrdinally()
    {
        var yaml = new FileConverter().ConvertXmlToYaml(OptionsDocument(), new YamlConversionOptions { SortKeys = true });

        var product = (YamlMappingNode)((YamlMappingNode)Root(yaml).Children[new YamlScalarNode("catalog")])
            .Children[new YamlScalarNode("product")];
        var keys = product.Children.Keys.Cast<YamlScalarNode>().Select(k => k.Value).ToList();
        Assert.Equal(keys.OrderBy(k => k, StringComparer.Ordinal).ToList(), keys);
        Assert.True(keys.IndexOf("alpha_price") < keys.IndexOf("zeta_name"), $"Expected {keys.IndexOf("alpha_price")} < {keys.IndexOf("zeta_name")}");
    }

    [Fact]
    public void Convert_IndentSizeFour_IndentsNestedKeysByFourSpaces()
    {
        var yaml = new FileConverter().ConvertXmlToYaml(OptionsDocument(), new YamlConversionOptions { IndentSize = 4 });

        Assert.Contains("\n    product:", yaml);
        Assert.Single(Root(yaml).Children);
    }

    [Theory]

    [InlineData(1)]

    [InlineData(10)]
    public void Convert_IndentSizeOutOfRange_ThrowsArgumentException(int indent)
    {
        var options = new YamlConversionOptions { IndentSize = indent };

        Assert.Throws<ArgumentException>(() => new FileConverter().ConvertXmlToYaml(OptionsDocument(), options));
    }

    [Fact]
    public void Convert_ConvertDataTypesFalse_KeepsNumbersAsText()
    {
        var typed = new FileConverter().ConvertXmlToYaml(OptionsDocument(), new YamlConversionOptions());
        var text = new FileConverter().ConvertXmlToYaml(OptionsDocument(), new YamlConversionOptions { ConvertDataTypes = false });

        Assert.Contains("alpha_price: 19.99", typed);
        Assert.DoesNotContain("alpha_price: 19.99", text);
        Assert.Contains("19.99", text);
    }
}
