namespace FileConversionLibrary.Interfaces;

/// <summary>Writes converted data to a file.</summary>
/// <typeparam name="T"><see cref="string"/> for text formats, <c>byte[]</c> for binary formats.</typeparam>
public interface IFileWriter<T>
{
    /// <summary>Writes <paramref name="data"/> to <paramref name="filePath"/>.</summary>
    /// <param name="filePath">Path of the file to write.</param>
    /// <param name="data">The content.</param>
    /// <param name="options">Writer-specific options, or <see langword="null"/>.</param>
    /// <returns>A task that completes when the file is written.</returns>
    Task WriteAsync(string filePath, T data, object? options = null);
}
