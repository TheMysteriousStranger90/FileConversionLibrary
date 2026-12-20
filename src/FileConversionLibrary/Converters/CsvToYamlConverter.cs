using System.Globalization;
using System.Text;
using FileConversionLibrary.Converters.Internal;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models;

namespace FileConversionLibrary.Converters;

public class CsvToYamlConverter : IConverter<CsvData, string>
{
    private readonly TimeProvider _timeProvider;

    public CsvToYamlConverter()
        : this(TimeProvider.System)
    {
    }

    internal CsvToYamlConverter(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    private enum YamlStyle
    {
        Default,
        Flow,
        Block,
        Literal,
        Folded
    }

    private enum YamlNamingConvention
    {
        Original,
        CamelCase,
        SnakeCase,
        KebabCase,
        LowerCase
    }

    private enum YamlStructure
    {
        Array,
        Dictionary,
        Hierarchical,
        Grouped
    }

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

        YamlStructure structure = YamlStructure.Array;
        YamlNamingConvention namingConvention = YamlNamingConvention.Original;
        bool convertDataTypes = true;
        bool includeComments = true;
        bool includeMetadata = true;
        bool preserveQuotes = false;
        int indentSize = 2;
        bool useFlowStyle = false;
        bool sortKeys = false;
        bool includeNullValues = false;
        string? groupByColumn = null;
        bool addTimestamp = true;
        string? customRootKey = null;
        bool compactArrays = false;
        string? dateFormat = null;
        bool escapeSpecialChars = true;
        Dictionary<string, object>? customMetadata = null;

        if (options is Dictionary<string, object> optionsDict)
        {
            if (optionsDict.TryGetValue("structure", out var structObj) && structObj is YamlStructure structValue)
            {
                structure = structValue;
            }

            if (optionsDict.TryGetValue("namingConvention", out var naming) &&
                naming is YamlNamingConvention namingValue)
            {
                namingConvention = namingValue;
            }

            if (optionsDict.TryGetValue("convertDataTypes", out var convert) && convert is bool convertValue)
            {
                convertDataTypes = convertValue;
            }

            if (optionsDict.TryGetValue("includeComments", out var comments) && comments is bool commentsValue)
            {
                includeComments = commentsValue;
            }

            if (optionsDict.TryGetValue("includeMetadata", out var metadata) && metadata is bool metadataValue)
            {
                includeMetadata = metadataValue;
            }

            if (optionsDict.TryGetValue("preserveQuotes", out var quotes) && quotes is bool quotesValue)
            {
                preserveQuotes = quotesValue;
            }

            if (optionsDict.TryGetValue("indentSize", out var indent) && indent is int indentValue)
            {
                indentSize = Math.Max(1, Math.Min(8, indentValue));
            }

            if (optionsDict.TryGetValue("useFlowStyle", out var flow) && flow is bool flowValue)
            {
                useFlowStyle = flowValue;
            }

            if (optionsDict.TryGetValue("sortKeys", out var sort) && sort is bool sortValue)
            {
                sortKeys = sortValue;
            }

            if (optionsDict.TryGetValue("includeNullValues", out var nulls) && nulls is bool nullsValue)
            {
                includeNullValues = nullsValue;
            }

            if (optionsDict.TryGetValue("groupByColumn", out var group) && group is string groupValue)
            {
                groupByColumn = groupValue;
                structure = YamlStructure.Grouped;
            }

            if (optionsDict.TryGetValue("addTimestamp", out var timestamp) && timestamp is bool timestampValue)
            {
                addTimestamp = timestampValue;
            }

            if (optionsDict.TryGetValue("customRootKey", out var rootKey) && rootKey is string rootKeyValue)
            {
                customRootKey = rootKeyValue;
            }

            if (optionsDict.TryGetValue("compactArrays", out var compact) && compact is bool compactValue)
            {
                compactArrays = compactValue;
            }

            if (optionsDict.TryGetValue("dateFormat", out var dateFormatObj) && dateFormatObj is string dateFormatValue)
            {
                dateFormat = dateFormatValue;
            }

            if (optionsDict.TryGetValue("escapeSpecialChars", out var escape) && escape is bool escapeValue)
            {
                escapeSpecialChars = escapeValue;
            }

            if (optionsDict.TryGetValue("customMetadata", out var customMeta) &&
                customMeta is Dictionary<string, object> customMetaValue)
            {
                customMetadata = customMetaValue;
            }
        }

        var sb = new StringBuilder();

        if (includeMetadata)
        {
            //AddMetadata(sb, input, addTimestamp, customMetadata, indentSize);
        }

        switch (structure)
        {
            case YamlStructure.Dictionary:
                ConvertToDictionary(sb, input, namingConvention, convertDataTypes, indentSize,
                    useFlowStyle, sortKeys, includeNullValues, dateFormat, escapeSpecialChars, preserveQuotes);
                break;

            case YamlStructure.Hierarchical:
                ConvertToHierarchical(sb, input, namingConvention, convertDataTypes, indentSize,
                    sortKeys, includeNullValues, customRootKey, dateFormat, escapeSpecialChars, preserveQuotes);
                break;

            case YamlStructure.Grouped:
                ConvertToGrouped(sb, input, groupByColumn, namingConvention, convertDataTypes,
                    indentSize, sortKeys, includeNullValues, dateFormat, escapeSpecialChars, preserveQuotes);
                break;

            case YamlStructure.Array:
            default:
                ConvertToArray(sb, input, namingConvention, convertDataTypes, indentSize,
                    useFlowStyle, sortKeys, includeNullValues, compactArrays, dateFormat, escapeSpecialChars,
                    preserveQuotes);
                break;
        }

        return sb.ToString();
    }

