using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;

namespace FileConversionLibrary.Converters.Internal;

/// <summary>
/// Puts a WordprocessingML tree into the element order the Office Open XML schema (ECMA-376 Part 1) requires.
/// The OpenXml SDK constructors append children in argument order, so building properties in a readable
/// order produces documents that Word has to "repair" and strict readers reject. Converters build freely
/// and call <see cref="Normalize"/> once before saving.
/// </summary>
internal static class WordSchemaNormalizer
{
    private static readonly string[] RunPropertiesOrder =
    [
        "rStyle", "rFonts", "b", "bCs", "i", "iCs", "caps", "smallCaps", "strike", "dstrike", "outline", "shadow",
        "emboss", "imprint", "noProof", "snapToGrid", "vanish", "webHidden", "color", "spacing", "w", "kern",
        "position", "sz", "szCs", "highlight", "u", "effect", "bdr", "shd", "fitText", "vertAlign", "rtl", "cs",
        "em", "lang", "eastAsianLayout", "specVanish", "oMath"
    ];

    private static readonly string[] ParagraphPropertiesOrder =
    [
        "pStyle", "keepNext", "keepLines", "pageBreakBefore", "framePr", "widowControl", "numPr",
        "suppressLineNumbers", "pBdr", "shd", "tabs", "suppressAutoHyphens", "kinsoku", "wordWrap",
        "overflowPunct", "topLinePunct", "autoSpaceDE", "autoSpaceDN", "bidi", "adjustRightInd", "snapToGrid",
        "spacing", "ind", "contextualSpacing", "mirrorIndents", "suppressOverlap", "jc", "textDirection",
        "textAlignment", "textboxTightWrap", "outlineLvl", "divId", "cnfStyle", "rPr", "sectPr", "pPrChange"
    ];

    private static readonly string[] TablePropertiesOrder =
    [
        "tblStyle", "tblpPr", "tblOverlap", "bidiVisual", "tblStyleRowBandSize", "tblStyleColBandSize", "tblW",
        "jc", "tblCellSpacing", "tblInd", "tblBorders", "shd", "tblLayout", "tblCellMar", "tblLook", "tblCaption",
        "tblDescription"
    ];

    private static readonly string[] TableBordersOrder =
        ["top", "left", "start", "bottom", "right", "end", "insideH", "insideV"];

    private static readonly string[] TableCellPropertiesOrder =
    [
        "cnfStyle", "tcW", "gridSpan", "hMerge", "vMerge", "tcBorders", "shd", "noWrap", "tcMar", "textDirection",
        "tcFitText", "vAlign", "hideMark"
    ];

    private static readonly string[] StyleOrder =
    [
        "name", "aliases", "basedOn", "next", "link", "autoRedefine", "hidden", "uiPriority", "semiHidden",
        "unhideWhenUsed", "qFormat", "locked", "personal", "personalCompose", "personalReply", "rsid", "pPr", "rPr",
        "tblPr", "trPr", "tcPr", "tblStylePr"
    ];

    private static readonly Dictionary<string, string[]> OrderByParent = new(StringComparer.Ordinal)
    {
        ["rPr"] = RunPropertiesOrder,
        ["pPr"] = ParagraphPropertiesOrder,
        ["tblPr"] = TablePropertiesOrder,
        ["tblBorders"] = TableBordersOrder,
        ["tcPr"] = TableCellPropertiesOrder,
        ["style"] = StyleOrder
    };

    /// <summary>Reorders schema-ordered children and adds the mandatory table grid, in place.</summary>
    internal static void Normalize(OpenXmlElement root)
    {
        foreach (var element in root.Descendants().Where(e => OrderByParent.ContainsKey(e.LocalName)).ToList())
        {
            Reorder(element, OrderByParent[element.LocalName]);
        }

        foreach (var table in root.Descendants<Table>().ToList())
        {
            EnsureTableGrid(table);
        }
    }

    private static void Reorder(OpenXmlElement element, string[] order)
    {
        var children = element.ChildElements.ToList();
        var sorted = children
            .Select((child, index) => (child, index, rank: Rank(order, child.LocalName)))
            .OrderBy(x => x.rank)
            .ThenBy(x => x.index)
            .Select(x => x.child)
            .ToList();

        if (sorted.SequenceEqual(children))
        {
            return;
        }

        element.RemoveAllChildren();
        foreach (var child in sorted)
        {
            element.AppendChild(child);
        }
    }

    private static int Rank(string[] order, string localName)
    {
        var index = Array.IndexOf(order, localName);
        return index < 0 ? order.Length : index;
    }

    // CT_Tbl requires tblPr, then tblGrid (one gridCol per column), then the rows.
    private static void EnsureTableGrid(Table table)
    {
        if (table.GetFirstChild<TableGrid>() != null)
        {
            return;
        }

        var columns = table.Elements<TableRow>()
            .Select(row => row.Elements<TableCell>().Count())
            .DefaultIfEmpty(1)
            .Max();

        var grid = new TableGrid(Enumerable.Range(0, Math.Max(columns, 1)).Select(_ => new GridColumn()));
        var properties = table.GetFirstChild<TableProperties>();
        if (properties != null)
        {
            properties.InsertAfterSelf(grid);
        }
        else
        {
            table.PrependChild(grid);
        }
    }
}
