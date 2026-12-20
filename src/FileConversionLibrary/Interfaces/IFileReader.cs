namespace FileConversionLibrary.Interfaces;

/// <summary>Reads a file into a data model.</summary>
/// <typeparam name="T">The data model.</typeparam>
public interface IFileReader<T>
{
    /// <summary>Reads <paramref name="filePath"/>.</summary>
    /// <param name="filePath">Path of the file to read.</param>
    /// <param name="options">Reader-specific options, or <see langword="null"/>.</param>
    /// <returns>The parsed data.</returns>
    Task<T> ReadAsync(string filePath, object? options = null);
}
