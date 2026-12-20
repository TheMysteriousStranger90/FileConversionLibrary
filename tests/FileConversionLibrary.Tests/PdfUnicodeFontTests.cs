using System.Xml.Linq;
using FileConversionLibrary.Exceptions;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Tests;

/// <summary>
/// The standard PDF fonts cover Western European text only; <see cref="PdfConversionOptions.FontPath"/> embeds a
/// Unicode font so other scripts survive. PT Sans (SIL OFL 1.1) ships with the tests for this purpose.
/// </summary>
[TestFixture]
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

    [Test]
    public void ConvertCsvToPdf_FontPath_KeepsCyrillicTitleHeadersAndValues()
    {
        var options = WithFont();
        options.Title = "Звіт";

        var text = OutputInspector.PdfText(new FileConverter().ConvertCsvToPdf(CyrillicCsv, options));

        Assert.That(text, Does.Contain("Звіт").And.Contain("Ім'я").And.Contain("Олена").And.Contain("Київ"));
        Assert.That(text, Does.Contain("Bob").And.Contain("Lviv"));
    }

    [Test]
    public void ConvertCsvToPdf_FontPath_EmbedsTheFont()
    {
        var pdf = new FileConverter().ConvertCsvToPdf(CyrillicCsv, WithFont());

        Assert.That(OutputInspector.PdfFontNames(pdf), Has.Some.Contains("PTSans"));
    }

    [Test]
    public void ConvertXmlToPdf_TabularWithFontPath_KeepsCyrillic()
    {
        var text = OutputInspector.PdfText(new FileConverter().ConvertXmlToPdf(CyrillicXml(), WithFont()));

        Assert.That(text, Does.Contain("Олена").And.Contain("Львів"));
    }

    [Test]
    public void ConvertXmlToPdf_HierarchicalWithFontPath_KeepsCyrillicNamesAttributesAndText()
    {
        var options = WithFont();
        options.CustomProperties["hierarchicalView"] = true;

        var text = OutputInspector.PdfText(new FileConverter().ConvertXmlToPdf(CyrillicXml(), options));

        Assert.That(text, Does.Contain("людина").And.Contain("місто").And.Contain("Тарас"));
    }

    [Test]
    public async Task ConvertCsvToPdfAsync_FileWithFontPath_KeepsCyrillic()
    {
        var directory = Path.Combine(Path.GetTempPath(), "fcl-font-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var input = Path.Combine(directory, "in.csv");
            await File.WriteAllTextAsync(input, "Ім'я,Місто\nОлена,Київ\n");
            var output = Path.Combine(directory, "out.pdf");

            await new FileConverter().ConvertCsvToPdfAsync(input, output, WithFont());

            Assert.That(OutputInspector.PdfText(await File.ReadAllBytesAsync(output)), Does.Contain("Київ"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public void ConvertCsvToPdf_MissingFontFile_ThrowsArgumentException()
    {
        var options = new PdfConversionOptions { FontPath = Path.Combine(Path.GetTempPath(), "no-such-font.ttf") };

        var ex = Assert.Throws<ArgumentException>(() => new FileConverter().ConvertCsvToPdf(CyrillicCsv, options));

        Assert.That(ex!.Message, Does.Contain("no-such-font.ttf"));
    }

    [Test]
    public async Task ConvertCsvToPdfAsync_MissingFontFile_ThrowsFileConversionExceptionAndWritesNothing()
    {
        var directory = Path.Combine(Path.GetTempPath(), "fcl-font-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var input = Path.Combine(directory, "in.csv");
            await File.WriteAllTextAsync(input, "a,b\n1,2\n");
            var output = Path.Combine(directory, "out.pdf");
            var options = new PdfConversionOptions { FontPath = Path.Combine(directory, "missing.ttf") };

            var ex = Assert.ThrowsAsync<FileConversionException>(
                () => new FileConverter().ConvertCsvToPdfAsync(input, output, options));

            Assert.That(ex!.InnerException, Is.InstanceOf<ArgumentException>());
            Assert.That(File.Exists(output), Is.False);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public void ConvertCsvToPdf_NoFontPath_KeepsStandardHelvetica()
    {
        var pdf = new FileConverter().ConvertCsvToPdf(
            new CsvData { Headers = ["a"], Rows = [["1"]] }, new PdfConversionOptions());

        Assert.That(OutputInspector.PdfFontNames(pdf), Has.All.StartsWith("Helvetica"));
    }
}
