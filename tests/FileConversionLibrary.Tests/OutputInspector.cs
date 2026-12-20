using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using iTextSharp.text.pdf;
using iTextSharp.text.pdf.parser;

namespace FileConversionLibrary.Tests;

/// <summary>Opens produced PDF and Word documents so tests assert on their content, not on raw bytes.</summary>
internal static class OutputInspector
{
    internal static string PdfText(byte[] pdf)
    {
        var reader = new PdfReader(pdf);
        try
        {
            return string.Join("\n", Enumerable.Range(1, reader.NumberOfPages)
                .Select(page => PdfTextExtractor.GetTextFromPage(reader, page)));
        }
        finally
        {
            reader.Close();
        }
    }

    internal static (float Width, float Height) PdfPageSize(byte[] pdf)
    {
        var reader = new PdfReader(pdf);
        try
        {
            var size = reader.GetPageSizeWithRotation(1);
            return (size.Width, size.Height);
        }
        finally
        {
            reader.Close();
        }
    }

    internal static IReadOnlyList<string> PdfFontNames(byte[] pdf)
    {
        var reader = new PdfReader(pdf);
        try
        {
            var fonts = reader.GetPageN(1).GetAsDict(PdfName.RESOURCES)?.GetAsDict(PdfName.FONT);
            if (fonts == null)
            {
                return [];
            }

            return fonts.Keys
                .Select(key => fonts.GetAsDict(key)?.GetAsName(PdfName.BASEFONT)?.ToString().TrimStart('/'))
                .OfType<string>()
                .ToList();
        }
        finally
        {
            reader.Close();
        }
    }

    internal static T WithWordBody<T>(byte[] docx, Func<Body, T> inspect)
    {
        using var stream = new MemoryStream(docx);
        using var document = WordprocessingDocument.Open(stream, false);
        return inspect(document.MainDocumentPart!.Document!.Body!);
    }

    internal static string WordText(byte[] docx) =>
        WithWordBody(docx, body => string.Join("\n", body.Descendants<Paragraph>().Select(p => p.InnerText)));
}
