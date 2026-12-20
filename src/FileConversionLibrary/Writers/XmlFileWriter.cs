using System.Text;
using System.Xml;
using System.Xml.Linq;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Readers;

namespace FileConversionLibrary.Writers;

/// <summary>
/// Writes XML output atomically: a temporary file replaces the target only when complete. A different extension is replaced with .xml.
/// Most callers should use <see cref="FileConverter"/>; this class is planned to become internal in 2.0.
/// </summary>
public class XmlFileWriter : IFileWriter<string>, ICancellableFileWriter<string>
{
    private readonly IExceptionHandler? _exceptionHandler;

    /// <summary>Creates the writer.</summary>
    /// <param name="exceptionHandler">Notified when writing fails, or <see langword="null"/>.</param>
    public XmlFileWriter(IExceptionHandler? exceptionHandler = null)
    {
        _exceptionHandler = exceptionHandler;
    }

    /// <inheritdoc/>
    public Task WriteAsync(string filePath, string data, object? options = null) =>
        WriteCoreAsync(filePath, data, options, CancellationToken.None);

    Task ICancellableFileWriter<string>.WriteAsync(string filePath, string data, object? options,
        CancellationToken cancellationToken) =>
        WriteCoreAsync(filePath, data, options, cancellationToken);

    private async Task WriteCoreAsync(string filePath, string data, object? options,
        CancellationToken cancellationToken)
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

                await AtomicFile.WriteAsync(filePath, async (stream, ct) =>
                {
                    var writer = XmlWriter.Create(stream, settings);
                    await using (writer.ConfigureAwait(false))
                    {
                        await doc.SaveAsync(writer, ct).ConfigureAwait(false);
                    }
                }, cancellationToken).ConfigureAwait(false);
            }
            catch (XmlException)
            {
                await WriteRawXmlAsync(filePath, data, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    // The converters always produce well-formed XML; this path only keeps hand-made input that the parser rejects.
    private static async Task WriteRawXmlAsync(string filePath, string xmlData, CancellationToken cancellationToken)
    {
        if (!xmlData.TrimStart().StartsWith("<?xml", StringComparison.Ordinal))
        {
            xmlData = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + xmlData;
        }

        await AtomicFile.WriteTextAsync(filePath, xmlData, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
    }
}
