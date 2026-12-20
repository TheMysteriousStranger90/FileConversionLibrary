using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Interfaces;

/// <summary>Converts CSV or XML streams to another format.</summary>
public interface IStreamConverter
{
    /// <summary>Converts <paramref name="input"/> and returns the result as a stream.</summary>
    /// <param name="input">The CSV or XML content; it is read once and left open.</param>
    /// <param name="options">Source and target formats plus the options of the target format.</param>
    /// <returns>A new <see cref="MemoryStream"/> with the result, positioned at the start.</returns>
    Task<Stream> ConvertAsync(Stream input, ConversionOptions options);
    /// <summary>Converts <paramref name="input"/> and returns the result as bytes (UTF-8 for text formats).</summary>
    /// <param name="input">The CSV or XML content; it is read once and left open.</param>
    /// <param name="options">Source and target formats plus the options of the target format.</param>
    /// <returns>The converted bytes.</returns>
    Task<byte[]> ConvertToBytesAsync(Stream input, ConversionOptions options);
    /// <summary>Converts <paramref name="input"/> to text (JSON, XML, YAML or CSV).</summary>
    /// <param name="input">The CSV or XML content; it is read once and left open.</param>
    /// <param name="options">Source and target formats plus the options of the target format.</param>
    /// <returns>The converted text.</returns>
    Task<string> ConvertToStringAsync(Stream input, ConversionOptions options);
}
