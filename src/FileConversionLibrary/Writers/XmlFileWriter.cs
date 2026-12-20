using System.Text;
using System.Xml;
using System.Xml.Linq;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Readers;

namespace FileConversionLibrary.Writers;

public class XmlFileWriter : IFileWriter<string>
{
    private readonly IExceptionHandler? _exceptionHandler;

    public XmlFileWriter(IExceptionHandler? exceptionHandler = null)
    {
        _exceptionHandler = exceptionHandler;
    }

    public async Task WriteAsync(string filePath, string data, object? options = null)
    {
        try
        {
            if (!Path.GetExtension(filePath).Equals(".xml", StringComparison.OrdinalIgnoreCase))
            {
                filePath = Path.ChangeExtension(filePath, ".xml");
            }

            bool useIndent = true;
            string indentChars = "  ";
            bool useTabs = false;
            bool expandEntities = false;

            if (options is Dictionary<string, object> optionsDict)
            {
                if (optionsDict.TryGetValue("useIndent", out var indent) && indent is bool indentValue)
                {
                    useIndent = indentValue;
                }

                if (optionsDict.TryGetValue("useTabs", out var tabs) && tabs is bool tabsValue && tabsValue)
                {
                    useTabs = true;
                    indentChars = "\t";
                }

                if (optionsDict.TryGetValue("indentSize", out var size) && size is int sizeValue && !useTabs)
                {
                    indentChars = new string(' ', sizeValue);
                }

                if (optionsDict.TryGetValue("expandEntities", out var expand) && expand is bool expandValue)
                {
                    expandEntities = expandValue;
                }
            }

            try
            {
                var doc = SafeXml.Parse(data, LoadOptions.None);

                var settings = new XmlWriterSettings
                {
                    Indent = useIndent,
                    IndentChars = indentChars,
                    NewLineChars = Environment.NewLine,
                    NewLineHandling = NewLineHandling.Replace,
                    Encoding = Encoding.UTF8,
                    CheckCharacters = true,
                    Async = true
                };

                var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None,
                    bufferSize: 4096, FileOptions.Asynchronous);
                await using (stream.ConfigureAwait(false))
                {
                    var writer = XmlWriter.Create(stream, settings);
                    await using (writer.ConfigureAwait(false))
                    {
                        await doc.SaveAsync(writer, CancellationToken.None).ConfigureAwait(false);
                    }
                }
            }
            catch (XmlException)
            {
                await WriteRawXmlAsync(filePath, data, useIndent, indentChars, expandEntities).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    private async Task WriteRawXmlAsync(string filePath, string xmlData, bool useIndent, string indentChars,
        bool expandEntities)
    {
        if (!xmlData.TrimStart().StartsWith("<?xml", StringComparison.Ordinal))
        {
            xmlData = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + xmlData;
        }

        await File.WriteAllTextAsync(filePath, xmlData, Encoding.UTF8).ConfigureAwait(false);

        _exceptionHandler?.Handle(new InvalidOperationException("Used raw XML writing due to parsing issues"));
    }
}
