using FileConversionLibrary.Interfaces;

namespace FileConversionLibrary.Writers;

public class CsvFileWriter : IFileWriter<string>, ICancellableFileWriter<string>
{
    private readonly IExceptionHandler? _exceptionHandler;

    public CsvFileWriter(IExceptionHandler? exceptionHandler = null)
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
            if (!Path.GetExtension(filePath).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            {
                filePath = Path.ChangeExtension(filePath, ".csv");
            }

            await AtomicFile.WriteTextAsync(filePath, data, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }
}
