using System.ComponentModel.DataAnnotations;

namespace FileConversionLibrary.Models;

/// <summary>Tabular CSV data: a header row and data rows.</summary>
public class CsvData
{
    /// <summary>The column names.</summary>
    [Required] public string[] Headers { get; set; } = Array.Empty<string>();

    /// <summary>The data rows; each row holds one value per header.</summary>
    [Required] public List<string[]> Rows { get; set; } = new List<string[]>();
}
