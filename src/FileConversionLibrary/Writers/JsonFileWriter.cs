using FileConversionLibrary.Interfaces;

namespace FileConversionLibrary.Writers;

public class JsonFileWriter : IFileWriter<string>, ICancellableFileWriter<string>
{
    private readonly IExceptionHandler? _exceptionHandler;

    public JsonFileWriter(IExceptionHandler? exceptionHandler = null)
    {
        _exceptionHandler = exceptionHandler;
    }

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
