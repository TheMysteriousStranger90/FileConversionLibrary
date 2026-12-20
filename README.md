# File Conversion Library

[![CI](https://github.com/TheMysteriousStranger90/FileConversionLibrary/actions/workflows/ci.yml/badge.svg)](https://github.com/TheMysteriousStranger90/FileConversionLibrary/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/FileConversionLibrary.svg)](https://www.nuget.org/packages/FileConversionLibrary/)

![File Conversion Library Showcase](https://raw.githubusercontent.com/TheMysteriousStranger90/FileConversionLibrary/master/Screenshots/Screen1.png)

A .NET library that converts **CSV** and **XML** to **JSON, PDF, Word (.docx), XML, YAML and CSV** — from files,
streams or in-memory data, with typed options for every format.

## What's new in 1.9

- **.NET 10** (`net10.0`). Projects on .NET 8/9 keep using 1.8.x.
- **`CancellationToken`** overloads for every async method; output files are written atomically.
- **Dependency injection**: `services.AddFileConverter()`.
- **Unicode PDF**: `PdfConversionOptions.FontPath` embeds a TrueType/OpenType font, so Cyrillic, Greek, CJK, … text
  is kept.
- **Correct data**: values are parsed culture-invariantly — `"1.5"` is a number on every machine, never a date;
  `"007"` and long IDs stay text.
- **Every typed option works** for every conversion it applies to; unknown values throw `ArgumentException`.
- **Security**: XML with a DTD is rejected (XXE and entity-expansion protection).
- **Streams**: forward-only streams (HTTP request bodies) work; nothing is written to temporary files.
- **No console output** from the library; failures surface as exceptions (and, if you want, an `IExceptionHandler`).
- Valid `.docx` (Office Open XML schema), XML docs / IntelliSense, symbol package and Source Link.

See [Upgrading from 1.8](#upgrading-from-18) for behaviour changes.

## Installation

```bash
dotnet add package FileConversionLibrary
```

Requires .NET 10.

## Quick start

```csharp
// With dependency injection (ASP.NET Core, worker services, ...)
builder.Services.AddFileConverter();

public class ReportService(FileConverter converter)
{
    public Task ExportAsync(CancellationToken ct) =>
        converter.ConvertCsvToPdfAsync("sales.csv", "sales.pdf",
            new PdfConversionOptions { Title = "Sales" }, ct);
}

// Without dependency injection
var converter = new FileConverter();
await converter.ConvertXmlToJsonAsync("input.xml", "output.json");
```

`FileConverter` is stateless and thread-safe: register it once (singleton) or keep one instance.

## File conversions

```csharp
var converter = new FileConverter();

await converter.ConvertCsvToJsonAsync("input.csv", "output.json",
    new JsonConversionOptions { CreateNestedObjects = true }, cancellationToken);

await converter.ConvertCsvToWordAsync("input.csv", "report.docx",
    new WordConversionOptions { Title = "Report", PageOrientation = "Landscape", IncludeStatistics = true });

await converter.ConvertXmlToCsvAsync("input.xml", "output.csv",
    new CsvConversionOptions { Delimiter = ';' });
```

- Missing output folders are created. The output file is replaced only when the conversion succeeds.
- The CSV delimiter (`,` `;` tab `|`) is detected from the first lines; UTF-8 with or without BOM is read.
- The XML encoding comes from the BOM or the XML declaration.
- Any failure throws `FileConversionException` with the original error as `InnerException`;
  cancellation throws `OperationCanceledException`.

## Stream conversions

Pick source and target with `SourceFormat` / `TargetFormat` (`csv`, `xml` → `json`, `xml`, `yaml`, `csv`, `pdf`,
`word`):

```csharp
[HttpPost("convert")]
public async Task<IActionResult> Convert(IFormFile file, CancellationToken ct)
{
    await using var input = file.OpenReadStream();

    var pdf = await converter.ConvertStreamToBytesAsync(input,
        new PdfConversionOptions { SourceFormat = "csv", TargetFormat = "pdf", Title = "Uploaded report" }, ct);

    return File(pdf, "application/pdf", "report.pdf");
}
```

`ConvertStreamAsync` returns a stream, `ConvertStreamToBytesAsync` bytes, `ConvertStreamToStringAsync` text (JSON,
XML, YAML, CSV). The input is read once — from the start if it can seek, from its current position otherwise —
and left open.

## In-memory conversions

```csharp
var csv = new CsvData
{
    Headers = ["Name", "Age", "City"],
    Rows = [["John Doe", "25", "New York"], ["Jane Smith", "30", "London"]]
};
byte[] docx = converter.ConvertCsvToWord(csv, new WordConversionOptions { AlternateRowColors = true });

var xml = new XmlData { Document = XDocument.Parse("<products><product><name>Laptop</name></product></products>") };
string json = converter.ConvertXmlToJson(xml);
```

For XML to PDF/Word tables, also fill `XmlData.Headers` and `XmlData.Rows` (the file reader does this for you);
otherwise the document tree is rendered.

## Unicode text in PDF

The standard PDF fonts only cover Western European characters. Point `FontPath` to a font that has the scripts you
need; it is embedded (subset) in the PDF:

```csharp
var pdf = converter.ConvertCsvToPdf(data, new PdfConversionOptions
{
    Title = "Звіт",
    FontPath = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf" // or C:\Windows\Fonts\arial.ttf, a bundled .ttf, ...
});
```

## Options

Every options class documents its defaults in IntelliSense. Enum-like options take strings, case-insensitive.

| Options class | Main settings | Applies to |
|---|---|---|
| `JsonConversionOptions` | `ConvertValues`, `UseIndentation`, `GroupByColumn`/`GroupByColumnName`, `CreateNestedObjects`/`NestedSeparator`, `ConvertArrays`/`ArrayDelimiter`, `PreserveEmptyValues`, `DateFormat`, `IncludeRowNumbers` | CSV → JSON (all); XML → JSON (`ConvertValues`, `UseIndentation`) |
| `PdfConversionOptions` | `Title`, `FontSize`, `FontFamily`, `FontPath`, `LandscapeOrientation`, `AddBorders`, `AlternateRowColors`, `IncludeRowNumbers`, `IncludeTimestamp` | CSV → PDF, XML → PDF |
| `WordConversionOptions` | `Title`, `FontFamily`, `FontSize`, `PageOrientation`, `UseTable`, `AddHeaderRow`, `FormatAsHierarchy`, `AlternateRowColors`, `IncludeRowNumbers`, `AddBorders`, `IncludeTimestamp`; CSV only: `AutoFitTable`, `WrapText`, `IncludeStatistics` | CSV → Word, XML → Word |
| `XmlConversionOptions` | `OutputFormat` (`Elements`, `Attributes`, `Mixed`, `Hierarchical`), `NamingConvention`, `UseCData`, `IncludeRowNumbers`, `IncludeTimestamp`, `IncludeMetadata`, `AddComments` | CSV → XML |
| `YamlConversionOptions` | `Structure` (`Array`, `Dictionary`, `Hierarchical`, `Grouped`; CSV only), `NamingConvention`, `ConvertDataTypes`, `IndentSize`, `SortKeys`, `IncludeMetadata` (CSV only), `IncludeComments` (XML only) | CSV → YAML, XML → YAML |
| `CsvConversionOptions` | `Delimiter`, `QuoteValues` | XML → CSV |

Converter-specific settings without a typed property go into `CustomProperties` (for example
`["rootElementName"] = "products"` for CSV → XML, `["groupByColumn"] = "City"` for the YAML `Grouped` structure).

## Value conversion rules

With `ConvertValues` / `ConvertDataTypes` on, text cells become typed values by the same culture-invariant rules
everywhere:

| Text | Result |
|---|---|
| `42`, `-7`, `12345678901` | integer |
| `3.14`, `1.5`, `1e3` | number (`.` is the only decimal separator) |
| `true`, `False` | boolean |
| `2024-01-15`, `2024-01-15T10:30:00Z`, `01/15/2024` | date (needs a four-digit year; UTC stays UTC) |
| `1,5`, `10/12`, `007`, 20+ digit IDs, `NaN` | text, unchanged |

`DateFormat` (JSON) adds an exact date format, for example `"dd.MM.yyyy"`. "Generated" timestamps are UTC.

## Errors and logging

- Invalid arguments (empty `CsvData`, unknown option values, missing `FontPath` file) → `ArgumentException`.
- File conversions wrap failures in `FileConversionException` (cause in `InnerException`).
- Stream and in-memory conversions throw the original exception.
- To log failures, implement `IExceptionHandler` and register it next to the converter
  (`services.AddSingleton<IExceptionHandler, MyHandler>()`) or pass it to the `FileConverter` constructor.
  It is called once per failure; cancellation is not reported.

XML input is treated as untrusted: documents with a DTD (`<!DOCTYPE …>`) are rejected, and external entities are never
resolved. Malformed XML without a DTD is recovered on a best-effort basis.

## Upgrading from 1.8

- **Target framework**: `net10.0` only.
- **No console output**: `new FileConverter()` no longer writes errors to the console. Pass a
  `ConsoleExceptionHandler` to the constructor to get the old behaviour.
- **Values**: numeric text is no longer turned into dates (`"1.5"` used to become 1 May on some cultures); integers
  larger than `int` are written as integers (not `12345678901.0`); codes with leading zeros stay text; YAML/XML output
  uses `.` as the decimal separator on every culture.
- **Timestamps** are UTC ("Generated on: … UTC", ISO 8601 with `Z`).
- **Options that were silently ignored now work**, for example `Title` for XML → PDF. Blocks that 1.8 never wrote
  (YAML `IncludeMetadata`, Word `IncludeStatistics`, CSV → XML metadata/comments) default to `false` and appear only
  when set to `true`.
- **XML with a DTD** is rejected.
- **`FileConverter.GetInstance()`** is obsolete — use `AddFileConverter()` or `new FileConverter()`. It will be removed
  in 2.0, together with public access to the individual converter, reader and writer classes.

## Third-party licences

The package depends on CsvHelper, DocumentFormat.OpenXml, Newtonsoft.Json, YamlDotNet,
Microsoft.Extensions.DependencyInjection.Abstractions and **iTextSharp 5.5 (AGPL-3.0)** for PDF output. Review the
iTextSharp licence before using the PDF conversions in closed-source software.

## Contributing

Contributions are welcome! Please open an issue or a pull request against `develop`.

## Author

Bohdan Harabadzhyu (Bogdan Garabagiu)

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.
