using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using FileConversionLibrary.Converters;
using FileConversionLibrary.Models;
using iTextSharp.text.pdf;
using iTextSharp.text.pdf.parser;
using Newtonsoft.Json.Linq;

namespace FileConversionLibrary.Tests;

/// <summary>
/// Value type inference and output formatting must not depend on the machine's culture,
/// and numeric text must never be turned into a date.
/// </summary>
public abstract class ValueConversionTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 20, 7, 33, 0, TimeSpan.Zero);

    [Fact]
    public void UseCulture_EveryTest_RunsUnderTheClassCulture()
    {
        var expected = GetType().GetCustomAttributes(typeof(UseCultureAttribute), inherit: false)
            .Cast<UseCultureAttribute>().Single().CultureName;

        Assert.Equal(expected, CultureInfo.CurrentCulture.Name);
    }

    private static CsvData SingleColumn(string header, params string[] values) => new()
    {
        Headers = [header],
        Rows = values.Select(v => new[] { v }).ToList()
    };

    private static JToken CsvToJsonValue(string value, Dictionary<string, object>? options = null)
    {
        var json = new CsvToJsonConverter().Convert(SingleColumn("value", value), options);
        return JArray.Parse(json)[0]!["value"]!;
    }

    // ---- CSV -> JSON ----

    [Theory]

    [InlineData("3.14", 3.14)]

    [InlineData("1.5", 1.5)]

    [InlineData("12.03", 12.03)]

    [InlineData("-0.25", -0.25)]

    [InlineData("1e3", 1000d)]
    public void CsvToJson_DecimalText_IsNumberNotDate(string text, double expected)
    {
        var token = CsvToJsonValue(text);

        Assert.Equal(JTokenType.Float, token.Type);
        Assert.Equal(expected, token.Value<double>());
    }

    [Theory]

    [InlineData("42", 42L)]

    [InlineData("-7", -7L)]

    [InlineData("12345678901", 12345678901L)]
    public void CsvToJson_IntegerText_IsInteger(string text, long expected)
    {
        var token = CsvToJsonValue(text);

        Assert.Equal(JTokenType.Integer, token.Type);
        Assert.Equal(expected, token.Value<long>());
    }

    [Theory]

    [InlineData("1,5")]

    [InlineData("10/12")]

    [InlineData("1 000")]

    [InlineData("00123")]

    [InlineData("12345678901234567890123")]

    [InlineData("NaN")]
    public void CsvToJson_AmbiguousOrIdentifierText_StaysString(string text)
    {
        var token = CsvToJsonValue(text);

        Assert.Equal(JTokenType.String, token.Type);
        Assert.Equal(text, token.Value<string>());
    }

    [Fact]
    public void CsvToJson_IsoDate_IsDate()
    {
        var token = CsvToJsonValue("2024-01-15");

        Assert.Equal(JTokenType.Date, token.Type);
        Assert.Equal(new DateTime(2024, 1, 15), token.Value<DateTime>());
    }

    [Fact]
    public void CsvToJson_UtcTimestamp_KeepsUtc()
    {
        var token = CsvToJsonValue("2024-01-15T10:30:00Z");

        Assert.Equal(DateTimeKind.Utc, token.Value<DateTime>().Kind);
        Assert.Equal(10, token.Value<DateTime>().Hour);
    }

    [Fact]
    public void CsvToJson_ExplicitDateFormat_ParsesExactFormat()
    {
        var token = CsvToJsonValue("15.01.2024", new Dictionary<string, object> { ["dateFormat"] = "dd.MM.yyyy" });

        Assert.Equal(JTokenType.Date, token.Type);
        Assert.Equal(new DateTime(2024, 1, 15), token.Value<DateTime>());
    }

    [Fact]
    public void CsvToJson_ConvertValuesDisabled_KeepsText()
    {
        var token = CsvToJsonValue("3.14", new Dictionary<string, object> { ["convertValues"] = false });

        Assert.Equal(JTokenType.String, token.Type);
    }

    // ---- CSV -> XML ----

    [Fact]
    public void CsvToXml_ConvertDataTypes_WritesInvariantNumbersAndIsoDates()
    {
        var data = new CsvData
        {
            Headers = ["price", "date", "count"],
            Rows = [["3.14", "2024-01-15", "42"]]
        };

        var xml = new CsvToXmlConverter().Convert(data,
            new Dictionary<string, object> { ["convertDataTypes"] = true });

        var values = XDocument.Parse(xml).Descendants().Where(e => !e.HasElements).ToDictionary(
            e => e.Name.LocalName, e => e.Value);
        Assert.Equal("3.14", values["price"]);
        Assert.Equal("2024-01-15T00:00:00", values["date"]);
        Assert.Equal("42", values["count"]);
    }

    // ---- CSV -> YAML ----

    [Fact]
    public void CsvToYaml_Numbers_UseInvariantDecimalSeparator()
    {
        var yaml = new CsvToYamlConverter().Convert(SingleColumn("price", "3.14", "19.99"));

        Assert.Matches(@"price: 3\.14\b", yaml);
        Assert.Matches(@"price: 19\.99\b", yaml);
        Assert.DoesNotContain("3,14", yaml);
    }

    [Fact]
    public void CsvToYaml_DecimalText_IsNotWrittenAsDate()
    {
        var yaml = new CsvToYamlConverter().Convert(SingleColumn("version", "1.5"));

        Assert.Matches(@"version: 1\.5\b", yaml);
        Assert.DoesNotMatch(@"version: \d{4}-", yaml);
    }

    [Fact]
    public void CsvToYaml_LeadingZeroCode_IsQuotedToStayText()
    {
        var yaml = new CsvToYamlConverter().Convert(SingleColumn("zip", "01234"));

        Assert.Contains("zip: \"01234\"", yaml);
    }

    [Fact]
    public void CsvToYaml_IsoDate_WithoutFakeUtcSuffix()
    {
        var yaml = new CsvToYamlConverter().Convert(SingleColumn("date", "2024-01-15"));

        Assert.Contains("date: 2024-01-15T00:00:00", yaml);
        Assert.DoesNotContain("2024-01-15T00:00:00Z", yaml);
    }

    // ---- XML -> JSON / YAML ----

    [Fact]
    public void XmlToJson_DecimalElement_IsNumber()
    {
        var data = new XmlData { Document = XDocument.Parse("<root><price>3.14</price><code>007</code></root>") };

        var json = JObject.Parse(new XmlToJsonConverter().Convert(data));

        Assert.Equal(JTokenType.Float, json["root"]!["price"]!.Type);
        Assert.Equal(3.14, json["root"]!["price"]!.Value<double>());
        Assert.Equal("007", json["root"]!["code"]!.Value<string>());
    }

    [Fact]
    public void XmlToYaml_DecimalElement_UsesInvariantDecimalSeparator()
    {
        var data = new XmlData { Document = XDocument.Parse("<root><price>3.14</price></root>") };

        var yaml = new XmlToYamlConverter().Convert(data);

        Assert.Contains("3.14", yaml);
        Assert.DoesNotContain("3,14", yaml);
    }

    // ---- "Generated" stamps are UTC and culture-invariant ----

    [Fact]
    public void CsvToPdf_Timestamp_IsUtcAndInvariant()
    {
        var converter = new CsvToPdfConverter(new FixedTimeProvider(FixedNow));

        var pdf = converter.Convert(SingleColumn("a", "1"));

        var reader = new PdfReader(pdf);
        var text = PdfTextExtractor.GetTextFromPage(reader, 1);
        reader.Close();
        Assert.Contains("Generated on: 2026-12-20 07:33:00 UTC", text);
    }

    [Fact]
    public void CsvToWord_Timestamp_IsUtcAndInvariant()
    {
        var converter = new CsvToWordConverter(new FixedTimeProvider(FixedNow));

        var docx = converter.Convert(SingleColumn("a", "1"));

        using var stream = new MemoryStream(docx);
        using var document = WordprocessingDocument.Open(stream, false);
        Assert.Contains("Generated on: 2026-12-20 07:33:00 UTC", document.MainDocumentPart!.Document!.Body!.InnerText);
    }
}

[UseCulture("ru-RU")]
public sealed class ValueConversionTestsRuRu : ValueConversionTests;

[UseCulture("en-US")]
public sealed class ValueConversionTestsEnUs : ValueConversionTests;

[UseCulture("de-DE")]
public sealed class ValueConversionTestsDeDe : ValueConversionTests;
