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

    // Keyed by a readable name so every combination is its own, separately reported test case.
    private static readonly Dictionary<string, Func<WordConversionOptions?>> OptionCombinations = new()
    {
        ["no options"] = () => null,
        ["defaults"] = () => new WordConversionOptions(),
        ["landscape, numbers, colors, stats"] = () => new WordConversionOptions
        {
            PageOrientation = "Landscape",
            IncludeRowNumbers = true,
            AlternateRowColors = true,
            IncludeTimestamp = true,
            IncludeStatistics = true,
            Title = "Report"
        },
        ["no borders, no header"] = () => new WordConversionOptions { AddBorders = false, AddHeaderRow = false },
        ["hierarchy"] = () => new WordConversionOptions { FormatAsHierarchy = true },
        ["paragraphs"] = () => new WordConversionOptions { UseTable = false },
        ["fixed table, no wrap, cdata, comments"] = () => new WordConversionOptions
        {
            AutoFitTable = false,
            WrapText = false,
            CustomProperties = { ["includeCData"] = true, ["includeComments"] = true, ["headerStyle"] = "Dark" }
        }
    };

    public static TheoryData<string> Combinations => new(OptionCombinations.Keys);

    private static List<string> Validate(byte[] docx)
    {
        using var stream = new MemoryStream(docx);
        using var document = WordprocessingDocument.Open(stream, false);
        return new OpenXmlValidator(FileFormatVersions.Office2019)
            .Validate(document)
            .Select(e => $"{e.Path?.XPath}: {e.Description}")
            .ToList();
    }

    [Theory]
    [MemberData(nameof(Combinations))]
    public void ConvertCsvToWord_AnyOptions_ProducesSchemaValidDocument(string combination)
    {
        var docx = new FileConverter().ConvertCsvToWord(Csv, OptionCombinations[combination]());

        Assert.Empty(Validate(docx));
    }

    [Theory]
    [MemberData(nameof(Combinations))]
    public void ConvertXmlToWord_AnyOptions_ProducesSchemaValidDocument(string combination)
    {
        var docx = new FileConverter().ConvertXmlToWord(Xml(), OptionCombinations[combination]());

        Assert.Empty(Validate(docx));
    }

    [Fact]
    public void ConvertXmlToWord_DocumentOnly_ProducesSchemaValidDocument()
    {
        var data = new XmlData { Document = XDocument.Parse("<root><a x=\"1\">text</a><b><c>deep</c></b></root>") };

        var docx = new FileConverter().ConvertXmlToWord(data, new WordConversionOptions());

        Assert.Empty(Validate(docx));
    }
}
