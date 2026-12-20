using System.Text;
using FileConversionLibrary.Interfaces;

namespace FileConversionLibrary.Writers;

public class YamlFileWriter : IFileWriter<string>, ICancellableFileWriter<string>
{
    private readonly IExceptionHandler? _exceptionHandler;

    public YamlFileWriter(IExceptionHandler? exceptionHandler = null)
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
            if (!Path.GetExtension(filePath).Equals(".yaml", StringComparison.OrdinalIgnoreCase) &&
                !Path.GetExtension(filePath).Equals(".yml", StringComparison.OrdinalIgnoreCase))
            {
                filePath = Path.ChangeExtension(filePath, ".yaml");
            }

            data = CleanupYamlOutput(data);

            await AtomicFile.WriteTextAsync(filePath, data, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _exceptionHandler?.Handle(ex);
            throw;
        }
    }

    private static string CleanupYamlOutput(string yamlContent)
    {
        if (string.IsNullOrEmpty(yamlContent))
            return yamlContent;

        var lines = yamlContent.Split('\n');
        var result = new StringBuilder();

        int emptyLineCount = 0;
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                emptyLineCount++;
                if (emptyLineCount <= 2)
                {
                    result.AppendLine();
                }
            }
            else
            {
                emptyLineCount = 0;
                result.AppendLine(line);
            }
        }

        return result.ToString();
    }
}
