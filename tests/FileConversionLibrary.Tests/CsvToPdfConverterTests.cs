using FileConversionLibrary.Converters;
using FileConversionLibrary.Models;

namespace FileConversionLibrary.Tests;

public class CsvToPdfConverterTests
{
    private CsvToPdfConverter _converter = null!;
    private CsvData _simpleCsvData = null!;
    public CsvToPdfConverterTests()
    {
        _converter = new CsvToPdfConverter();

        _simpleCsvData = new CsvData
        {
            Headers = ["Name", "Age", "City"],
            Rows =
            [
                ["Alice", "28", "London"],
                ["Bob", "35", "Paris"],
                ["Carol", "22", "Berlin"]
            ]
        };
    }

    // ---- Argument guards ----

    [Fact]
    public void Convert_NullInput_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => _converter.Convert(null!));
    }

    [Fact]
    public void Convert_EmptyHeaders_ThrowsArgumentException()
    {
        var data = new CsvData { Headers = [], Rows = [] };
        Assert.Throws<ArgumentException>(() => _converter.Convert(data));
    }

    // ---- Default behaviour ----

    [Fact]
    public void Convert_DefaultOptions_ReturnsByteArray()
    {
        var result = _converter.Convert(_simpleCsvData);
        Assert.NotNull(result);
        Assert.NotEmpty(result);
    }

    [Fact]
    public void Convert_DefaultOptions_StartsWithPdfMagicBytes()
    {
        var result = _converter.Convert(_simpleCsvData);
        // PDF magic bytes: %PDF (0x25 0x50 0x44 0x46)
        Assert.Equal(0x25, result[0]);
        Assert.Equal(0x50, result[1]);
        Assert.Equal(0x44, result[2]);
        Assert.Equal(0x46, result[3]);
    }

    [Fact]
    public void Convert_DefaultOptions_ProducesValidPdf()
    {
        var result = _converter.Convert(_simpleCsvData);
        Assert.Null(Record.Exception(() =>
        {
            var reader = new iTextSharp.text.pdf.PdfReader(result);
            reader.Close();
        }));
    }

    [Fact]
    public void Convert_DefaultOptions_HasAtLeastOnePage()
    {
        var result = _converter.Convert(_simpleCsvData);
        var reader = new iTextSharp.text.pdf.PdfReader(result);
        try
        {
            Assert.True(reader.NumberOfPages >= 1, $"Expected {reader.NumberOfPages} >= 1");
        }
        finally
        {
            reader.Close();
        }
    }

    // ---- Orientation ----

    [Fact]
    public void Convert_LandscapeOrientationTrue_PageIsWiderThanTall()
    {
        var opts = new Dictionary<string, object> { ["landscapeOrientation"] = true };
        var result = _converter.Convert(_simpleCsvData, opts);
        var reader = new iTextSharp.text.pdf.PdfReader(result);
        try
        {
            var pageSize = reader.GetPageSizeWithRotation(1);
            Assert.True(pageSize.Width > pageSize.Height, $"Expected {pageSize.Width} > {pageSize.Height}");
        }
        finally
        {
            reader.Close();
        }
    }

    [Fact]
    public void Convert_DefaultOrientation_PageIsTallerThanWide()
    {
        var result = _converter.Convert(_simpleCsvData);
        var reader = new iTextSharp.text.pdf.PdfReader(result);
        try
        {
            var pageSize = reader.GetPageSizeWithRotation(1);
            Assert.True(pageSize.Height > pageSize.Width, $"Expected {pageSize.Height} > {pageSize.Width}");
        }
        finally
        {
            reader.Close();
        }
    }

    // ---- Options ----

    [Fact]
    public void Convert_CustomTitle_ProducesValidPdf()
    {
        var opts = new Dictionary<string, object> { ["title"] = "My Report" };
        var result = _converter.Convert(_simpleCsvData, opts);
        var reader = new iTextSharp.text.pdf.PdfReader(result);
        try
        {
            Assert.True(reader.NumberOfPages >= 1, $"Expected {reader.NumberOfPages} >= 1");
        }
        finally
        {
            reader.Close();
        }
    }

    [Fact]
    public void Convert_AddBordersFalse_ProducesValidPdf()
    {
        var opts = new Dictionary<string, object> { ["addBorders"] = false };
        var result = _converter.Convert(_simpleCsvData, opts);
        Assert.Null(Record.Exception(() =>
        {
            var reader = new iTextSharp.text.pdf.PdfReader(result);
            reader.Close();
        }));
    }

    [Fact]
    public void Convert_AlternateRowColorsTrue_ProducesValidPdf()
    {
        var opts = new Dictionary<string, object> { ["alternateRowColors"] = true };
        var result = _converter.Convert(_simpleCsvData, opts);
        Assert.Null(Record.Exception(() =>
        {
            var reader = new iTextSharp.text.pdf.PdfReader(result);
            reader.Close();
        }));
    }

    [Fact]
    public void Convert_IncludeRowNumbersTrue_ProducesValidPdf()
    {
        var opts = new Dictionary<string, object> { ["includeRowNumbers"] = true };
        var result = _converter.Convert(_simpleCsvData, opts);
        Assert.Null(Record.Exception(() =>
        {
            var reader = new iTextSharp.text.pdf.PdfReader(result);
            reader.Close();
        }));
    }

    // ---- Empty rows ----

    [Fact]
    public void Convert_NoRows_ProducesValidPdf()
    {
        var data = new CsvData { Headers = ["A", "B"], Rows = [] };
        var result = _converter.Convert(data);
        Assert.Null(Record.Exception(() =>
        {
            var reader = new iTextSharp.text.pdf.PdfReader(result);
            reader.Close();
        }));
    }
}
