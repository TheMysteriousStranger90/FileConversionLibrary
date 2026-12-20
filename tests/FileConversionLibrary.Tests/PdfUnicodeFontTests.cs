using System.Xml.Linq;
using FileConversionLibrary.Exceptions;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Tests;

/// <summary>
/// The standard PDF fonts cover Western European text only; <see cref="PdfConversionOptions.FontPath"/> embeds a
/// Unicode font so other scripts survive. PT Sans (SIL OFL 1.1) ships with the tests for this purpose.
/// </summary>
public class PdfUnicodeFontTests
{
    private static readonly string FontPath =
        Path.Combine(AppContext.BaseDirectory, "TestAssets", "Fonts", "PT_Sans-Web-Regular.ttf");

    private static readonly CsvData CyrillicCsv = new()
    {
        Headers = ["Ім'я", "Місто"],
        Rows = [["Олена", "Київ"], ["Bob", "Lviv"]]
    };

#pragma warning disable CS0618 // Headers/Rows are how in-memory callers feed tabular XML to PDF
    private static XmlData CyrillicXml() => new()
    {
        Document = XDocument.Parse("<люди><людина місто=\"Київ\"><імя>Олена</імя></людина><людина місто=\"Львів\"><імя>Тарас</імя></людина></люди>"),
        Headers = ["імя", "attr_місто"],
        Rows = [["Олена", "Київ"], ["Тарас", "Львів"]]
    };
#pragma warning restore CS0618

    private static PdfConversionOptions WithFont() => new() { FontPath = FontPath, IncludeTimestamp = false };

    [Fact]
    public void ConvertCsvToPdf_FontPath_KeepsCyrillicTitleHeadersAndValues()
    {
        var options = WithFont();
        options.Title = "Звіт";

        var text = OutputInspector.PdfText(new FileConverter().ConvertCsvToPdf(CyrillicCsv, options));

        Assert.Contains("Звіт", text);
        Assert.Contains("Ім'я", text);
        Assert.Contains("Олена", text);
        Assert.Contains("Київ", text);
        Assert.Contains("Bob", text);
        Assert.Contains("Lviv", text);
    }

    [Fact]
    public void ConvertCsvToPdf_FontPath_EmbedsTheFont()
    {
        var pdf = new FileConverter().ConvertCsvToPdf(CyrillicCsv, WithFont());

        Assert.Contains(OutputInspector.PdfFontNames(pdf), x => x.Contains("PTSans", StringComparison.Ordinal));
    }

    [Fact]
    public void ConvertXmlToPdf_TabularWithFontPath_KeepsCyrillic()
    {
        var text = OutputInspector.PdfText(new FileConverter().ConvertXmlToPdf(CyrillicXml(), WithFont()));

        Assert.Contains("Олена", text);
        Assert.Contains("Львів", text);
    }

    [Fact]
    public void ConvertXmlToPdf_HierarchicalWithFontPath_KeepsCyrillicNamesAttributesAndText()
    {
        var options = WithFont();
        options.CustomProperties["hierarchicalView"] = true;

        var text = OutputInspector.PdfText(new FileConverter().ConvertXmlToPdf(CyrillicXml(), options));

        Assert.Contains("людина", text);
        Assert.Contains("місто", text);
        Assert.Contains("Тарас", text);
    }

    [Fact]
    public async Task ConvertCsvToPdfAsync_FileWithFontPath_KeepsCyrillic()
    {
        var directory = Path.Combine(Path.GetTempPath(), "fcl-font-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var input = Path.Combine(directory, "in.csv");
            await File.WriteAllTextAsync(input, "Ім'я,Місто\nОлена,Київ\n", TestContext.Current.CancellationToken);
            var output = Path.Combine(directory, "out.pdf");

            await new FileConverter().ConvertCsvToPdfAsync(input, output, WithFont(), TestContext.Current.CancellationToken);

            Assert.Contains("Київ", OutputInspector.PdfText(await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken)));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ConvertCsvToPdf_MissingFontFile_ThrowsArgumentException()
    {
        var options = new PdfConversionOptions { FontPath = Path.Combine(Path.GetTempPath(), "no-such-font.ttf") };

        var ex = Assert.Throws<ArgumentException>(() => new FileConverter().ConvertCsvToPdf(CyrillicCsv, options));

        Assert.Contains("no-such-font.ttf", ex!.Message);
    }

    [Fact]
    public async Task ConvertCsvToPdfAsync_MissingFontFile_ThrowsFileConversionExceptionAndWritesNothing()
    {
        var directory = Path.Combine(Path.GetTempPath(), "fcl-font-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var input = Path.Combine(directory, "in.csv");
            await File.WriteAllTextAsync(input, "a,b\n1,2\n", TestContext.Current.CancellationToken);
            var output = Path.Combine(directory, "out.pdf");
            var options = new PdfConversionOptions { FontPath = Path.Combine(directory, "missing.ttf") };

            var ex = await Assert.ThrowsAsync<FileConversionException>(
                () => new FileConverter().ConvertCsvToPdfAsync(input, output, options, TestContext.Current.CancellationToken));

            Assert.IsAssignableFrom<ArgumentException>(ex!.InnerException);
            Assert.False(File.Exists(output));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ConvertCsvToPdf_NoFontPath_KeepsStandardHelvetica()
    {
        var pdf = new FileConverter().ConvertCsvToPdf(
            new CsvData { Headers = ["a"], Rows = [["1"]] }, new PdfConversionOptions());

        Assert.All(OutputInspector.PdfFontNames(pdf), x => Assert.StartsWith("Helvetica", x));
    }
}
