using System.Globalization;
using System.Text;
using System.Xml.Linq;
using FileConversionLibrary;
using FileConversionLibrary.Exceptions;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;
using Microsoft.Extensions.DependencyInjection;

namespace FileConversionLibraryConsoleExample;

/// <summary>
/// Demonstrates FileConversionLibrary: file, stream and in-memory conversions, options and the 1.9 additions.
/// Run with <c>--all</c> to execute every demo without prompts, and <c>--output &lt;folder&gt;</c> to choose where the
/// files go (default: ./sample-output). <c>--font &lt;path.ttf&gt;</c> sets the Unicode font for the PDF demo.
/// </summary>
internal static class Program
{
    private static FileConverter _converter = null!;
    private static string _outputPath = null!;
    private static string? _fontPath;

    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        _outputPath = Path.GetFullPath(ArgumentValue(args, "--output") ?? "sample-output");
        _fontPath = ArgumentValue(args, "--font") ?? FindSystemUnicodeFont();
        Directory.CreateDirectory(_outputPath);

        // The recommended setup since 1.9: register the converter once and inject it.
        using var services = new ServiceCollection().AddFileConverter().BuildServiceProvider();
        _converter = services.GetRequiredService<FileConverter>();

        Console.WriteLine("FileConversionLibrary 1.9 demo (.NET 10)");
        Console.WriteLine($"Output folder: {_outputPath}\n");

