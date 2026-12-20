using System.Text.Json;
using FileConversionLibrary.Converters;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Tests;

public class CsvToJsonConverterTests
{
    private CsvToJsonConverter _converter = null!;
    private CsvData _simpleCsvData = null!;
    private CsvData _typedCsvData = null!;
    public CsvToJsonConverterTests()
    {
        _converter = new CsvToJsonConverter();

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

        _typedCsvData = new CsvData
        {
            Headers = ["ID", "Price", "InStock", "Notes"],
            Rows =
            [
                ["1", "19.99", "true", "good"],
                ["2", "5.50", "false", ""]
            ]
        };
    }

    // ---- Null / argument guard ----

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
    public void Convert_DefaultOptions_ProducesValidJson()
    {
        var result = _converter.Convert(_simpleCsvData);
        Assert.Null(Record.Exception(() => JsonDocument.Parse(result)));
    }

    [Fact]
    public void Convert_DefaultOptions_ReturnsArray()
    {
        var result = _converter.Convert(_simpleCsvData);
        using var doc = JsonDocument.Parse(result);
        Assert.Equal(JsonValueKind.Array, doc.RootElement.ValueKind);
    }

    [Fact]
    public void Convert_DefaultOptions_CorrectRowCount()
    {
        var result = _converter.Convert(_simpleCsvData);
        using var doc = JsonDocument.Parse(result);
        Assert.Equal(3, doc.RootElement.GetArrayLength());
    }

    [Fact]
    public void Convert_DefaultOptions_StringValuesPreserved()
    {
        var result = _converter.Convert(_simpleCsvData);
        using var doc = JsonDocument.Parse(result);
        var name = doc.RootElement[0].GetProperty("Name").GetString();
        Assert.Equal("Alice", name);
    }

    // ---- ConvertValues ----

    [Fact]
    public void Convert_ConvertValuesTrue_IntegerParsed()
    {
        var opts = new Dictionary<string, object> { ["convertValues"] = true };
        var result = _converter.Convert(_typedCsvData, opts);
        using var doc = JsonDocument.Parse(result);
        var id = doc.RootElement[0].GetProperty("ID");
        Assert.Equal(JsonValueKind.Number, id.ValueKind);
        Assert.Equal(1, id.GetInt32());
    }

    [Fact]
    public void Convert_ConvertValuesTrue_BooleanParsed()
    {
        var opts = new Dictionary<string, object> { ["convertValues"] = true };
        var result = _converter.Convert(_typedCsvData, opts);
        using var doc = JsonDocument.Parse(result);
        var inStock = doc.RootElement[0].GetProperty("InStock");
        Assert.Equal(JsonValueKind.True, inStock.ValueKind);
    }

    [Fact]
    public void Convert_ConvertValuesFalse_AllStrings()
    {
        var opts = new Dictionary<string, object> { ["convertValues"] = false };
        var result = _converter.Convert(_typedCsvData, opts);
        using var doc = JsonDocument.Parse(result);
        var id = doc.RootElement[0].GetProperty("ID");
        Assert.Equal(JsonValueKind.String, id.ValueKind);
    }

    // ---- UseIndentation ----

    [Fact]
    public void Convert_UseIndentationFalse_ProducesMinifiedJson()
    {
        var opts = new Dictionary<string, object> { ["useIndentation"] = false };
        var result = _converter.Convert(_simpleCsvData, opts);
        Assert.DoesNotContain("\n", result);
    }

    [Fact]
    public void Convert_UseIndentationTrue_ContainsNewlines()
    {
        var opts = new Dictionary<string, object> { ["useIndentation"] = true };
        var result = _converter.Convert(_simpleCsvData, opts);
        Assert.Contains("\n", result); // Environment.NewLine always contains "\n"
    }

    // ---- IncludeRowNumbers ----

    [Fact]
    public void Convert_IncludeRowNumbersTrue_AddsRowNumberField()
    {
        var opts = new Dictionary<string, object> { ["includeRowNumbers"] = true };
        var result = _converter.Convert(_simpleCsvData, opts);
        using var doc = JsonDocument.Parse(result);
        Assert.True(doc.RootElement[0].TryGetProperty("_rowNumber", out var rn));
        Assert.Equal(1, rn.GetInt32());
    }

