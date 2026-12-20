using FileConversionLibrary.Interfaces;

namespace FileConversionLibrary.Writers;

/// <summary>
/// Writes JSON output atomically: a temporary file replaces the target only when complete.
/// Most callers should use <see cref="FileConverter"/>; this class is planned to become internal in 2.0.
/// </summary>
public class JsonFileWriter : IFileWriter<string>, ICancellableFileWriter<string>
{
    private readonly IExceptionHandler? _exceptionHandler;

    /// <summary>Creates the writer.</summary>
    /// <param name="exceptionHandler">Notified when writing fails, or <see langword="null"/>.</param>
    public JsonFileWriter(IExceptionHandler? exceptionHandler = null)
    {
        _exceptionHandler = exceptionHandler;
    }

    /// <inheritdoc/>
    public Task WriteAsync(string filePath, string data, object? options = null) =>
        WriteCoreAsync(filePath, data, CancellationToken.None);

    Task ICancellableFileWriter<string>.WriteAsync(string filePath, string data, object? options,
        CancellationToken cancellationToken) =>
        WriteCoreAsync(filePath, data, cancellationToken);

    private async Task WriteCoreAsync(string filePath, string data, CancellationToken cancellationToken)
    {
        try
        {
            await AtomicFile.WriteTextAsync(filePath, data, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }
}
