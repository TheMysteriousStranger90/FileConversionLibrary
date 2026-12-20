using System.ComponentModel.DataAnnotations;
using System.Xml.Linq;

namespace FileConversionLibrary.Models;

/// <summary>An XML document plus, for table output, a flattened view of its repeating records.</summary>
public class XmlData
{
    /// <summary>The XML document; tree conversions (JSON, YAML, CSV) read it directly.</summary>
    public XDocument Document { get; set; } = new XDocument();

    /// <summary>Column names of the flattened records (attributes are prefixed with "attr_").</summary>
    [Obsolete(
        "Consider using Document property for better XML handling. This property is maintained for backward compatibility.")]
    public string[] Headers { get; set; } = Array.Empty<string>();

    /// <summary>Values of the flattened records, one value per header.</summary>
    [Obsolete(
        "Consider using Document property for better XML handling. This property is maintained for backward compatibility.")]
    public List<string[]> Rows { get; set; } = new List<string[]>();

    /// <summary>Local name of the root element.</summary>
    [Required] public string RootElementName { get; set; } = string.Empty;

    /// <summary>Version from the XML declaration. Default: "1.0".</summary>
    [Required] public string XmlVersion { get; set; } = "1.0";

    /// <summary>Encoding from the XML declaration. Default: "UTF-8".</summary>
    [Required] public string Encoding { get; set; } = "UTF-8";
}
