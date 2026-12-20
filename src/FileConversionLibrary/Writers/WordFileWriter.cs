using FileConversionLibrary.Interfaces;

namespace FileConversionLibrary.Writers;

public class WordFileWriter : IFileWriter<byte[]>, ICancellableFileWriter<byte[]>
{
    private readonly IExceptionHandler? _exceptionHandler;

    public WordFileWriter(IExceptionHandler? exceptionHandler = null)
    {
        _exceptionHandler = exceptionHandler;
    }

    public Task WriteAsync(string filePath, byte[] data, object? options = null) =>
        WriteCoreAsync(filePath, data, CancellationToken.None);

    Task ICancellableFileWriter<byte[]>.WriteAsync(string filePath, byte[] data, object? options,
        CancellationToken cancellationToken) =>
        WriteCoreAsync(filePath, data, cancellationToken);

    private async Task WriteCoreAsync(string filePath, byte[] data, CancellationToken cancellationToken)
    {
        try
        {
            if (!Path.GetExtension(filePath).Equals(".docx", StringComparison.OrdinalIgnoreCase) &&
                !Path.GetExtension(filePath).Equals(".doc", StringComparison.OrdinalIgnoreCase))
            {
                filePath = Path.ChangeExtension(filePath, ".docx");
            }

            await AtomicFile.WriteBytesAsync(filePath, data, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }
}
