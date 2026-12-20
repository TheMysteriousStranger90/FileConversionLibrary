using System.Globalization;
using System.Xml.Linq;
using FileConversionLibrary.Converters.Internal;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace FileConversionLibrary.Converters;

/// <summary>
/// Converts XML data to YAML. Most callers should use <see cref="FileConverter"/>; this class is planned to
/// become internal in 2.0.
/// </summary>
public class XmlToYamlConverter : IConverter<XmlData, string>
{
    private const int MinIndent = 2;
    private const int MaxIndent = 9;

    private enum KeyNamingConvention
    {
        Original,
        CamelCase,
        SnakeCase,
        KebabCase,
        LowerCase
    }

    /// <summary>Converts <paramref name="input"/> to YAML.</summary>
    /// <param name="input">The XML data: the <see cref="Models.XmlData.Document"/> and, for table output, the parsed headers and rows.</param>
    /// <param name="options">
    /// Option bag keyed by camelCase names, as <see cref="Converters.InMemoryConverter"/> builds it from
    /// <see cref="Models.Options.YamlConversionOptions"/>; <see langword="null"/> uses the defaults.
    /// </param>
    /// <returns>The YAML text.</returns>
    /// <exception cref="ArgumentException"><paramref name="input"/> is invalid or an option value is not recognized.</exception>
    public string Convert(XmlData input, object? options = null)
    {
        if (input?.Document?.Root == null)
        {
            throw new ArgumentException("Invalid XML data or missing XDocument");
        }

        bool useCamelCase = false;
        bool convertValues = true;
        bool keepStringsForNumbers = false;
        bool includeRootElement = true;
        bool preserveCData = true;
        bool includeComments = false;
        var keyNaming = KeyNamingConvention.Original;
        int indentSize = 2;
        bool sortKeys = false;

        if (options is Dictionary<string, object> optionsDict)
        {
            if (optionsDict.TryGetValue("convertDataTypes", out var convertTypes) && convertTypes is bool convertTypesValue)
            {
                convertValues = convertTypesValue;
            }

            if (OptionReader.TryGetEnum(optionsDict, "namingConvention", out KeyNamingConvention namingValue))
            {
                keyNaming = namingValue;
            }

            if (optionsDict.TryGetValue("indentSize", out var indent) && indent is int indentValue)
            {
                if (indentValue is < MinIndent or > MaxIndent)
                {
                    throw new ArgumentException(
                        $"The 'indentSize' option must be between {MinIndent} and {MaxIndent}, but was {indentValue}.",
                        nameof(options));
                }

                indentSize = indentValue;
            }

            if (optionsDict.TryGetValue("sortKeys", out var sort) && sort is bool sortValue)
            {
                sortKeys = sortValue;
            }

            if (optionsDict.TryGetValue("useCamelCase", out var camel) && camel is bool camelValue)
            {
                useCamelCase = camelValue;
            }

            if (optionsDict.TryGetValue("convertValues", out var convert) && convert is bool convertValue)
            {
                convertValues = convertValue;
            }

            if (optionsDict.TryGetValue("keepStringsForNumbers", out var keepStrings) &&
                keepStrings is bool keepStringsValue)
            {
                keepStringsForNumbers = keepStringsValue;
            }

            if (optionsDict.TryGetValue("includeRootElement", out var includeRoot) &&
                includeRoot is bool includeRootValue)
            {
                includeRootElement = includeRootValue;
            }

            if (optionsDict.TryGetValue("preserveCData", out var preserveCdataOption) &&
                preserveCdataOption is bool preserveCdataValue)
            {
                preserveCData = preserveCdataValue;
            }

            if (optionsDict.TryGetValue("includeComments", out var includeCommentsOption) &&
                includeCommentsOption is bool includeCommentsValue)
            {
                includeComments = includeCommentsValue;
            }
        }

        if (useCamelCase && keyNaming == KeyNamingConvention.Original)
        {
            keyNaming = KeyNamingConvention.CamelCase;
        }

        // Text that looks like a number, boolean or null ("19.99" with ConvertDataTypes off, "007") is quoted,
        // otherwise a YAML reader would turn it back into a number.
        var serializerBuilder = new SerializerBuilder()
            .WithQuotingNecessaryStrings()
            .WithNamingConvention(NullNamingConvention.Instance)
            .ConfigureDefaultValuesHandling(DefaultValuesHandling.OmitNull)
            .WithMaximumRecursion(100);

        var serializer = serializerBuilder.Build();

        object yamlObject;

        if (includeRootElement)
        {
            yamlObject = ConvertXmlElementWithRoot(input.Document.Root, convertValues, keepStringsForNumbers,
                preserveCData, includeComments);
        }
        else
        {
            yamlObject = ConvertXmlToObject(input.Document.Root, convertValues, keepStringsForNumbers,
                preserveCData, includeComments);
        }

        if (keyNaming != KeyNamingConvention.Original || sortKeys)
        {
            yamlObject = ShapeKeys(yamlObject, keyNaming, sortKeys);
        }

        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        serializer.Serialize(new Emitter(writer, indentSize), yamlObject);
        return writer.ToString();
    }