        try
        {
            if (args.Contains("--all"))
            {
                await RunAllAsync();
            }
            else
            {
                await RunInteractiveAsync();
            }

            Console.WriteLine("\nAll selected demos completed.");
            return 0;
        }
        catch (Exception ex) when (ex is FileConversionException or ArgumentException or IOException)
        {
            Console.Error.WriteLine($"\nError: {ex.Message}");
            if (ex.InnerException != null)
            {
                Console.Error.WriteLine($"Cause: {ex.InnerException.Message}");
            }

            return 1;
        }
    }

    private static async Task RunAllAsync()
    {
        await DemoFileConversionsAsync();
        await DemoStreamConversionsAsync();
        DemoInMemoryConversions();
        await DemoAdvancedOptionsAsync();
        await DemoNewIn19Async();
    }

    private static async Task RunInteractiveAsync()
    {
        while (true)
        {
            Console.WriteLine("\n1. File-to-file conversions");
            Console.WriteLine("2. Stream conversions");
            Console.WriteLine("3. In-memory conversions");
            Console.WriteLine("4. Advanced options");
            Console.WriteLine("5. New in 1.9 (cancellation, Unicode PDF, culture-safe values)");
            Console.WriteLine("6. Exit");
            Console.Write("Your choice: ");

            switch (Console.ReadLine()?.Trim())
            {
                case "1": await DemoFileConversionsAsync(); break;
                case "2": await DemoStreamConversionsAsync(); break;
                case "3": DemoInMemoryConversions(); break;
                case "4": await DemoAdvancedOptionsAsync(); break;
                case "5": await DemoNewIn19Async(); break;
                case "6" or null: return;
                default: Console.WriteLine("Unknown choice."); break;
            }
        }
    }

    private static string Out(string fileName) => Path.Combine(_outputPath, fileName);

    private static async Task DemoFileConversionsAsync()
    {
        Section("File-to-file conversions");
        var (csvPath, xmlPath) = await EnsureSampleFilesAsync();

        await LogAsync("CSV -> JSON", () => _converter.ConvertCsvToJsonAsync(csvPath, Out("csv.json")));
        await LogAsync("CSV -> PDF", () => _converter.ConvertCsvToPdfAsync(csvPath, Out("csv.pdf")));
        await LogAsync("CSV -> Word", () => _converter.ConvertCsvToWordAsync(csvPath, Out("csv.docx")));
        await LogAsync("CSV -> XML", () => _converter.ConvertCsvToXmlAsync(csvPath, Out("csv.xml")));
        await LogAsync("CSV -> YAML", () => _converter.ConvertCsvToYamlAsync(csvPath, Out("csv.yaml")));
        await LogAsync("XML -> CSV", () => _converter.ConvertXmlToCsvAsync(xmlPath, Out("xml.csv")));
        await LogAsync("XML -> JSON", () => _converter.ConvertXmlToJsonAsync(xmlPath, Out("xml.json")));
        await LogAsync("XML -> PDF", () => _converter.ConvertXmlToPdfAsync(xmlPath, Out("xml.pdf")));
        await LogAsync("XML -> Word", () => _converter.ConvertXmlToWordAsync(xmlPath, Out("xml.docx")));
        await LogAsync("XML -> YAML", () => _converter.ConvertXmlToYamlAsync(xmlPath, Out("xml.yaml")));
    }

    private static async Task DemoStreamConversionsAsync()
    {
        Section("Stream conversions");
        var (csvPath, _) = await EnsureSampleFilesAsync();

        await using (var input = File.OpenRead(csvPath))
        {
            var json = await _converter.ConvertStreamToStringAsync(input,
                new JsonConversionOptions { SourceFormat = "csv", TargetFormat = "json" });
            await File.WriteAllTextAsync(Out("stream.json"), json);
            Console.WriteLine("  ok  CSV stream -> JSON text");
        }

        await using (var input = File.OpenRead(csvPath))
        {
            var pdf = await _converter.ConvertStreamToBytesAsync(input,
                new PdfConversionOptions { SourceFormat = "csv", TargetFormat = "pdf", Title = "Stream Demo Report" });
            await File.WriteAllBytesAsync(Out("stream.pdf"), pdf);
            Console.WriteLine("  ok  CSV stream -> PDF bytes");
        }

        await using (var input = File.OpenRead(csvPath))
        {
            await using var output = await _converter.ConvertStreamAsync(input,
                new XmlConversionOptions { SourceFormat = "csv", TargetFormat = "xml" });
            await using var file = File.Create(Out("stream.xml"));
            await output.CopyToAsync(file);
            Console.WriteLine("  ok  CSV stream -> XML stream");
        }
    }

    private static void DemoInMemoryConversions()
    {
        Section("In-memory conversions");
        var csvData = new CsvData
        {
            Headers = ["ID", "Product", "Price", "Stock"],
            Rows =
            [
                ["1", "Laptop", "1299.99", "15"],
                ["2", "Mouse", "29.99", "150"],
                ["3", "Keyboard", "79.99", "85"]
            ]
        };

        File.WriteAllText(Out("memory.json"), _converter.ConvertCsvToJson(csvData));
        Console.WriteLine("  ok  CsvData -> JSON");
        File.WriteAllText(Out("memory.xml"), _converter.ConvertCsvToXml(csvData));
        Console.WriteLine("  ok  CsvData -> XML");

        var xmlData = new XmlData
        {
            Document = XDocument.Parse(
                "<Products><Product id=\"1\"><Name>Monitor</Name><Price>299.99</Price></Product>" +
                "<Product id=\"2\"><Name>Webcam</Name><Price>89.99</Price></Product></Products>")
        };
        File.WriteAllText(Out("memory-xml.json"), _converter.ConvertXmlToJson(xmlData));
        Console.WriteLine("  ok  XmlData -> JSON");
        File.WriteAllText(Out("memory-xml.csv"), _converter.ConvertXmlToCsv(xmlData));
        Console.WriteLine("  ok  XmlData -> CSV");
    }

    private static async Task DemoAdvancedOptionsAsync()
    {
        Section("Advanced options");
        var (csvPath, xmlPath) = await EnsureSampleFilesAsync();

        await LogAsync("PDF: landscape, row numbers, alternate rows", () => _converter.ConvertCsvToPdfAsync(
            csvPath, Out("advanced.pdf"),
            new PdfConversionOptions { Title = "Staff", LandscapeOrientation = true, IncludeRowNumbers = true, AlternateRowColors = true }));

        await LogAsync("Word: statistics and landscape page", () => _converter.ConvertCsvToWordAsync(
            csvPath, Out("advanced.docx"),
            new WordConversionOptions { Title = "Staff", PageOrientation = "Landscape", IncludeStatistics = true }));

        await LogAsync("XML: attributes, camelCase names, metadata", () => _converter.ConvertCsvToXmlAsync(
            csvPath, Out("advanced.xml"),
            new XmlConversionOptions { OutputFormat = "Attributes", NamingConvention = "CamelCase", IncludeMetadata = true }));

        await LogAsync("YAML: dictionary structure, snake_case keys", () => _converter.ConvertCsvToYamlAsync(
            csvPath, Out("advanced.yaml"),
            new YamlConversionOptions { Structure = "Dictionary", NamingConvention = "SnakeCase" }));

        await LogAsync("JSON: grouped by department", () => _converter.ConvertCsvToJsonAsync(
            csvPath, Out("advanced.json"),
            new JsonConversionOptions { GroupByColumn = true, GroupByColumnName = "Department" }));

        await LogAsync("XML -> YAML: sorted camelCase keys, indent 4", () => _converter.ConvertXmlToYamlAsync(
            xmlPath, Out("advanced-xml.yaml"),
            new YamlConversionOptions { NamingConvention = "CamelCase", SortKeys = true, IndentSize = 4 }));
    }

    private static async Task DemoNewIn19Async()
    {
        Section("New in 1.9");
        var (csvPath, _) = await EnsureSampleFilesAsync();

        // Cancellation: every async method has an overload with a CancellationToken.
        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30)))
        {
            await _converter.ConvertCsvToJsonAsync(csvPath, Out("cancellable.json"), null, timeout.Token);
            Console.WriteLine("  ok  CancellationToken overloads (and atomic output files)");
        }

        // Values are parsed culture-invariantly: "1.5" stays a number on any machine.
        var previousCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
        try
        {
            var json = _converter.ConvertCsvToJson(new CsvData { Headers = ["version", "zip"], Rows = [["1.5", "01234"]] });
            Console.WriteLine($"  ok  culture-safe values under ru-RU: {json.ReplaceLineEndings(" ")}");
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }

        // Unicode PDF: the standard PDF fonts have no Cyrillic, Greek or CJK glyphs; FontPath embeds one that has.
        if (_fontPath is null)
        {
            Console.WriteLine("  --  Unicode PDF skipped: pass --font <path.ttf> (no system font found)");
            return;
        }

        var cyrillic = new CsvData { Headers = ["Ім'я", "Місто"], Rows = [["Олена", "Київ"], ["Тарас", "Львів"]] };
        await File.WriteAllBytesAsync(Out("unicode.pdf"), _converter.ConvertCsvToPdf(cyrillic,
            new PdfConversionOptions { Title = "Звіт", FontPath = _fontPath }));
        Console.WriteLine($"  ok  Unicode PDF with {Path.GetFileName(_fontPath)}");
    }

    private static async Task<(string Csv, string Xml)> EnsureSampleFilesAsync()
    {
        var csvPath = Out("sample.csv");
        var xmlPath = Out("sample.xml");

        if (!File.Exists(csvPath))
        {
            await File.WriteAllTextAsync(csvPath, """
                ID,Name,Age,City,Department,Salary
                1,John Doe,28,New York,Engineering,75000
                2,Jane Smith,32,London,Marketing,82000.50
                3,Bob Johnson,45,Tokyo,Sales,95000
                4,Alice Brown,29,Berlin,Engineering,68000
                """);
        }

        if (!File.Exists(xmlPath))
        {
            await File.WriteAllTextAsync(xmlPath, """
                <?xml version="1.0" encoding="utf-8"?>
                <Employees>
                  <Employee id="1"><Name>John Doe</Name><Age>28</Age><City>New York</City></Employee>
                  <Employee id="2"><Name>Jane Smith</Name><Age>32</Age><City>London</City></Employee>
                </Employees>
                """);
        }

        return (csvPath, xmlPath);
    }

    private static async Task LogAsync(string description, Func<Task> conversion)
    {
        try
        {
            await conversion();
            Console.WriteLine($"  ok  {description}");
        }
        catch (FileConversionException ex)
        {
            Console.WriteLine($"  !!  {description}: {ex.InnerException?.Message ?? ex.Message}");
        }
    }

    private static void Section(string title) => Console.WriteLine($"\n== {title} ==");

    private static string? ArgumentValue(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static string? FindSystemUnicodeFont() =>
        new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf"),
            "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
            "/System/Library/Fonts/Supplemental/Arial.ttf"
        }.FirstOrDefault(File.Exists);
}
