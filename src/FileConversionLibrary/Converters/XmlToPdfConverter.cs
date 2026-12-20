using System.Globalization;
using System.Xml.Linq;
using FileConversionLibrary.Converters.Internal;
using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models;
using iTextSharp.text;
using iTextSharp.text.pdf;

namespace FileConversionLibrary.Converters;

/// <summary>
/// Converts XML data to PDF. Most callers should use <see cref="FileConverter"/>; this class is planned to
/// become internal in 2.0.
/// </summary>
public class XmlToPdfConverter : IConverter<XmlData, byte[]>
{
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates a converter that stamps "generated" times with the system clock (UTC).</summary>
    public XmlToPdfConverter()
        : this(TimeProvider.System)
    {
    }

    internal XmlToPdfConverter(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    /// <summary>Converts <paramref name="input"/> to PDF.</summary>
    /// <param name="input">The XML data: the <see cref="Models.XmlData.Document"/> and, for table output, the parsed headers and rows.</param>
    /// <param name="options">
    /// Option bag keyed by camelCase names, as <see cref="Converters.InMemoryConverter"/> builds it from
    /// <see cref="Models.Options.PdfConversionOptions"/>; <see langword="null"/> uses the defaults.
    /// </param>
    /// <returns>The PDF document bytes.</returns>
    /// <exception cref="ArgumentException"><paramref name="input"/> is invalid or an option value is not recognized.</exception>
    public byte[] Convert(XmlData input, object? options = null)
    {
        if (input?.Document == null)
        {
            throw new ArgumentException("Invalid XML data");
        }

        float fontSize = 10f;
        bool addBorders = true;
        bool alternateRowColors = false;
        bool hierarchicalView = false;
        BaseColor headerBackgroundColor = BaseColor.LIGHT_GRAY;
        float tablePadding = 5f;
        float[]? columnWidths = null;
        bool includeCData = true;
        bool includeComments = false;
        string? title = null;
        bool includeTimestamp = false;
        bool includeRowNumbers = false;
        bool landscapeOrientation = false;
        string? fontFamily = null;

        if (options is Dictionary<string, object> optionsDict)
        {
            // Title and timestamp were never shown by XML to PDF before 1.9, so they need an explicit request.
            title = OptionReader.GetExplicitString(optionsDict, "title");
            includeTimestamp = OptionReader.IsExplicitlyTrue(optionsDict, "includeTimestamp");

            if (optionsDict.TryGetValue("includeRowNumbers", out var rowNums) && rowNums is bool rowNumsValue)
            {
                includeRowNumbers = rowNumsValue;
            }

            if (optionsDict.TryGetValue("landscapeOrientation", out var landscape) && landscape is bool landscapeValue)
            {
                landscapeOrientation = landscapeValue;
            }

            if (optionsDict.TryGetValue("fontFamily", out var family) && family is string familyValue &&
                !familyValue.Equals(FontFactory.HELVETICA, StringComparison.OrdinalIgnoreCase))
            {
                fontFamily = familyValue;
            }

            if (optionsDict.TryGetValue("fontSize", out var size) && size is float sizeValue)
            {
                fontSize = sizeValue;
            }

            if (optionsDict.TryGetValue("addBorders", out var borders) && borders is bool bordersValue)
            {
                addBorders = bordersValue;
            }

            if (optionsDict.TryGetValue("alternateRowColors", out var alternate) && alternate is bool alternateValue)
            {
                alternateRowColors = alternateValue;
            }

            if (optionsDict.TryGetValue("headerBackgroundColor", out var headerColor) && headerColor is BaseColor color)
            {
                headerBackgroundColor = color;
            }

            if (optionsDict.TryGetValue("hierarchicalView", out var hierarchical) &&
                hierarchical is bool hierarchicalValue)
            {
                hierarchicalView = hierarchicalValue;
            }

            if (optionsDict.TryGetValue("tablePadding", out var padding) && padding is float paddingValue)
            {
                tablePadding = paddingValue;
            }

            if (optionsDict.TryGetValue("columnWidths", out var widths) && widths is float[] widthsArray)
            {
                columnWidths = widthsArray;
            }

            if (optionsDict.TryGetValue("includeCData", out var cdata) && cdata is bool cdataValue)
            {
                includeCData = cdataValue;
            }

            if (optionsDict.TryGetValue("includeComments", out var comments) && comments is bool commentsValue)
            {
                includeComments = commentsValue;
            }
        }

        // Resolved before any output is produced, so a wrong path fails fast as a bad argument.
        var customFont = PdfFonts.FromOptions(options as IReadOnlyDictionary<string, object>);

        using (var memoryStream = new MemoryStream())
        {
            var document = new Document(landscapeOrientation ? PageSize.A4.Rotate() : PageSize.A4, 50, 50, 50, 50);
            var writer = PdfWriter.GetInstance(document, memoryStream);

            writer.SetPdfVersion(PdfWriter.PDF_VERSION_1_7);
            writer.SetFullCompression();

            document.Open();

            document.AddTitle(string.IsNullOrEmpty(title) ? "XML Data Export" : title);
            document.AddCreationDate();
            document.AddCreator("FileConversionLibrary");

            // A custom font (FontPath) replaces every standard font, so no text falls back to a font without its glyphs.
            var font = customFont != null ? new Font(customFont, fontSize)
                : fontFamily == null ? FontFactory.GetFont(FontFactory.HELVETICA, fontSize)
                : FontFactory.GetFont(fontFamily, fontSize);
            var headerFont = customFont != null ? new Font(customFont, fontSize, Font.BOLD)
                : fontFamily == null ? FontFactory.GetFont(FontFactory.HELVETICA_BOLD, fontSize)
                : FontFactory.GetFont(fontFamily, fontSize, Font.BOLD);
            var titleFont = customFont != null ? new Font(customFont, fontSize + 6, Font.BOLD)
                : fontFamily == null ? FontFactory.GetFont(FontFactory.HELVETICA_BOLD, fontSize + 6)
                : FontFactory.GetFont(fontFamily, fontSize + 6, Font.BOLD);
            var cdataFont = customFont != null ? new Font(customFont, fontSize - 0.5f)
                : FontFactory.GetFont(FontFactory.COURIER, fontSize - 0.5f);
            var commentFont = customFont != null ? new Font(customFont, fontSize - 0.5f, Font.ITALIC)
                : FontFactory.GetFont(FontFactory.HELVETICA_OBLIQUE, fontSize - 0.5f);
            var elementFont = customFont != null ? new Font(customFont, fontSize, Font.BOLD)
                : FontFactory.GetFont(FontFactory.HELVETICA_BOLD, fontSize);
            var attributeFont = customFont != null ? new Font(customFont, fontSize - 0.5f, Font.ITALIC)
                : FontFactory.GetFont(FontFactory.HELVETICA_OBLIQUE, fontSize - 0.5f);

            if (!string.IsNullOrEmpty(title))
            {
                document.Add(new Paragraph(title, titleFont)
                {
                    Alignment = Element.ALIGN_CENTER,
                    SpacingAfter = 20f
                });
            }

            if (includeTimestamp)
            {
                document.Add(new Paragraph(GeneratedTimestamp.ForDocument(_timeProvider), font)
                {
                    Alignment = Element.ALIGN_CENTER,
                    SpacingAfter = 15f
                });
            }

            if (hierarchicalView && input.Document?.Root != null)
            {
                var structureHeading = new Paragraph("XML Document Structure",
                    FontFactory.GetFont(FontFactory.HELVETICA_BOLD, fontSize + 4));
                structureHeading.Alignment = Element.ALIGN_CENTER;
                structureHeading.SpacingAfter = 20f;
                document.Add(structureHeading);

                AddHierarchicalContent(document, input.Document.Root, font, elementFont, attributeFont, cdataFont,
                    commentFont, includeCData, includeComments);
            }
            else if (input.Headers != null && input.Rows != null && input.Headers.Length > 0)
            {
                var columnCount = input.Headers.Length + (includeRowNumbers ? 1 : 0);
                var table = new PdfPTable(columnCount);
                table.WidthPercentage = 100;
                table.DefaultCell.Padding = tablePadding;

                if (columnWidths != null && columnWidths.Length == columnCount)
                {
                    table.SetWidths(columnWidths);
                }

                if (!addBorders)
                {
                    table.DefaultCell.Border = Rectangle.NO_BORDER;
                }

                var headers = includeRowNumbers ? input.Headers.Prepend("Row #") : input.Headers;
                foreach (var header in headers)
                {
                    var cell = new PdfPCell(new Phrase(header, headerFont));
                    cell.BackgroundColor = headerBackgroundColor;
                    cell.HorizontalAlignment = Element.ALIGN_CENTER;
                    cell.VerticalAlignment = Element.ALIGN_MIDDLE;
                    cell.Padding = tablePadding;

                    if (!addBorders)
                    {
                        cell.Border = Rectangle.NO_BORDER;
                    }

                    table.AddCell(cell);
                }

                for (int i = 0; i < input.Rows.Count; i++)
                {
                    var row = input.Rows[i];

                    BaseColor? rowBackground = null;
                    if (alternateRowColors && i % 2 == 1)
                    {
                        rowBackground = new BaseColor(240, 240, 240);
                    }

                    if (includeRowNumbers)
                    {
                        var numberCell = new PdfPCell(new Phrase((i + 1).ToString(CultureInfo.InvariantCulture), font))
                        {
                            HorizontalAlignment = Element.ALIGN_CENTER,
                            VerticalAlignment = Element.ALIGN_MIDDLE,
                            Padding = tablePadding
                        };

                        if (rowBackground != null)
                        {
                            numberCell.BackgroundColor = rowBackground;
                        }

                        if (!addBorders)
                        {
                            numberCell.Border = Rectangle.NO_BORDER;
                        }

                        table.AddCell(numberCell);
                    }

                    for (int j = 0; j < row.Length && j < input.Headers.Length; j++)
                    {
                        var cellText = row[j] ?? string.Empty;
                        var cell = new PdfPCell(new Phrase(cellText, font));

                        if (rowBackground != null)
                        {
                            cell.BackgroundColor = rowBackground;
                        }

                        if (!addBorders)
                        {
                            cell.Border = Rectangle.NO_BORDER;
                        }

                        cell.HorizontalAlignment = Element.ALIGN_LEFT;
                        cell.VerticalAlignment = Element.ALIGN_MIDDLE;
                        cell.Padding = tablePadding;

                        table.AddCell(cell);
                    }
                }

                document.Add(table);
            }
            else
            {
                document.Add(new Paragraph("XML Structure (Hierarchical View):", headerFont));
                document.Add(new Paragraph(" "));

                if (input.Document?.Root != null)
                {
                    AddHierarchicalContent(document, input.Document.Root, font, elementFont, attributeFont, cdataFont,
                        commentFont, includeCData, includeComments);
                }
                else
                {
                    document.Add(new Paragraph("No valid XML structure found.", font));
                }
            }

            document.Close();

            return memoryStream.ToArray();
        }
    }

    private static void AddHierarchicalContent(Document document, XElement element, Font font, Font elementFont,
        Font attributeFont, Font cdataFont, Font commentFont, bool includeCData, bool includeComments, int level = 0)
    {
        string indent = new string(' ', level * 4);

        var elementNameParagraph = new Paragraph($"{indent}{element.Name.LocalName}", elementFont);
        elementNameParagraph.SpacingBefore = level == 0 ? 0 : 5f;
        document.Add(elementNameParagraph);

        if (element.Attributes().Any())
        {
            foreach (var attr in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                document.Add(new Paragraph($"{indent}  @{attr.Name.LocalName}: {attr.Value}", attributeFont));
            }
        }

        if (includeComments)
        {
            var comments = element.Nodes().OfType<XComment>().ToList();
            foreach (var comment in comments)
            {
                document.Add(new Paragraph($"{indent}  <!-- {comment.Value} -->", commentFont));
            }
        }

        var textValue = element.Nodes().OfType<XText>()
            .Where(t => !string.IsNullOrWhiteSpace(t.Value))
            .Select(t => t.Value.Trim())
            .FirstOrDefault();

        if (!string.IsNullOrEmpty(textValue))
        {
            if (textValue.Length > 100)
            {
                textValue = string.Concat(textValue.AsSpan(0, 97), "...");
            }

            document.Add(new Paragraph($"{indent}  Value: {textValue}", font));
        }

        if (includeCData)
        {
            var cdataValue = element.Nodes().OfType<XCData>()
                .Select(c => c.Value.Trim())
                .FirstOrDefault();

            if (!string.IsNullOrEmpty(cdataValue))
            {
                var cdataText = $"{indent}  CDATA:";
                document.Add(new Paragraph(cdataText, font));

                var cdataLines = cdataValue.Split('\n');
                foreach (var line in cdataLines)
                {
                    var trimmedLine = line.TrimStart();
                    document.Add(new Paragraph($"{indent}    {trimmedLine}", cdataFont));
                }
            }
        }

        foreach (var child in element.Elements())
        {
            AddHierarchicalContent(document, child, font, elementFont, attributeFont, cdataFont, commentFont,
                includeCData, includeComments, level + 1);
        }
    }
}
