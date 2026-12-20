using FileConversionLibrary.Interfaces;

namespace FileConversionLibrary.Writers;

/// <summary>
/// Writes PDF output atomically: a temporary file replaces the target only when complete.
/// Most callers should use <see cref="FileConverter"/>; this class is planned to become internal in 2.0.
/// </summary>
public class PdfFileWriter : IFileWriter<byte[]>, ICancellableFileWriter<byte[]>
{
    private readonly IExceptionHandler? _exceptionHandler;

    /// <summary>Creates the writer.</summary>
    /// <param name="exceptionHandler">Notified when writing fails, or <see langword="null"/>.</param>
    public PdfFileWriter(IExceptionHandler? exceptionHandler = null)
    {
        _exceptionHandler = exceptionHandler;
    }

    /// <inheritdoc/>
    public Task WriteAsync(string filePath, byte[] data, object? options = null) =>
        WriteCoreAsync(filePath, data, CancellationToken.None);

    Task ICancellableFileWriter<byte[]>.WriteAsync(string filePath, byte[] data, object? options,
        CancellationToken cancellationToken) =>
        WriteCoreAsync(filePath, data, cancellationToken);

    private async Task WriteCoreAsync(string filePath, byte[] data, CancellationToken cancellationToken)
    {
        try
        {
            await AtomicFile.WriteBytesAsync(filePath, data, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }
}