    // Dictionary keys are not touched by YamlDotNet naming conventions, so keys are renamed (and sorted)
    // on the object tree itself. The "@" (attribute) and "#" (text, cdata, comments) prefixes are kept.
    private static object ShapeKeys(object node, KeyNamingConvention naming, bool sortKeys)
    {
        switch (node)
        {
            case Dictionary<string, object> map:
                {
                    var renamed = map.Select(kvp =>
                        new KeyValuePair<string, object>(RenameKey(kvp.Key, naming), ShapeKeys(kvp.Value, naming, sortKeys)));
                    if (sortKeys)
                    {
                        renamed = renamed.OrderBy(kvp => kvp.Key, StringComparer.Ordinal);
                    }

                    var result = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kvp in renamed)
                    {
                        result[kvp.Key] = kvp.Value;
                    }

                    return result;
                }

            case List<object> list:
                return list.Select(item => ShapeKeys(item, naming, sortKeys)).ToList();

            default:
                return node;
        }
    }

    private static string RenameKey(string key, KeyNamingConvention naming)
    {
        var prefix = key.Length > 0 && key[0] is '@' or '#' ? key[..1] : string.Empty;
        var name = key[prefix.Length..];
        var renamed = naming switch
        {
            KeyNamingConvention.CamelCase => KeyNaming.ToCamelCase(name),
            KeyNamingConvention.SnakeCase => KeyNaming.ToSnakeCase(name),
            KeyNamingConvention.KebabCase => KeyNaming.ToKebabCase(name),
            KeyNamingConvention.LowerCase => name.ToLowerInvariant(),
            _ => name
        };

        return prefix + renamed;
    }

    private static Dictionary<string, object> ConvertXmlElementWithRoot(XElement rootElement, bool convertValues,
        bool keepStringsForNumbers,
        bool preserveCData, bool includeComments)
    {
        var rootName = rootElement.Name.LocalName;
        var rootContent = ConvertXmlToObject(rootElement, convertValues, keepStringsForNumbers,
            preserveCData, includeComments);

        return new Dictionary<string, object>
        {
            [rootName] = rootContent
        };
    }

    private static object ConvertXmlToObject(XElement element, bool convertValues, bool keepStringsForNumbers,
        bool preserveCData, bool includeComments)
    {
        var result = new Dictionary<string, object>();

        foreach (var attr in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
        {
            var attrName = $"@{attr.Name.LocalName}";
            result[attrName] = ConvertValue(attr.Value, convertValues, keepStringsForNumbers);
        }

        if (includeComments)
        {
            var comments = element.Nodes().OfType<XComment>().ToList();
            if (comments.Count > 0)
            {
                var commentsList = comments.Select(c => c.Value.Trim()).ToList();
                result["#comments"] = commentsList;
            }
        }

        var cdataNode = element.Nodes().OfType<XCData>().FirstOrDefault();
        if (cdataNode != null && preserveCData)
        {
            result["#cdata"] = cdataNode.Value;

            if (!element.Elements().Any() &&
                !element.Nodes().OfType<XText>().Any(t => !string.IsNullOrWhiteSpace(t.Value)))
            {
                return result;
            }
        }

        if (!element.HasElements)
        {
            string? textValue = null;

            if (cdataNode == null || !preserveCData)
            {
                textValue = element.Nodes()
                    .OfType<XText>()
                    .Where(t => !string.IsNullOrWhiteSpace(t.Value))
                    .Select(t => t.Value.Trim())
                    .FirstOrDefault();
            }

            if (!string.IsNullOrEmpty(textValue))
            {
                if (result.Count > 0)
                {
                    result["#text"] = ConvertValue(textValue, convertValues, keepStringsForNumbers);
                }
                else
                {
                    return ConvertValue(textValue, convertValues, keepStringsForNumbers);
                }
            }

            return result;
        }

        var childGroups = element.Elements()
            .GroupBy(e => e.Name.LocalName)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var group in childGroups)
        {
            string name = group.Key;
            List<XElement> elements = group.Value;

            if (elements.Count == 1)
            {
                var childElement = elements[0];
                result[name] = ConvertXmlToObject(childElement, convertValues, keepStringsForNumbers,
                    preserveCData, includeComments);
            }
            else
            {
                var array = new List<object>();

                foreach (var childElement in elements)
                {
                    array.Add(ConvertXmlToObject(childElement, convertValues, keepStringsForNumbers,
                        preserveCData, includeComments));
                }

                result[name] = array;
            }
        }

        return result;
    }

    private static object ConvertValue(string value, bool convertValues, bool keepStringsForNumbers)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        value = value.Trim();

        if (!convertValues || keepStringsForNumbers)
        {
            return value;
        }

        var parsed = ValueParser.Parse(value, parseDates: false);
        if (parsed is not string)
        {
            return parsed;
        }

        return value;
    }
}
