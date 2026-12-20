namespace FileConversionLibrary.Interfaces;

/// <summary>
/// Cancellable counterpart of <see cref="IFileWriter{T}"/> for the library's own writers. It is internal because
/// adding a member to the public interface would break 1.x implementers; 2.0 folds it into the public interface.
/// </summary>
internal interface ICancellableFileWriter<T>
{
    Task WriteAsync(string filePath, T data, object? options, CancellationToken cancellationToken);
}
