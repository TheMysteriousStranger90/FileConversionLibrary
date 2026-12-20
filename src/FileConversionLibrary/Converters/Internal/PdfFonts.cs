using System.Text;
using iTextSharp.text.pdf;

namespace FileConversionLibrary.Converters.Internal;

/// <summary>Loads the custom font set through <c>PdfConversionOptions.FontPath</c>.</summary>
internal static class PdfFonts
{
    // iTextSharp 5 is a .NET Framework library: reading TrueType name tables asks for the "windows-1252" encoding,
    // which .NET (Core) only provides through the code-pages provider. Registering it is process-wide but additive
    // (it only makes more encodings available), and the static constructor runs once, thread-safely, and only when
    // a custom font is actually used.
    static PdfFonts() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>
    /// Returns the embedded Unicode (Identity-H) font from the "fontPath" option, or <see langword="null"/> when the
    /// option is not set, so the converter keeps its standard font.
    /// </summary>
    /// <exception cref="ArgumentException">The option names a file that does not exist.</exception>
    internal static BaseFont? FromOptions(IReadOnlyDictionary<string, object>? options)
    {
        if (options == null || !options.TryGetValue("fontPath", out var raw) || raw is not string fontPath ||
            string.IsNullOrWhiteSpace(fontPath))
        {
            return null;
        }

        // A .ttc collection is addressed as "fonts.ttc,1"; the index is not part of the file name.
        var filePath = fontPath;
        var commaIndex = fontPath.LastIndexOf(',');
        if (commaIndex > 0 && fontPath[..commaIndex].EndsWith(".ttc", StringComparison.OrdinalIgnoreCase))
        {
            filePath = fontPath[..commaIndex];
        }

        if (!File.Exists(filePath))
        {
            throw new ArgumentException($"The font file '{filePath}' set in the 'fontPath' option does not exist.",
                nameof(options));
        }

        return BaseFont.CreateFont(fontPath, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
    }
}
