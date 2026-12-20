using System.Globalization;
using System.Text;
using System.Xml.Linq;
using FileConversionLibrary.Converters.Internal;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models;

namespace FileConversionLibrary.Converters;

/// <summary>
/// Converts CSV data to XML. Most callers should use <see cref="FileConverter"/>; this class is planned to
/// become internal in 2.0.
/// </summary>
public class CsvToXmlConverter : IConverter<CsvData, string>
{
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates a converter that stamps "generated" times with the system clock (UTC).</summary>
    public CsvToXmlConverter()
        : this(TimeProvider.System)
    {
    }

    internal CsvToXmlConverter(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    /// <summary>Layout of each CSV row in the XML output (the "format" option).</summary>
    public enum XmlOutputFormat
    {
        /// <summary>One child element per column.</summary>
        Elements,
        /// <summary>One attribute per column on the row element.</summary>
        Attributes,
        /// <summary>
        /// Attributes for columns whose values are all short (up to 80 characters), single-line and free of markup;
        /// child elements for the other columns.
        /// </summary>
        Mixed,
        /// <summary>
        /// Each row becomes a <c>record</c> element with one child element per non-empty column; rows can be sorted
        /// with the <c>sortRows</c>/<c>sortByColumn</c> options.
        /// </summary>
        Hierarchical
    }

    private enum XmlNamingConvention
    {
        Original,
        CamelCase,
        PascalCase,
        KebabCase,
        SnakeCase
    }

    /// <summary>Converts <paramref name="input"/> to XML.</summary>
    /// <param name="input">The CSV data; it needs at least one header.</param>
    /// <param name="options">
    /// Option bag keyed by camelCase names, as <see cref="Converters.InMemoryConverter"/> builds it from
    /// <see cref="Models.Options.XmlConversionOptions"/>; <see langword="null"/> uses the defaults.
    /// </param>
    /// <returns>The XML text.</returns>
    /// <exception cref="ArgumentException"><paramref name="input"/> is invalid or an option value is not recognized.</exception>
    public string Convert(CsvData input, object? options = null)
    {
        if (input?.Headers == null || input.Rows == null)
        {
            throw new ArgumentException("Invalid CSV data");
        }

        if (input.Headers.Length == 0)
        {
            throw new ArgumentException("No headers found in CSV data");
        }

        var outputFormat = XmlOutputFormat.Elements;
        bool useCData = true;
        string rootElementName = "root";
        string rowElementName = "row";
        bool includeTimestamp = false;
        bool includeMetadata = false;
        bool includeRowNumbers = false;
        bool validateXmlNames = true;
        XmlNamingConvention namingConvention = XmlNamingConvention.Original;
        bool addXmlDeclaration = true;
        string xmlVersion = "1.0";
        string encoding = "UTF-8";
        bool addComments = false;
        bool preserveWhitespace = false;
        bool convertDataTypes = false;
        Dictionary<string, string>? customNamespaces = null;
        bool groupByColumn = false;
        string? groupByColumnName = null;
        bool sortRows = false;
        string? sortByColumn = null;
        bool ascending = true;

        if (options is Dictionary<string, object> optionsDict)
        {
            if (OptionReader.TryGetEnum(optionsDict, "outputFormat", out XmlOutputFormat namedFormat))
            {
                outputFormat = namedFormat;
            }

            if (OptionReader.TryGetEnum(optionsDict, "format", out XmlOutputFormat fmt))
            {
                outputFormat = fmt;
            }

            if (optionsDict.TryGetValue("useCData", out var cdata) && cdata is bool cdataValue)
            {
                useCData = cdataValue;
            }

            if (optionsDict.TryGetValue("rootElementName", out var root) && root is string rootValue)
            {
                rootElementName = rootValue;
            }

            if (optionsDict.TryGetValue("rowElementName", out var rowName) && rowName is string rowNameValue)
            {
                rowElementName = rowNameValue;
            }

            if (optionsDict.TryGetValue("includeTimestamp", out var timestamp) && timestamp is bool timestampValue)
            {
                includeTimestamp = timestampValue;
            }

            if (optionsDict.TryGetValue("includeRowNumbers", out var rowNums) && rowNums is bool rowNumsValue)
            {
                includeRowNumbers = rowNumsValue;
            }

            if (optionsDict.TryGetValue("validateXmlNames", out var validate) && validate is bool validateValue)
            {
                validateXmlNames = validateValue;
            }

            if (OptionReader.TryGetEnum(optionsDict, "namingConvention", out XmlNamingConvention namingValue))
            {
                namingConvention = namingValue;
            }

            if (optionsDict.TryGetValue("includeMetadata", out var metadata) && metadata is bool metadataValue)
            {
                includeMetadata = metadataValue;
            }

            if (optionsDict.TryGetValue("addXmlDeclaration", out var declaration) &&
                declaration is bool declarationValue)
            {
                addXmlDeclaration = declarationValue;
            }

            if (optionsDict.TryGetValue("xmlVersion", out var version) && version is string versionValue)
            {
                xmlVersion = versionValue;
            }

            if (optionsDict.TryGetValue("encoding", out var enc) && enc is string encValue)
            {
                encoding = encValue;
            }

            if (optionsDict.TryGetValue("addComments", out var comments) && comments is bool commentsValue)
            {
                addComments = commentsValue;
            }

            if (optionsDict.TryGetValue("preserveWhitespace", out var whitespace) && whitespace is bool whitespaceValue)
            {
                preserveWhitespace = whitespaceValue;
            }

            if (optionsDict.TryGetValue("convertDataTypes", out var convert) && convert is bool convertValue)
            {
                convertDataTypes = convertValue;
            }

            if (optionsDict.TryGetValue("customNamespaces", out var namespaces) &&
                namespaces is Dictionary<string, string> namespacesValue)
            {
                customNamespaces = namespacesValue;
            }

            if (optionsDict.TryGetValue("groupByColumn", out var group) && group is bool groupValue)
            {
                groupByColumn = groupValue;
            }

            if (optionsDict.TryGetValue("groupByColumnName", out var groupCol) && groupCol is string groupColValue)
            {
                groupByColumnName = groupColValue;
            }

            if (optionsDict.TryGetValue("sortRows", out var sort) && sort is bool sortValue)
            {
                sortRows = sortValue;
            }

            if (optionsDict.TryGetValue("sortByColumn", out var sortCol) && sortCol is string sortColValue)
            {
                sortByColumn = sortColValue;
            }

            if (optionsDict.TryGetValue("ascending", out var asc) && asc is bool ascValue)
            {
                ascending = ascValue;
            }
        }

        XDocument doc;

        if (addXmlDeclaration)
        {
            doc = new XDocument(
                new XDeclaration(xmlVersion, encoding, preserveWhitespace ? "yes" : null)
            );
        }
        else
        {
            doc = new XDocument();
        }

        var rootElement = new XElement(SanitizeXmlElementName(rootElementName, validateXmlNames, namingConvention));

        if (customNamespaces != null)
        {
            foreach (var ns in customNamespaces)
            {
                rootElement.Add(new XAttribute(XNamespace.Xmlns + ns.Key, ns.Value));
            }
        }

        if (includeTimestamp)
        {
            rootElement.SetAttributeValue("generated", GeneratedTimestamp.ForData(_timeProvider));
        }

        if (includeMetadata)
        {
            rootElement.SetAttributeValue("totalRows", input.Rows.Count);
            rootElement.SetAttributeValue("totalColumns", input.Headers.Length);
        }

        if (addComments)
        {
            doc.Add(new XComment(string.Create(CultureInfo.InvariantCulture,
                $" Converted from CSV by FileConversionLibrary: {input.Rows.Count} rows, {input.Headers.Length} columns ")));
        }

        doc.Add(rootElement);

        if (groupByColumn && !string.IsNullOrEmpty(groupByColumnName))
        {
            ProcessGroupedData(rootElement, input, groupByColumnName, outputFormat, useCData,
                rowElementName, includeRowNumbers, validateXmlNames, namingConvention, convertDataTypes);
        }
        else if (outputFormat == XmlOutputFormat.Hierarchical)
        {
            ProcessHierarchicalData(rootElement, input, useCData, includeRowNumbers,
                validateXmlNames, namingConvention, convertDataTypes, sortRows, sortByColumn, ascending);
        }
        else
        {
            ProcessRegularData(rootElement, input, outputFormat, useCData, rowElementName,
                includeRowNumbers, validateXmlNames, namingConvention, convertDataTypes,
                sortRows, sortByColumn, ascending);
        }

        return GetXmlString(doc, preserveWhitespace);
    }

    private static void ProcessGroupedData(XElement rootElement, CsvData input, string groupByColumnName,
        XmlOutputFormat outputFormat, bool useCData, string rowElementName, bool includeRowNumbers,
        bool validateXmlNames, XmlNamingConvention namingConvention, bool convertDataTypes)
    {
        var groupColumnIndex = Array.IndexOf(input.Headers, groupByColumnName);
        if (groupColumnIndex == -1)
        {
            throw new ArgumentException($"Group column '{groupByColumnName}' not found in headers");
        }

        var groups = new Dictionary<string, List<string[]>>();

        foreach (var row in input.Rows)
        {
            if (groupColumnIndex >= row.Length) continue;

            var groupValue = row[groupColumnIndex] ?? "null";
            if (!groups.TryGetValue(groupValue, out var groupRows))
            {
                groupRows = new List<string[]>();
                groups[groupValue] = groupRows;
            }

            groupRows.Add(row);
        }

        foreach (var group in groups)
        {
            var groupElement =
                new XElement(SanitizeXmlElementName($"group_{group.Key}", validateXmlNames, namingConvention));
            groupElement.SetAttributeValue("name", group.Key);
            groupElement.SetAttributeValue("count", group.Value.Count);

            ProcessRowsInGroup(groupElement, input, group.Value, outputFormat, useCData, rowElementName,
                includeRowNumbers, validateXmlNames, namingConvention, convertDataTypes, groupColumnIndex);

            rootElement.Add(groupElement);
        }
    }

    private static void ProcessRowsInGroup(XElement groupElement, CsvData input, List<string[]> rows,
        XmlOutputFormat outputFormat, bool useCData, string rowElementName, bool includeRowNumbers,
        bool validateXmlNames, XmlNamingConvention namingConvention, bool convertDataTypes, int skipColumnIndex)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var rowElement = CreateRowElement(rowElementName, validateXmlNames, namingConvention);

            if (includeRowNumbers)
            {
                rowElement.SetAttributeValue("number", i + 1);
            }

            var attributeHeaders = DetermineAttributeFields(input, outputFormat, skipColumnIndex);

            ProcessRowData(rowElement, input.Headers, row, outputFormat, useCData, attributeHeaders,
                validateXmlNames, namingConvention, convertDataTypes, skipColumnIndex);

            groupElement.Add(rowElement);
        }
    }

    private static void ProcessHierarchicalData(XElement rootElement, CsvData input, bool useCData,
        bool includeRowNumbers, bool validateXmlNames, XmlNamingConvention namingConvention,
        bool convertDataTypes, bool sortRows, string? sortByColumn, bool ascending)
    {
        var rowsToProcess = GetSortedRows(input, sortRows, sortByColumn, ascending);

        foreach (var (row, index) in rowsToProcess.Select((r, i) => (r, i)))
        {
            var recordElement = new XElement(SanitizeXmlElementName("record", validateXmlNames, namingConvention));

            if (includeRowNumbers)
            {
                recordElement.SetAttributeValue("id", index + 1);
            }

            for (int j = 0; j < input.Headers.Length && j < row.Length; j++)
            {
                var header = input.Headers[j];
                var value = row[j];

                if (string.IsNullOrEmpty(value)) continue;

                var fieldElement = new XElement(SanitizeXmlElementName(header, validateXmlNames, namingConvention));

                var processedValue = ProcessFieldValue(value, convertDataTypes);
                if (processedValue is string strValue && useCData && NeedsCData(strValue))
                {
                    fieldElement.Add(new XCData(strValue));
                }
                else
                {
                    fieldElement.SetValue(ValueParser.Format(processedValue));
                }

                if (convertDataTypes && processedValue != null)
                {
                    var dataType = GetDataType(processedValue);
                    if (dataType != "string")
                    {
                        fieldElement.SetAttributeValue("type", dataType);
                    }
                }

                recordElement.Add(fieldElement);
            }

            rootElement.Add(recordElement);
        }
    }

    private static void ProcessRegularData(XElement rootElement, CsvData input, XmlOutputFormat outputFormat,
        bool useCData, string rowElementName, bool includeRowNumbers, bool validateXmlNames,
        XmlNamingConvention namingConvention, bool convertDataTypes, bool sortRows, string? sortByColumn,
        bool ascending)
    {
        var attributeHeaders = DetermineAttributeFields(input, outputFormat);
        var rowsToProcess = GetSortedRows(input, sortRows, sortByColumn, ascending);

        foreach (var (row, index) in rowsToProcess.Select((r, i) => (r, i)))
        {
            var rowElement = CreateRowElement(rowElementName, validateXmlNames, namingConvention);

            if (includeRowNumbers)
            {
                rowElement.SetAttributeValue("number", index + 1);
            }

            ProcessRowData(rowElement, input.Headers, row, outputFormat, useCData, attributeHeaders,
                validateXmlNames, namingConvention, convertDataTypes);

            rootElement.Add(rowElement);
        }
    }

    private static List<string[]> GetSortedRows(CsvData input, bool sortRows, string? sortByColumn, bool ascending)
    {
        if (!sortRows || string.IsNullOrEmpty(sortByColumn))
        {
            return input.Rows;
        }

        var sortColumnIndex = Array.IndexOf(input.Headers, sortByColumn);
        if (sortColumnIndex == -1)
        {
            return input.Rows;
        }

        return ascending
            ? input.Rows.OrderBy(row => sortColumnIndex < row.Length ? row[sortColumnIndex] : string.Empty).ToList()
            : input.Rows.OrderByDescending(row => sortColumnIndex < row.Length ? row[sortColumnIndex] : string.Empty)
                .ToList();
    }

    private static void ProcessRowData(XElement rowElement, string[] headers, string[] row,
        XmlOutputFormat outputFormat,
        bool useCData, HashSet<int> attributeHeaders, bool validateXmlNames, XmlNamingConvention namingConvention,
        bool convertDataTypes, int skipColumnIndex = -1)
    {
        if (outputFormat != XmlOutputFormat.Elements)
        {
            for (var i = 0; i < headers.Length; i++)
            {
                if (i == skipColumnIndex || !attributeHeaders.Contains(i) || i >= row.Length) continue;

                var header = headers[i];
                var value = row[i];

                if (string.IsNullOrEmpty(value)) continue;

                var processedValue = ProcessFieldValue(value, convertDataTypes);
                rowElement.SetAttributeValue(
                    SanitizeXmlElementName(header, validateXmlNames, namingConvention),
                    EscapeXmlAttributeValue(ValueParser.Format(processedValue))
                );
            }
        }

        for (var i = 0; i < headers.Length; i++)
        {
            if (i == skipColumnIndex || attributeHeaders.Contains(i) || i >= row.Length) continue;

            var header = headers[i];
            var value = row[i];

            var fieldElement = new XElement(SanitizeXmlElementName(header, validateXmlNames, namingConvention));

            if (string.IsNullOrEmpty(value))
            {
                if (convertDataTypes)
                {
                    fieldElement.SetAttributeValue("nil", "true");
                }
            }
            else
            {
                var processedValue = ProcessFieldValue(value, convertDataTypes);

                if (processedValue is string strValue && useCData && NeedsCData(strValue))
                {
                    fieldElement.Add(new XCData(strValue));
                }
                else
                {
                    fieldElement.SetValue(ValueParser.Format(processedValue));
                }

                if (convertDataTypes && processedValue != null)
                {
                    var dataType = GetDataType(processedValue);
                    if (dataType != "string")
                    {
                        fieldElement.SetAttributeValue("type", dataType);
                    }
                }
            }

            rowElement.Add(fieldElement);
        }
    }

    private static XElement CreateRowElement(string rowElementName, bool validateXmlNames,
        XmlNamingConvention namingConvention)
    {
        return new XElement(SanitizeXmlElementName(rowElementName, validateXmlNames, namingConvention));
    }

    private static HashSet<int> DetermineAttributeFields(CsvData input, XmlOutputFormat format,
        int skipColumnIndex = -1)
    {
        var result = new HashSet<int>();

        if (format == XmlOutputFormat.Elements)
            return result;

        for (int i = 0; i < input.Headers.Length; i++)
        {
            if (i == skipColumnIndex) continue;

            if (format == XmlOutputFormat.Attributes)
            {
                result.Add(i);
                continue;
            }

            bool isAttributeCandidate = true;
            int maxLength = 0;
            bool hasSpecialChars = false;

            foreach (var row in input.Rows)
            {
                if (i < row.Length && !string.IsNullOrEmpty(row[i]))
                {
                    var value = row[i];
                    maxLength = Math.Max(maxLength, value.Length);

                    if (value.Contains('\n') || value.Contains('\r') ||
                        value.Contains('<') || value.Contains('>') ||
                        value.Length > 80)
                    {
                        hasSpecialChars = true;
                        break;
                    }
                }
            }

            isAttributeCandidate = isAttributeCandidate && !hasSpecialChars && maxLength <= 80;

            if (isAttributeCandidate)
            {
                result.Add(i);
            }
        }

        return result;
    }

    private static object ProcessFieldValue(string value, bool convertDataTypes)
    {
        if (!convertDataTypes || string.IsNullOrEmpty(value))
            return value;

        return ValueParser.Parse(value);
    }

    private static string GetDataType(object value)
    {
        return value switch
        {
            int => "int",
            long => "long",
            double => "double",
            decimal => "decimal",
            DateTime => "datetime",
            bool => "boolean",
            _ => "string"
        };
    }

    private static bool NeedsCData(string value)
    {
        return value.Contains('<') || value.Contains('>') ||
               value.Contains('&') || value.Contains('\n') ||
               value.Contains("]]>");
    }

    private static string SanitizeXmlElementName(string name, bool validate, XmlNamingConvention convention)
    {
        if (string.IsNullOrEmpty(name))
            return "Field";

        var result = ApplyNamingConvention(name.Trim(), convention);

        if (!validate)
            return result;

        if (!char.IsLetter(result[0]) && result[0] != '_')
        {
            result = "_" + result;
        }

        var sanitized = new StringBuilder();
        foreach (char c in result)
        {
            if (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.')
                sanitized.Append(c);
            else
                sanitized.Append('_');
        }

        return sanitized.ToString();
    }

    private static string ApplyNamingConvention(string name, XmlNamingConvention convention)
    {
        return convention switch
        {
            XmlNamingConvention.CamelCase => ToCamelCase(name),
            XmlNamingConvention.PascalCase => ToPascalCase(name),
            XmlNamingConvention.KebabCase => ToKebabCase(name),
            XmlNamingConvention.SnakeCase => ToSnakeCase(name),
            _ => name
        };
    }

    private static string ToCamelCase(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var words = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var result = words[0].ToLowerInvariant();
        for (int i = 1; i < words.Length; i++)
        {
            result += char.ToUpperInvariant(words[i][0]) + words[i].Substring(1).ToLowerInvariant();
        }

        return result;
    }

    private static string ToPascalCase(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var words = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var result = string.Empty;
        foreach (var word in words)
        {
            result += char.ToUpperInvariant(word[0]) + word.Substring(1).ToLowerInvariant();
        }

        return result;
    }

    private static string ToKebabCase(string input)
    {
        return input.ToLowerInvariant().Replace(' ', '-');
    }

    private static string ToSnakeCase(string input)
    {
        return input.ToLowerInvariant().Replace(' ', '_');
    }

    private static string EscapeXmlAttributeValue(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        return value
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&apos;");
    }

    private static string GetXmlString(XDocument doc, bool preserveWhitespace)
    {
        var sb = new StringBuilder();

        var version = doc.Declaration?.Version ?? "1.0";
        var encoding = doc.Declaration?.Encoding ?? "UTF-8";
        sb.Append(FormattableString.Invariant($"<?xml version=\"{version}\" encoding=\"{encoding}\"?>")).AppendLine();

        var saveOptions = preserveWhitespace ? SaveOptions.None : SaveOptions.DisableFormatting;
        sb.Append(doc.ToString(saveOptions));

        return sb.ToString();
    }
}