    // ---- PreserveEmptyValues ----

    [Fact]
    public void Convert_PreserveEmptyValuesFalse_OmitsEmptyFields()
    {
        var opts = new Dictionary<string, object> { ["preserveEmptyValues"] = false };
        var result = _converter.Convert(_typedCsvData, opts);
        using var doc = JsonDocument.Parse(result);
        Assert.False(doc.RootElement[1].TryGetProperty("Notes", out _));
    }

    [Fact]
    public void Convert_PreserveEmptyValuesTrue_KeepsEmptyFields()
    {
        var opts = new Dictionary<string, object> { ["preserveEmptyValues"] = true };
        var result = _converter.Convert(_typedCsvData, opts);
        using var doc = JsonDocument.Parse(result);
        Assert.True(doc.RootElement[1].TryGetProperty("Notes", out _));
    }

    // ---- GroupByColumn ----

    [Fact]
    public void Convert_GroupByColumn_ProducesObjectWithGroups()
    {
        var data = new CsvData
        {
            Headers = ["Department", "Name", "Salary"],
            Rows =
            [
                ["Engineering", "Alice", "90000"],
                ["Marketing", "Bob", "70000"],
                ["Engineering", "Carol", "85000"]
            ]
        };
        var opts = new Dictionary<string, object>
        {
            ["groupByColumn"] = true,
            ["groupByColumnName"] = "Department"
        };
        var result = _converter.Convert(data, opts);
        using var doc = JsonDocument.Parse(result);
        Assert.Equal(JsonValueKind.Object, doc.RootElement.ValueKind);
        Assert.True(doc.RootElement.TryGetProperty("Engineering", out _));
        Assert.True(doc.RootElement.TryGetProperty("Marketing", out _));
    }

    // ---- Nested objects ----

    [Fact]
    public void Convert_CreateNestedObjects_NestedPropertyCreated()
    {
        var data = new CsvData
        {
            Headers = ["Address.City", "Address.Zip", "Name"],
            Rows = [["London", "EC1", "Alice"]]
        };
        var opts = new Dictionary<string, object>
        {
            ["createNestedObjects"] = true,
            ["nestedSeparator"] = "."
        };
        var result = _converter.Convert(data, opts);
        using var doc = JsonDocument.Parse(result);
        var row = doc.RootElement[0];
        Assert.True(row.TryGetProperty("Address", out var addr));
        Assert.True(addr.TryGetProperty("City", out var city));
        Assert.Equal("London", city.GetString());
    }

    // ---- ConvertArrays ----

    [Fact]
    public void Convert_ConvertArraysTrue_SemicolonDelimitedBecomesArray()
    {
        var data = new CsvData
        {
            Headers = ["Name", "Tags"],
            Rows = [["Alice", "red;green;blue"]]
        };
        var opts = new Dictionary<string, object>
        {
            ["convertArrays"] = true,
            ["arrayDelimiter"] = ";"
        };
        var result = _converter.Convert(data, opts);
        using var doc = JsonDocument.Parse(result);
        var tags = doc.RootElement[0].GetProperty("Tags");
        Assert.Equal(JsonValueKind.Array, tags.ValueKind);
        Assert.Equal(3, tags.GetArrayLength());
    }

    // ---- Options object overload ----

    [Fact]
    public void Convert_WithJsonConversionOptions_UseIndentationFalse()
    {
        var result = _converter.Convert(_simpleCsvData,
            new Dictionary<string, object> { ["useIndentation"] = false });
        Assert.DoesNotContain("\n", result);
    }

    // ---- Empty rows ----

    [Fact]
    public void Convert_NoRows_ProducesEmptyJsonArray()
    {
        var data = new CsvData { Headers = ["A", "B"], Rows = [] };
        var result = _converter.Convert(data);
        using var doc = JsonDocument.Parse(result);
        Assert.Equal(JsonValueKind.Array, doc.RootElement.ValueKind);
        Assert.Equal(0, doc.RootElement.GetArrayLength());
    }
}
