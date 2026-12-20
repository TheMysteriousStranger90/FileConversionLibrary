using System.Globalization;
using System.Text;
using CsvHelper.Configuration;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Readers;

/// <summary>
/// Reads a CSV file into <see cref="Models.CsvData"/>; the delimiter (",", ";", tab or "|") is detected from the first lines. Most callers should use <see cref="FileConverter"/>; this class is planned to become internal in 2.0.
/// </summary>
public class CsvFileReader : IFileReader<CsvData>, ICancellableFileReader<CsvData>
{
    private const int DelimiterSampleLines = 5;

    private static readonly char[] CandidateDelimiters = [',', ';', '\t', '|'];

    private readonly IExceptionHandler? _exceptionHandler;

    /// <summary>Creates the reader.</summary>
    /// <param name="exceptionHandler">Notified when reading fails, or <see langword="null"/>.</param>
    public CsvFileReader(IExceptionHandler? exceptionHandler = null)
    {
        _exceptionHandler = exceptionHandler;
    }

    /// <inheritdoc/>
    public Task<CsvData> ReadAsync(string filePath, object? options = null) =>
        ReadFileAsync(filePath, options, CancellationToken.None);

    Task<CsvData> ICancellableFileReader<CsvData>.ReadAsync(string filePath, object? options,
        CancellationToken cancellationToken) =>
        ReadFileAsync(filePath, options, cancellationToken);

    private async Task<CsvData> ReadFileAsync(string filePath, object? options, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"CSV file not found: {filePath}");
            }

            char delimiter;
            if (options is CsvConversionOptions csvOptions && csvOptions.Delimiter != default)
            {
                delimiter = csvOptions.Delimiter;
            }
            else
            {
                using var sampleReader = OpenFile(filePath);
                delimiter = await DetectDelimiterAsync(sampleReader, cancellationToken).ConfigureAwait(false);
            }

            return await ReadCoreAsync(() => OpenFile(filePath), delimiter, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    /// <summary>Parses CSV text that is already in memory (used by the stream API).</summary>
    internal async Task<CsvData> ReadFromTextAsync(string content, CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var sampleReader = new StringReader(content);
            var delimiter = await DetectDelimiterAsync(sampleReader, cancellationToken).ConfigureAwait(false);

            return await ReadCoreAsync(() => new StringReader(content), delimiter, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    private static StreamReader OpenFile(string filePath) =>
        new(filePath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

    private static async Task<char> DetectDelimiterAsync(TextReader reader, CancellationToken cancellationToken)
    {
        var firstLines = new List<string>(DelimiterSampleLines);
        while (firstLines.Count < DelimiterSampleLines &&
               await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            firstLines.Add(line);
        }

        if (firstLines.Count == 0)
        {
            throw new InvalidDataException("Empty CSV file");
        }

        char detectedDelimiter = ',';
        int bestConsistency = -1;

        foreach (var candidate in CandidateDelimiters)
        {
            var counts = firstLines.Select(line => line.Count(c => c == candidate)).ToList();
            if (counts.Sum() == 0)
            {
                continue;
            }

            var consistentCount = counts.GroupBy(x => x).Max(g => g.Count());
            if (consistentCount > bestConsistency)
            {
                bestConsistency = consistentCount;
                detectedDelimiter = candidate;
            }
        }

        return detectedDelimiter;
    }

    private static async Task<CsvData> ReadCoreAsync(Func<TextReader> openReader, char delimiter,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var reader = openReader();
            using var csv = new CsvHelper.CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                Delimiter = delimiter.ToString(),
                BadDataFound = null,
                Escape = '"',
                Quote = '"',
                IgnoreBlankLines = true,
                TrimOptions = TrimOptions.Trim
            });

            var records = new List<string[]>();

            await csv.ReadAsync().ConfigureAwait(false);
            csv.ReadHeader();
            var headers = csv.Context.Reader?.HeaderRecord?.Select(h => h.Trim()).ToArray();

            if (headers == null || headers.Length == 0)
            {
                throw new InvalidDataException("Failed to read CSV headers.");
            }

            while (await csv.ReadAsync().ConfigureAwait(false))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var row = new string[headers.Length];
                for (var i = 0; i < headers.Length; i++)
                {
                    row[i] = csv.GetField(i)?.Trim() ?? string.Empty;
                }

                records.Add(row);
            }

            return new CsvData { Headers = headers, Rows = records };
        }
        catch (CsvHelper.MissingFieldException)
        {
            using var reader = openReader();
            var content = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            return ReadWithCustomParser(content, delimiter);
        }
    }

    // Recovers rows with missing or extra fields that CsvHelper rejects.
    private static CsvData ReadWithCustomParser(string contents, char delimiter)
    {
        var headers = new List<string>();
        var rows = new List<string[]>();

        var lines = contents.Split('\n');
        if (lines.Length == 0)
        {
            throw new InvalidDataException("Empty CSV file");
        }

        var headerLine = lines[0].TrimEnd('\r');
        headers.AddRange(ParseCsvLine(headerLine, delimiter));

        for (int i = 1; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var fields = ParseCsvLine(line, delimiter);
            rows.Add(fields.ToArray());
        }

        return new CsvData { Headers = headers.ToArray(), Rows = rows };
    }

    private static List<string> ParseCsvLine(string line, char delimiter)
    {
        var fields = new List<string>();
        var fieldBuilder = new StringBuilder();
        bool isEscaped = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (c == '"')
            {
                if (isEscaped && i + 1 < line.Length && line[i + 1] == '"')
                {
                    fieldBuilder.Append('"');
                    i++;
                }
                else
                {
                    isEscaped = !isEscaped;
                }

                continue;
            }

            if (isEscaped)
            {
                fieldBuilder.Append(c);
                continue;
            }

            if (c == delimiter)
            {
                fields.Add(fieldBuilder.ToString().Trim());
                fieldBuilder.Clear();
                continue;
            }

            fieldBuilder.Append(c);
        }

        fields.Add(fieldBuilder.ToString().Trim());

        return fields;
    }
}
