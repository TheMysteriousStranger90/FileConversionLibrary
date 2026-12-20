using System.Xml.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;

#pragma warning disable CS0618 // Headers/Rows are how in-memory callers feed tabular XML to Word

namespace FileConversionLibrary.Tests;

/// <summary>
/// Every .docx the library produces must be valid against the Office Open XML schema, so that Word opens it
/// without "repairing" it and strict consumers (LibreOffice, Google Docs, OpenXml-based tools) accept it.
/// </summary>
[TestFixture]
public class WordSchemaValidationTests
{
    private static readonly CsvData Csv = new()
    {
        Headers = ["Name", "Note", "Price"],
        Rows =
        [
            ["Widget", "a <b> & c", "19.99"],
            ["Gadget", "  leading and trailing  ", "5"],
            ["Gizmo", "multi\nline", ""]
        ]
    };

    private static XmlData Xml() => new()
    {
        Document = XDocument.Parse(
            "<products><!-- note --><product id=\"1\"><name>Widget</name><desc><![CDATA[<b>x</b>]]></desc></product>" +
            "<product id=\"2\"><name>Gadget</name><desc>y</desc></product></products>"),
        Headers = ["attr_id", "name", "desc"],
        Rows = [["1", "Widget", "<b>x</b>"], ["2", "Gadget", "y"]]
    };

    private static IEnumerable<TestCaseData> OptionCombinations()
    {
        yield return new TestCaseData(null).SetName("{m}(no options)");
        yield return new TestCaseData(new WordConversionOptions()).SetName("{m}(defaults)");
        yield return new TestCaseData(new WordConversionOptions
        {
            PageOrientation = "Landscape",
            IncludeRowNumbers = true,
            AlternateRowColors = true,
            IncludeTimestamp = true,
            IncludeStatistics = true,
            Title = "Report"
        }).SetName("{m}(landscape, numbers, colors, stats)");
        yield return new TestCaseData(new WordConversionOptions { AddBorders = false, AddHeaderRow = false })
            .SetName("{m}(no borders, no header)");
        yield return new TestCaseData(new WordConversionOptions { FormatAsHierarchy = true })
            .SetName("{m}(hierarchy)");
        yield return new TestCaseData(new WordConversionOptions { UseTable = false })
            .SetName("{m}(paragraphs)");
        yield return new TestCaseData(new WordConversionOptions
        {
            AutoFitTable = false,
            WrapText = false,
            CustomProperties = { ["includeCData"] = true, ["includeComments"] = true, ["headerStyle"] = "Dark" }
        }).SetName("{m}(fixed table, no wrap, cdata, comments)");
    }

    private static List<string> Validate(byte[] docx)
    {
        using var stream = new MemoryStream(docx);
        using var document = WordprocessingDocument.Open(stream, false);
        return new OpenXmlValidator(FileFormatVersions.Office2019)
            .Validate(document)
            .Select(e => $"{e.Path?.XPath}: {e.Description}")
            .ToList();
    }

    [TestCaseSource(nameof(OptionCombinations))]
    public void ConvertCsvToWord_AnyOptions_ProducesSchemaValidDocument(WordConversionOptions? options)
    {
        var docx = new FileConverter().ConvertCsvToWord(Csv, options);

        Assert.That(Validate(docx), Is.Empty);
    }

    [TestCaseSource(nameof(OptionCombinations))]
    public void ConvertXmlToWord_AnyOptions_ProducesSchemaValidDocument(WordConversionOptions? options)
    {
        var docx = new FileConverter().ConvertXmlToWord(Xml(), options);

        Assert.That(Validate(docx), Is.Empty);
    }

    [Test]
    public void ConvertXmlToWord_DocumentOnly_ProducesSchemaValidDocument()
    {
        var data = new XmlData { Document = XDocument.Parse("<root><a x=\"1\">text</a><b><c>deep</c></b></root>") };

        var docx = new FileConverter().ConvertXmlToWord(data, new WordConversionOptions());

        Assert.That(Validate(docx), Is.Empty);
    }
}
