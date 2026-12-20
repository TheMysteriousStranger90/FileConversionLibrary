namespace FileConversionLibrary.Interfaces;

/// <summary>
/// Cancellable counterpart of <see cref="IFileReader{T}"/> for the library's own readers. It is internal because
/// adding a member to the public interface would break 1.x implementers; 2.0 folds it into the public interface.
/// </summary>
internal interface ICancellableFileReader<T>
{
    Task<T> ReadAsync(string filePath, object? options, CancellationToken cancellationToken);
}
