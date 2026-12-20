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
[TestFixture("ru-RU")]
[TestFixture("en-US")]
[TestFixture("de-DE")]
public class ValueConversionTests(string cultureName)
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 20, 7, 33, 0, TimeSpan.Zero);

    private CultureInfo _originalCulture = null!;

    [SetUp]
    public void SetUp()
    {
        _originalCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(cultureName);
    }

    [TearDown]
    public void TearDown()
    {
        CultureInfo.CurrentCulture = _originalCulture;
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

    [TestCase("3.14", 3.14)]
    [TestCase("1.5", 1.5)]
    [TestCase("12.03", 12.03)]
    [TestCase("-0.25", -0.25)]
    [TestCase("1e3", 1000d)]
    public void CsvToJson_DecimalText_IsNumberNotDate(string text, double expected)
    {
        var token = CsvToJsonValue(text);

        Assert.That(token.Type, Is.EqualTo(JTokenType.Float));
        Assert.That(token.Value<double>(), Is.EqualTo(expected));
    }

    [TestCase("42", 42L)]
    [TestCase("-7", -7L)]
    [TestCase("12345678901", 12345678901L)]
    public void CsvToJson_IntegerText_IsInteger(string text, long expected)
    {
        var token = CsvToJsonValue(text);

        Assert.That(token.Type, Is.EqualTo(JTokenType.Integer));
        Assert.That(token.Value<long>(), Is.EqualTo(expected));
    }

    [TestCase("1,5")]
    [TestCase("10/12")]
    [TestCase("1 000")]
    [TestCase("00123")]
    [TestCase("12345678901234567890123")]
    [TestCase("NaN")]
    public void CsvToJson_AmbiguousOrIdentifierText_StaysString(string text)
    {
        var token = CsvToJsonValue(text);

        Assert.That(token.Type, Is.EqualTo(JTokenType.String));
        Assert.That(token.Value<string>(), Is.EqualTo(text));
    }

    [Test]
    public void CsvToJson_IsoDate_IsDate()
    {
        var token = CsvToJsonValue("2024-01-15");

        Assert.That(token.Type, Is.EqualTo(JTokenType.Date));
        Assert.That(token.Value<DateTime>(), Is.EqualTo(new DateTime(2024, 1, 15)));
    }

    [Test]
    public void CsvToJson_UtcTimestamp_KeepsUtc()
    {
        var token = CsvToJsonValue("2024-01-15T10:30:00Z");

        Assert.That(token.Value<DateTime>().Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(token.Value<DateTime>().Hour, Is.EqualTo(10));
    }

    [Test]
    public void CsvToJson_ExplicitDateFormat_ParsesExactFormat()
    {
        var token = CsvToJsonValue("15.01.2024", new Dictionary<string, object> { ["dateFormat"] = "dd.MM.yyyy" });

        Assert.That(token.Type, Is.EqualTo(JTokenType.Date));
        Assert.That(token.Value<DateTime>(), Is.EqualTo(new DateTime(2024, 1, 15)));
    }

    [Test]
    public void CsvToJson_ConvertValuesDisabled_KeepsText()
    {
        var token = CsvToJsonValue("3.14", new Dictionary<string, object> { ["convertValues"] = false });

        Assert.That(token.Type, Is.EqualTo(JTokenType.String));
    }

    // ---- CSV -> XML ----

    [Test]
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
        Assert.That(values["price"], Is.EqualTo("3.14"));
        Assert.That(values["date"], Is.EqualTo("2024-01-15T00:00:00"));
        Assert.That(values["count"], Is.EqualTo("42"));
    }

    // ---- CSV -> YAML ----

    [Test]
    public void CsvToYaml_Numbers_UseInvariantDecimalSeparator()
    {
        var yaml = new CsvToYamlConverter().Convert(SingleColumn("price", "3.14", "19.99"));

        Assert.That(yaml, Does.Match(@"price: 3\.14\b"));
        Assert.That(yaml, Does.Match(@"price: 19\.99\b"));
        Assert.That(yaml, Does.Not.Contain("3,14"));
    }

    [Test]
    public void CsvToYaml_DecimalText_IsNotWrittenAsDate()
    {
        var yaml = new CsvToYamlConverter().Convert(SingleColumn("version", "1.5"));

        Assert.That(yaml, Does.Match(@"version: 1\.5\b"));
        Assert.That(Regex.IsMatch(yaml, @"version: \d{4}-"), Is.False);
    }

    [Test]
    public void CsvToYaml_LeadingZeroCode_IsQuotedToStayText()
    {
        var yaml = new CsvToYamlConverter().Convert(SingleColumn("zip", "01234"));

        Assert.That(yaml, Does.Contain("zip: \"01234\""));
    }

    [Test]
    public void CsvToYaml_IsoDate_WithoutFakeUtcSuffix()
    {
        var yaml = new CsvToYamlConverter().Convert(SingleColumn("date", "2024-01-15"));

        Assert.That(yaml, Does.Contain("date: 2024-01-15T00:00:00"));
        Assert.That(yaml, Does.Not.Contain("2024-01-15T00:00:00Z"));
    }

    // ---- XML -> JSON / YAML ----

    [Test]
    public void XmlToJson_DecimalElement_IsNumber()
    {
        var data = new XmlData { Document = XDocument.Parse("<root><price>3.14</price><code>007</code></root>") };

        var json = JObject.Parse(new XmlToJsonConverter().Convert(data));

        Assert.That(json["root"]!["price"]!.Type, Is.EqualTo(JTokenType.Float));
        Assert.That(json["root"]!["price"]!.Value<double>(), Is.EqualTo(3.14));
        Assert.That(json["root"]!["code"]!.Value<string>(), Is.EqualTo("007"));
    }

    [Test]
    public void XmlToYaml_DecimalElement_UsesInvariantDecimalSeparator()
    {
        var data = new XmlData { Document = XDocument.Parse("<root><price>3.14</price></root>") };

        var yaml = new XmlToYamlConverter().Convert(data);

        Assert.That(yaml, Does.Contain("3.14"));
        Assert.That(yaml, Does.Not.Contain("3,14"));
    }

    // ---- "Generated" stamps are UTC and culture-invariant ----

    [Test]
    public void CsvToPdf_Timestamp_IsUtcAndInvariant()
    {
        var converter = new CsvToPdfConverter(new FixedTimeProvider(FixedNow));

        var pdf = converter.Convert(SingleColumn("a", "1"));

        var reader = new PdfReader(pdf);
        var text = PdfTextExtractor.GetTextFromPage(reader, 1);
        reader.Close();
        Assert.That(text, Does.Contain("Generated on: 2026-12-20 07:33:00 UTC"));
    }

    [Test]
    public void CsvToWord_Timestamp_IsUtcAndInvariant()
    {
        var converter = new CsvToWordConverter(new FixedTimeProvider(FixedNow));

        var docx = converter.Convert(SingleColumn("a", "1"));

        using var stream = new MemoryStream(docx);
        using var document = WordprocessingDocument.Open(stream, false);
        Assert.That(document.MainDocumentPart!.Document!.Body!.InnerText,
            Does.Contain("Generated on: 2026-12-20 07:33:00 UTC"));
    }
}
