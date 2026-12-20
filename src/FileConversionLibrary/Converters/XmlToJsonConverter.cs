using System.Xml.Linq;
using FileConversionLibrary.Converters.Internal;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Formatting = Newtonsoft.Json.Formatting;

namespace FileConversionLibrary.Converters;

/// <summary>
/// Converts XML data to JSON. Most callers should use <see cref="FileConverter"/>; this class is planned to
/// become internal in 2.0.
/// </summary>
public class XmlToJsonConverter : IConverter<XmlData, string>
{
    private const string CDataMarkerProperty = "@__isCdata";

    /// <summary>Converts <paramref name="input"/> to JSON.</summary>
    /// <param name="input">The XML data: the <see cref="Models.XmlData.Document"/> and, for table output, the parsed headers and rows.</param>
    /// <param name="options">
    /// Option bag keyed by camelCase names, as <see cref="Converters.InMemoryConverter"/> builds it from
    /// <see cref="Models.Options.JsonConversionOptions"/>; <see langword="null"/> uses the defaults.
    /// </param>
    /// <returns>The JSON text.</returns>
    /// <exception cref="ArgumentException"><paramref name="input"/> is invalid or an option value is not recognized.</exception>
    public string Convert(XmlData input, object? options = null)
    {
        if (input?.Document == null)
        {
            throw new ArgumentException("Invalid XML data or missing XDocument");
        }

        bool useIndentation = true;
        bool convertValues = true;
        bool removeWhitespace = true;
        bool preserveCData = true;

        if (options is Dictionary<string, object> optionsDict)
        {
            if (optionsDict.TryGetValue("useIndentation", out var indent) && indent is bool indentValue)
            {
                useIndentation = indentValue;
            }

            if (optionsDict.TryGetValue("convertValues", out var convert) && convert is bool convertValue)
            {
                convertValues = convertValue;
            }

            if (optionsDict.TryGetValue("removeWhitespace", out var remove) && remove is bool removeValue)
            {
                removeWhitespace = removeValue;
            }

            if (optionsDict.TryGetValue("preserveCData", out var preserve) && preserve is bool preserveValue)
            {
                preserveCData = preserveValue;
            }
        }

        var docToConvert = new XDocument(input.Document);

        if (preserveCData)
        {
            PreserveCDataSections(docToConvert.Root);
        }

        if (removeWhitespace)
        {
            if (docToConvert.Root != null) RemoveWhitespaceNodes(docToConvert.Root);
        }

        string json = JsonConvert.SerializeXNode(docToConvert.Root,
            Formatting.Indented,
            omitRootObject: false);

        if (convertValues || removeWhitespace || preserveCData)
        {
            JObject jsonObj = JObject.Parse(json);

            if (removeWhitespace)
            {
                RemoveWhitespaceTextNodes(jsonObj);
            }

            if (convertValues)
            {
                ConvertStringValues(jsonObj);
            }

            // The CDATA marker only guides value conversion; it must never reach the output.
            RemoveCDataMarkers(jsonObj);

            json = jsonObj.ToString(useIndentation ? Formatting.Indented : Formatting.None);
        }

        return json;
    }

    private static void PreserveCDataSections(XElement? element)
    {
        if (element == null) return;

        if (element.Nodes().OfType<XCData>().Any())
        {
            element.SetAttributeValue("__isCdata", "true");
        }

        foreach (var child in element.Elements())
        {
            PreserveCDataSections(child);
        }
    }

    private static void RemoveWhitespaceNodes(XElement element)
    {
        var nodesToRemove = element.Nodes()
            .OfType<XText>()
            .Where(t => string.IsNullOrWhiteSpace(t.Value))
            .ToList();

        foreach (var node in nodesToRemove)
        {
            node.Remove();
        }

        foreach (var child in element.Elements())
        {
            RemoveWhitespaceNodes(child);
        }
    }

    private static void RemoveWhitespaceTextNodes(JToken token)
    {
        if (token is JObject obj)
        {
            var textProps = obj.Properties()
                .Where(p => p.Name == "#text")
                .ToList();

            foreach (var prop in textProps)
            {
                if (prop.Value is JArray textArray)
                {
                    bool onlyWhitespace = true;

                    foreach (var item in textArray)
                    {
                        if (item is JValue val && val.Type == JTokenType.String)
                        {
                            string? text = val.Value<string>();
                            if (!string.IsNullOrWhiteSpace(text))
                            {
                                onlyWhitespace = false;
                                break;
                            }
                        }
                        else
                        {
                            onlyWhitespace = false;
                            break;
                        }
                    }

                    if (onlyWhitespace)
                    {
                        prop.Remove();
                    }
                }
                else if (prop.Value is JValue val && val.Type == JTokenType.String)
                {
                    string? text = val.Value<string>();
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        prop.Remove();
                    }
                }
            }

            foreach (var property in obj.Properties().ToList())
            {
                RemoveWhitespaceTextNodes(property.Value);
            }
        }
        else if (token is JArray array)
        {
            foreach (var item in array)
            {
                RemoveWhitespaceTextNodes(item);
            }
        }
    }

    private static void RemoveCDataMarkers(JToken token)
    {
        if (token is JObject obj)
        {
            obj.Remove(CDataMarkerProperty);
            foreach (var property in obj.Properties().ToList())
            {
                RemoveCDataMarkers(property.Value);
            }
        }
        else if (token is JArray array)
        {
            foreach (var item in array)
            {
                RemoveCDataMarkers(item);
            }
        }
    }

    private static void ConvertStringValues(JToken token)
    {
        if (token is JObject obj)
        {
            if (obj.TryGetValue(CDataMarkerProperty, out var cdataFlag) &&
                cdataFlag.Type == JTokenType.String &&
                cdataFlag.Value<string>() == "true")
            {
                obj.Remove(CDataMarkerProperty);
                return;
            }

            foreach (var property in obj.Properties().ToList())
            {
                if (property.Value is JValue jValue && jValue.Type == JTokenType.String)
                {
                    string? strValue = jValue.Value<string>();

                    property.Value = ValueParser.Parse(strValue ?? string.Empty, parseDates: false) switch
                    {
                        int intValue => intValue,
                        long longValue => longValue,
                        double doubleValue => doubleValue,
                        bool boolValue => boolValue,
                        _ => property.Value
                    };
                }
                else
                {
                    ConvertStringValues(property.Value);
                }
            }
        }
        else if (token is JArray jArray)
        {
            foreach (var item in jArray)
            {
                ConvertStringValues(item);
            }
        }
    }
}