    /*
        private void AddMetadata(StringBuilder sb, CsvData input, bool addTimestamp,
            Dictionary<string, object>? customMetadata, int indentSize)
        {
            sb.AppendLine("metadata:");

            if (addTimestamp)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize)}generated: {GeneratedTimestamp.ForData(_timeProvider)}");
            }

            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize)}source: CSV");
            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize)}rows: {input.Rows.Count}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize)}columns: {input.Headers.Length}");

            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize)}schema:");
            foreach (var header in input.Headers)
            {
                var dataType = DetectColumnDataType(input, header);
                sb.AppendLine(
                    $"{GetIndent(indentSize * 2)}{FormatYamlKey(header, YamlNamingConvention.Original)}: {dataType}");
            }

            if (customMetadata != null)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize)}custom:");
                foreach (var kvp in customMetadata)
                {
                    sb.AppendLine(
                        $"{GetIndent(indentSize * 2)}{kvp.Key}: {FormatYamlValue(kvp.Value, false, null, false, false)}");
                }
            }

            sb.AppendLine();
        }
    */
    private static void ConvertToArray(StringBuilder sb, CsvData input, YamlNamingConvention namingConvention,
        bool convertDataTypes, int indentSize, bool useFlowStyle, bool sortKeys, bool includeNullValues,
        bool compactArrays, string? dateFormat, bool escapeSpecialChars, bool preserveQuotes)
    {
        sb.AppendLine("---");

        var multilineColumns = DetectMultilineColumns(input);
        var headers = sortKeys ? input.Headers.OrderBy(h => h).ToArray() : input.Headers;

        foreach (var row in input.Rows)
        {
            if (useFlowStyle && !compactArrays)
            {
                var flowItems = new List<string>();
                for (int i = 0; i < headers.Length && i < row.Length; i++)
                {
                    var header = FormatYamlKey(headers[i], namingConvention);
                    var value = ProcessValue(row[i], convertDataTypes, dateFormat, escapeSpecialChars);
                    if (value != null || includeNullValues)
                    {
                        var formattedValue = FormatYamlValue(value, multilineColumns.Contains(i),
                            dateFormat, escapeSpecialChars, preserveQuotes);
                        flowItems.Add($"{header}: {formattedValue}");
                    }
                }

                sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize)}{{{string.Join(", ", flowItems)}}}");
            }
            else
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize)}-");

                for (int i = 0; i < headers.Length && i < row.Length; i++)
                {
                    var header = FormatYamlKey(headers[i], namingConvention);
                    var value = ProcessValue(row[i], convertDataTypes, dateFormat, escapeSpecialChars);

                    if (value == null && !includeNullValues)
                        continue;

                    var yamlStyle = DetermineYamlStyle(value?.ToString(), multilineColumns.Contains(i));
                    var formattedValue = FormatYamlValue(value, multilineColumns.Contains(i),
                        dateFormat, escapeSpecialChars, preserveQuotes);

                    switch (yamlStyle)
                    {
                        case YamlStyle.Literal:
                            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 2)}{header}: |");
                            var literalLines = value?.ToString()?.Split('\n') ?? new[] { string.Empty };
                            foreach (var line in literalLines)
                            {
                                sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 3)}{line}");
                            }

                            break;

                        case YamlStyle.Folded:
                            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 2)}{header}: >");
                            var foldedLines = value?.ToString()?.Split('\n') ?? new[] { string.Empty };
                            foreach (var line in foldedLines)
                            {
                                sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 3)}{line}");
                            }

                            break;

                        default:
                            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 2)}{header}: {formattedValue}");
                            break;
                    }
                }
            }
        }
    }

    private static void ConvertToDictionary(StringBuilder sb, CsvData input, YamlNamingConvention namingConvention,
        bool convertDataTypes, int indentSize, bool useFlowStyle, bool sortKeys, bool includeNullValues,
        string? dateFormat, bool escapeSpecialChars, bool preserveQuotes)
    {
        sb.AppendLine("records:");

        for (int rowIndex = 0; rowIndex < input.Rows.Count; rowIndex++)
        {
            var row = input.Rows[rowIndex];
            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize)}record_{rowIndex + 1}:");

            var headers = sortKeys ? input.Headers.OrderBy(h => h).ToArray() : input.Headers;
            var multilineColumns = DetectMultilineColumns(input);

            for (int i = 0; i < headers.Length && i < row.Length; i++)
            {
                var originalIndex = Array.IndexOf(input.Headers, headers[i]);
                var header = FormatYamlKey(headers[i], namingConvention);
                var value = ProcessValue(row[originalIndex], convertDataTypes, dateFormat, escapeSpecialChars);

                if (value == null && !includeNullValues)
                    continue;

                var yamlStyle = DetermineYamlStyle(value?.ToString(), multilineColumns.Contains(originalIndex));
                var formattedValue = FormatYamlValue(value, multilineColumns.Contains(originalIndex),
                    dateFormat, escapeSpecialChars, preserveQuotes);

                switch (yamlStyle)
                {
                    case YamlStyle.Literal:
                        sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 2)}{header}: |");
                        var literalLines = value?.ToString()?.Split('\n') ?? new[] { string.Empty };
                        foreach (var line in literalLines)
                        {
                            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 3)}{line}");
                        }

                        break;

                    case YamlStyle.Folded:
                        sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 2)}{header}: >");
                        var foldedLines = value?.ToString()?.Split('\n') ?? new[] { string.Empty };
                        foreach (var line in foldedLines)
                        {
                            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 3)}{line}");
                        }

                        break;

                    default:
                        sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 2)}{header}: {formattedValue}");
                        break;
                }
            }
        }
    }

    private static void ConvertToHierarchical(StringBuilder sb, CsvData input, YamlNamingConvention namingConvention,
        bool convertDataTypes, int indentSize, bool sortKeys, bool includeNullValues, string? customRootKey,
        string? dateFormat, bool escapeSpecialChars, bool preserveQuotes)
    {
        var rootKey = customRootKey ?? "dataset";
        sb.AppendLine(CultureInfo.InvariantCulture, $"{rootKey}:");

        var headers = sortKeys ? input.Headers.OrderBy(h => h).ToArray() : input.Headers;
        var multilineColumns = DetectMultilineColumns(input);

        foreach (var header in headers)
        {
            var headerIndex = Array.IndexOf(input.Headers, header);
            var formattedHeader = FormatYamlKey(header, namingConvention);

            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize)}{formattedHeader}:");

            for (int rowIndex = 0; rowIndex < input.Rows.Count; rowIndex++)
            {
                var row = input.Rows[rowIndex];
                if (headerIndex >= row.Length) continue;

                var value = ProcessValue(row[headerIndex], convertDataTypes, dateFormat, escapeSpecialChars);
                if (value == null && !includeNullValues) continue;

                var yamlStyle = DetermineYamlStyle(value?.ToString(), multilineColumns.Contains(headerIndex));
                var formattedValue = FormatYamlValue(value, multilineColumns.Contains(headerIndex),
                    dateFormat, escapeSpecialChars, preserveQuotes);

                switch (yamlStyle)
                {
                    case YamlStyle.Literal:
                        sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 2)}- |");
                        var literalLines = value?.ToString()?.Split('\n') ?? new[] { string.Empty };
                        foreach (var line in literalLines)
                        {
                            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 3)}{line}");
                        }

                        break;

                    case YamlStyle.Folded:
                        sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 2)}- >");
                        var foldedLines = value?.ToString()?.Split('\n') ?? new[] { string.Empty };
                        foreach (var line in foldedLines)
                        {
                            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 3)}{line}");
                        }

                        break;

                    default:
                        sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 2)}- {formattedValue}");
                        break;
                }
            }
        }
    }

    private static void ConvertToGrouped(StringBuilder sb, CsvData input, string? groupByColumn,
        YamlNamingConvention namingConvention, bool convertDataTypes, int indentSize, bool sortKeys,
        bool includeNullValues, string? dateFormat, bool escapeSpecialChars, bool preserveQuotes)
    {
        if (string.IsNullOrEmpty(groupByColumn))
        {
            ConvertToArray(sb, input, namingConvention, convertDataTypes, indentSize, false,
                sortKeys, includeNullValues, false, dateFormat, escapeSpecialChars, preserveQuotes);
            return;
        }

        var groupColumnIndex = Array.IndexOf(input.Headers, groupByColumn);
        if (groupColumnIndex == -1)
        {
            throw new ArgumentException($"Group column '{groupByColumn}' not found in headers");
        }

        var groups = new Dictionary<string, List<string[]>>();
        foreach (var row in input.Rows)
        {
            if (groupColumnIndex >= row.Length) continue;

            var groupValue = row[groupColumnIndex] ?? "null";
            if (!groups.TryGetValue(groupValue, out var groupList))
            {
                groupList = new List<string[]>();
                groups[groupValue] = groupList;
            }

            groupList.Add(row);
        }

        sb.AppendLine("groups:");

        var sortedGroups = sortKeys
            ? groups.OrderBy(g => g.Key).ToList()
            : groups.ToList();

        var multilineColumns = DetectMultilineColumns(input);

        foreach (var group in sortedGroups)
        {
            var groupKey = FormatYamlKey(group.Key, namingConvention);
            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize)}{groupKey}:");

            var countValue = group.Value.Count.ToString(CultureInfo.InvariantCulture);
            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 2)}count: {countValue}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 2)}items:");

            foreach (var row in group.Value)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 3)}-");

                for (int i = 0; i < input.Headers.Length && i < row.Length; i++)
                {
                    if (i == groupColumnIndex) continue;

                    var header = FormatYamlKey(input.Headers[i], namingConvention);
                    var value = ProcessValue(row[i], convertDataTypes, dateFormat, escapeSpecialChars);

                    if (value == null && !includeNullValues) continue;

                    var yamlStyle = DetermineYamlStyle(value?.ToString(), multilineColumns.Contains(i));
                    var formattedValue = FormatYamlValue(value, multilineColumns.Contains(i),
                        dateFormat, escapeSpecialChars, preserveQuotes);

                    switch (yamlStyle)
                    {
                        case YamlStyle.Literal:
                            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 4)}{header}: |");
                            var literalLines = value?.ToString()?.Split('\n') ?? new[] { string.Empty };
                            foreach (var line in literalLines)
                            {
                                sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 5)}{line}");
                            }

                            break;

                        case YamlStyle.Folded:
                            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 4)}{header}: >");
                            var foldedLines = value?.ToString()?.Split('\n') ?? new[] { string.Empty };
                            foreach (var line in foldedLines)
                            {
                                sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 5)}{line}");
                            }

                            break;

                        default:
                            sb.AppendLine(CultureInfo.InvariantCulture, $"{GetIndent(indentSize * 4)}{header}: {formattedValue}");
                            break;
                    }
                }
            }
        }
    }

    private static HashSet<int> DetectMultilineColumns(CsvData input)
    {
        var result = new HashSet<int>();

        for (int i = 0; i < input.Headers.Length; i++)
        {
            foreach (var row in input.Rows)
            {
                if (i < row.Length && row[i]?.Contains('\n') == true)
                {
                    result.Add(i);
                    break;
                }
            }
        }

        return result;
    }

    private static string DetectColumnDataType(CsvData input, string headerName)
    {
        var headerIndex = Array.IndexOf(input.Headers, headerName);
        if (headerIndex == -1) return "string";

        var sampleValues = input.Rows
            .Where(row => headerIndex < row.Length && !string.IsNullOrEmpty(row[headerIndex]))
            .Select(row => row[headerIndex])
            .Take(10)
            .ToList();

        if (sampleValues.Count == 0) return "string";

        if (sampleValues.All(ValueParser.IsInteger)) return "integer";
        if (sampleValues.All(ValueParser.IsNumber)) return "number";
        if (sampleValues.All(v => bool.TryParse(v, out _))) return "boolean";
        if (sampleValues.All(v => ValueParser.IsDate(v))) return "datetime";

        return "string";
    }

    private static object? ProcessValue(string? value, bool convertDataTypes, string? dateFormat,
        bool escapeSpecialChars)
    {
        if (string.IsNullOrEmpty(value))
            return null;

        if (!convertDataTypes)
            return escapeSpecialChars ? EscapeYamlString(value) : value;

        var parsed = ValueParser.Parse(value, dateFormat);
        if (parsed is not string)
            return parsed;

        if (value.Equals("null", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("NULL", StringComparison.Ordinal))
        {
            return null;
        }

        return escapeSpecialChars ? EscapeYamlString(value) : value;
    }

    private static YamlStyle DetermineYamlStyle(string? value, bool isMultiline)
    {
        if (string.IsNullOrEmpty(value))
            return YamlStyle.Default;

        if (isMultiline)
        {
            if (value.Count(c => c == '\n') > 1)
                return YamlStyle.Literal;

            if (value.Length > 80)
                return YamlStyle.Folded;
        }

        return YamlStyle.Default;
    }

    private static string FormatYamlKey(string key, YamlNamingConvention convention)
    {
        if (string.IsNullOrEmpty(key))
            return "field";

        return convention switch
        {
            YamlNamingConvention.CamelCase => ToCamelCase(key),
            YamlNamingConvention.SnakeCase => ToSnakeCase(key),
            YamlNamingConvention.KebabCase => ToKebabCase(key),
            YamlNamingConvention.LowerCase => key.ToLowerInvariant(),
            _ => key
        };
    }

    private static string FormatYamlValue(object? value, bool isMultiline, string? dateFormat,
        bool escapeSpecialChars, bool preserveQuotes)
    {
        if (value == null)
            return "null";

        if (value is DateTime or bool or int or long or double or decimal)
            return ValueParser.Format(value, dateFormat);

        var stringValue = value.ToString() ?? string.Empty;

        if (preserveQuotes || NeedsQuoting(stringValue))
        {
            stringValue = $"\"{(escapeSpecialChars ? EscapeYamlString(stringValue) : stringValue)}\"";
        }
        else if (escapeSpecialChars)
        {
            stringValue = EscapeYamlString(stringValue);
        }

        return stringValue;
    }

    private static string ToCamelCase(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var words = input.Split([' ', '_', '-'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return input;

        var result = words[0].ToLowerInvariant();
        for (int i = 1; i < words.Length; i++)
        {
            if (words[i].Length > 0)
            {
                result += char.ToUpperInvariant(words[i][0]) + words[i].Substring(1).ToLowerInvariant();
            }
        }

        return result;
    }

    private static string ToSnakeCase(string input)
    {
        return input.ToLowerInvariant().Replace(" ", "_").Replace("-", "_");
    }

    private static string ToKebabCase(string input)
    {
        return input.ToLowerInvariant().Replace(" ", "-").Replace("_", "-");
    }

    private static bool NeedsQuoting(string value)
    {
        if (string.IsNullOrEmpty(value))
            return false;

        return value.Contains(':') ||
               value.Contains('#') ||
               value.Contains('\'') ||
               value.Contains('"') ||
               value.StartsWith('-') ||
               value.StartsWith('[') ||
               value.StartsWith('{') ||
               value == "null" ||
               value == "true" ||
               value == "false" ||
               value == "yes" ||
               value == "no" ||
               value == "on" ||
               value == "off" ||
               char.IsWhiteSpace(value[0]) ||
               char.IsWhiteSpace(value[^1]) ||
               IsIntegerKeptAsText(value);
    }

    // "007" or a 25-digit ID stay text after type inference; unquoted, a YAML reader would turn them into numbers.
    private static bool IsIntegerKeptAsText(string value)
    {
        var digits = value.TrimStart('+', '-');
        return digits.Length > 0 && digits.All(char.IsAsciiDigit) && !ValueParser.IsInteger(value);
    }

    private static string EscapeYamlString(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        return value
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\t", "\\t")
            .Replace("\r", "\\r")
            .Replace("\n", "\\n");
    }

    private static string GetIndent(int level)
    {
        return new string(' ', level);
    }
}
