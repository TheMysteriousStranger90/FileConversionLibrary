using System.Xml;
using System.Xml.Linq;

namespace FileConversionLibrary.Readers;

/// <summary>
/// The single entry point for parsing untrusted XML. DTD processing is prohibited and no external
/// resources are resolved, which blocks XXE and entity-expansion ("billion laughs") attacks.
/// </summary>
internal static class SafeXml
{
    internal static XmlReaderSettings CreateReaderSettings() => new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        Async = true,
        CloseInput = false
    };

    internal static async Task<XDocument> LoadFileAsync(string filePath, LoadOptions options,
        CancellationToken cancellationToken = default)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 4096, FileOptions.Asynchronous);
        using var reader = XmlReader.Create(stream, CreateReaderSettings());
        return await XDocument.LoadAsync(reader, options, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<XDocument> LoadAsync(Stream stream, LoadOptions options,
        CancellationToken cancellationToken = default)
    {
        using var reader = XmlReader.Create(stream, CreateReaderSettings());
        return await XDocument.LoadAsync(reader, options, cancellationToken).ConfigureAwait(false);
    }

    internal static XDocument Parse(string xml, LoadOptions options)
    {
        using var stringReader = new StringReader(xml);
        using var reader = XmlReader.Create(stringReader, CreateReaderSettings());
        return XDocument.Load(reader, options);
    }

    // A document that declares a DTD is rejected outright: the lenient fallback parser must never
    // be used to "recover" content that the secure parser refused.
    internal static bool DeclaresDocumentType(string xml) =>
        xml.Contains("<!DOCTYPE", StringComparison.OrdinalIgnoreCase);
}
