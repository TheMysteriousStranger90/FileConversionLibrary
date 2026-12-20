using System.Net;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models;

namespace FileConversionLibrary.Readers;

/// <summary>
/// Reads a XML file into <see cref="Models.XmlData"/>. DTDs are rejected (XXE protection); malformed XML without a DTD is recovered when possible. Most callers should use <see cref="FileConverter"/>; this class is planned to become internal in 2.0.
/// </summary>
public class XmlFileReader : IFileReader<XmlData>, ICancellableFileReader<XmlData>
{
    private readonly IExceptionHandler? _exceptionHandler;

    /// <summary>Creates the reader.</summary>
    /// <param name="exceptionHandler">Notified when reading fails, or <see langword="null"/>.</param>
    public XmlFileReader(IExceptionHandler? exceptionHandler = null)
    {
        _exceptionHandler = exceptionHandler;
    }

    /// <inheritdoc/>
    public Task<XmlData> ReadAsync(string filePath, object? options = null) =>
        ReadFileAsync(filePath, options, CancellationToken.None);

    Task<XmlData> ICancellableFileReader<XmlData>.ReadAsync(string filePath, object? options,
        CancellationToken cancellationToken) =>
        ReadFileAsync(filePath, options, cancellationToken);

    private async Task<XmlData> ReadFileAsync(string filePath, object? options, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"XML file not found: {filePath}");
            }

            bool preserveWhitespace = false;

            if (options is Dictionary<string, object> optionsDict)
            {
                if (optionsDict.TryGetValue("preserveWhitespace", out var preserve) && preserve is bool preserveValue)
                {
                    preserveWhitespace = preserveValue;
                }
            }

            LoadOptions loadOptions = preserveWhitespace
                ? LoadOptions.PreserveWhitespace
                : LoadOptions.None;

            try
            {
                var doc = await SafeXml.LoadFileAsync(filePath, loadOptions, cancellationToken).ConfigureAwait(false);
                return CreateXmlData(doc);
            }
            catch (XmlException ex)
            {
                var content = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);
                return ParseLeniently(content, ex);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    /// <summary>
    /// Reads XML from a seekable stream that is already buffered in memory (used by the stream API).
    /// The encoding comes from the BOM or the XML declaration, exactly as for files.
    /// </summary>
    internal async Task<XmlData> ReadFromStreamAsync(Stream seekableStream, CancellationToken cancellationToken = default)
    {
        try
        {
            var start = seekableStream.Position;
            try
            {
                var doc = await SafeXml.LoadAsync(seekableStream, LoadOptions.None, cancellationToken)
                    .ConfigureAwait(false);
                return CreateXmlData(doc);
            }
            catch (XmlException ex)
            {
                seekableStream.Position = start;
                using var reader = new StreamReader(seekableStream, System.Text.Encoding.UTF8,
                    detectEncodingFromByteOrderMarks: true, leaveOpen: true);
                var content = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
                return ParseLeniently(content, ex);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    private static XmlData CreateXmlData(XDocument doc)
    {
        var headers = ExtractHeaders(doc);
        var rows = ExtractRows(doc, headers);

        return new XmlData
        {
            Document = doc,
            Headers = headers,
            Rows = rows,
            RootElementName = doc.Root?.Name.LocalName ?? "root",
            XmlVersion = doc.Declaration?.Version ?? "1.0",
            Encoding = doc.Declaration?.Encoding ?? "UTF-8"
        };
    }

    private static XmlData ParseLeniently(string content, XmlException parseError)
    {
        if (SafeXml.DeclaresDocumentType(content))
        {
            ExceptionDispatchInfo.Throw(parseError);
        }

        return ManualParseXml(content);
    }

    private static string[] ExtractHeaders(XDocument doc)
    {
        if (doc.Root == null)
            return Array.Empty<string>();

        var finalHeaders = new HashSet<string>();
        var rowElementName = FindRowElement(doc);

        if (rowElementName != null)
        {
            var rowElements = doc.Descendants(rowElementName).ToList();
            foreach (var rowElement in rowElements)
            {
                var parent = rowElement.Parent;
                while (parent != null && parent != doc.Root)
                {
                    foreach (var attr in parent.Attributes().Where(a => !a.IsNamespaceDeclaration))
                    {
                        finalHeaders.Add($"{parent.Name.LocalName}_attr_{attr.Name.LocalName}");
                    }

                    parent = parent.Parent;
                }

                foreach (var attr in rowElement.Attributes().Where(a => !a.IsNamespaceDeclaration))
                {
                    finalHeaders.Add($"attr_{attr.Name.LocalName}");
                }

                foreach (var child in rowElement.Elements())
                {
                    finalHeaders.Add(child.Name.LocalName);
                }
            }
        }

        if (finalHeaders.Count == 0)
        {
            return doc.Descendants().Where(e => !e.HasElements && !string.IsNullOrWhiteSpace(e.Value))
                .Select(e => e.Name.LocalName).Distinct().ToArray();
        }

        return finalHeaders.OrderBy(h => h).ToArray();
    }

    private static List<string[]> ExtractRows(XDocument doc, string[] headers)
    {
        var rows = new List<string[]>();
        if (doc.Root == null) return rows;

        var rowElementName = FindRowElement(doc);
        if (rowElementName == null) return rows;

        var rowElements = doc.Descendants(rowElementName).ToList();

        foreach (var element in rowElements)
        {
            var row = new string[headers.Length];
            var rowValues = new Dictionary<string, string>();

            var parent = element.Parent;
            while (parent != null && parent != doc.Root)
            {
                foreach (var attr in parent.Attributes().Where(a => !a.IsNamespaceDeclaration))
                {
                    rowValues[$"{parent.Name.LocalName}_attr_{attr.Name.LocalName}"] = attr.Value;
                }

                parent = parent.Parent;
            }

            foreach (var attr in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                rowValues[$"attr_{attr.Name.LocalName}"] = attr.Value;
            }

            foreach (var child in element.Elements())
            {
                var repeatingChildren = child.Elements().ToList();
                if (repeatingChildren.Count > 0 && repeatingChildren.All(e => e.Name == repeatingChildren.First().Name))
                {
                    rowValues[child.Name.LocalName] = string.Join("; ", repeatingChildren.Select(c => c.Value.Trim()));
                }
                else
                {
                    rowValues[child.Name.LocalName] = child.Value.Trim();
                }
            }

            for (int i = 0; i < headers.Length; i++)
            {
                row[i] = rowValues.TryGetValue(headers[i], out var value) ? value : string.Empty;
            }

            rows.Add(row);
        }

        return rows;
    }

    private static string? FindRowElement(XDocument doc)
    {
        if (doc.Root == null) return null;

        var potentialRowParents = doc.Descendants()
            .Where(p => p.Elements().Count() > 1)
            .Select(p => new
            {
                Parent = p,
                Groups = p.Elements().GroupBy(e => e.Name.LocalName)
            })
            .Where(x => x.Groups.Any(g => g.Count() > 1))
            .OrderByDescending(x => x.Groups.Max(g => g.Count()))
            .FirstOrDefault();

        if (potentialRowParents != null)
        {
            return potentialRowParents.Groups.OrderByDescending(g => g.Count()).First().Key;
        }

        var elementCounts = doc.Root.Descendants()
            .Where(e => e.HasElements)
            .GroupBy(e => e.Name.LocalName)
            .Select(g => new { Name = g.Key, Count = g.Count() })
            .Where(x => x.Count > 1)
            .OrderByDescending(x => x.Count)
            .FirstOrDefault();

        return elementCounts?.Name;
    }

    // Recovers tabular data from malformed (but DTD-free) XML; callers have already rejected DTDs.
    private static XmlData ManualParseXml(string content)
    {
        content = content.Replace("\0", string.Empty, StringComparison.Ordinal);
        content = XmlFallbackPatterns.InvalidXmlCharacters().Replace(content, string.Empty);

        content = WebUtility.HtmlDecode(content);

        try
        {
            var doc = SafeXml.Parse(content, LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);

            var headers = ExtractHeaders(doc);
            var rows = ExtractRows(doc, headers);

            return new XmlData
            {
                Document = doc,
                Headers = headers,
                Rows = rows,
                RootElementName = doc.Root?.Name.LocalName ?? "root",
                XmlVersion = doc.Declaration?.Version ?? "1.0",
                Encoding = doc.Declaration?.Encoding ?? "UTF-8"
            };
        }
        catch (XmlException)
        {
            var rows = new List<Dictionary<string, string>>();
            var allHeaders = new HashSet<string>();

            var rowMatches = XmlFallbackPatterns.ElementWithContent().Matches(content);

            foreach (Match rowMatch in rowMatches)
            {
                var rowContent = rowMatch.Groups[2].Value;
                var row = new Dictionary<string, string>();

                var elementMatches = XmlFallbackPatterns.ElementWithContent().Matches(rowContent);

                foreach (Match elementMatch in elementMatches)
                {
                    var elementName = elementMatch.Groups[1].Value;
                    var elementContent = elementMatch.Groups[2].Value;

                    if (elementContent.StartsWith("<![CDATA[", StringComparison.Ordinal) &&
                        elementContent.EndsWith("]]>", StringComparison.Ordinal))
                    {
                        elementContent = elementContent.Substring(9, elementContent.Length - 12);
                    }

                    elementContent = WebUtility.HtmlDecode(elementContent);

                    row[elementName] = elementContent;
                    allHeaders.Add(elementName);
                }

                var attrMatches = XmlFallbackPatterns.Attribute().Matches(rowMatch.Value);

                foreach (Match attrMatch in attrMatches)
                {
                    var attrName = "attr_" + attrMatch.Groups[1].Value;
                    var attrValue = attrMatch.Groups[2].Success
                        ? attrMatch.Groups[2].Value
                        : attrMatch.Groups[3].Value;
                    row[attrName] = attrValue;
                    allHeaders.Add(attrName);
                }

                rows.Add(row);
            }

            var headerArray = allHeaders.OrderBy(h => h).ToArray();
            var dataRows = new List<string[]>();

            foreach (var row in rows)
            {
                var dataRow = new string[headerArray.Length];
                for (int i = 0; i < headerArray.Length; i++)
                {
                    dataRow[i] = row.TryGetValue(headerArray[i], out var value) ? value : string.Empty;
                }

                dataRows.Add(dataRow);
            }

            return new XmlData
            {
                Headers = headerArray,
                Rows = dataRows,
                Document = new XDocument(),
                RootElementName = "root",
                XmlVersion = "1.0",
                Encoding = "UTF-8"
            };
        }
    }
}
