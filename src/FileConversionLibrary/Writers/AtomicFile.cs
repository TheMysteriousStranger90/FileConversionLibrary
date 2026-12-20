using System.Text;

namespace FileConversionLibrary.Writers;

/// <summary>
/// Writes output through a temporary file in the target folder that replaces the target only once it is
/// complete, so a failed or cancelled conversion never leaves a truncated or half-written file behind.
/// </summary>
internal static class AtomicFile
{
    private static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false);

    internal static Task WriteTextAsync(string path, string text, CancellationToken cancellationToken) =>
        WriteTextAsync(path, text, Utf8WithoutBom, cancellationToken);

    internal static Task WriteTextAsync(string path, string text, Encoding encoding,
        CancellationToken cancellationToken) =>
        WriteAsync(path, async (stream, ct) =>
        {
            var preamble = encoding.GetPreamble();
            await stream.WriteAsync(preamble, ct).ConfigureAwait(false);
            await stream.WriteAsync(encoding.GetBytes(text), ct).ConfigureAwait(false);
        }, cancellationToken);

    internal static Task WriteBytesAsync(string path, byte[] bytes, CancellationToken cancellationToken) =>
        WriteAsync(path, (stream, ct) => stream.WriteAsync(bytes, ct).AsTask(), cancellationToken);

    internal static async Task WriteAsync(string path, Func<Stream, CancellationToken, Task> writeContent,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)!;
        var temporaryPath = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 4096, FileOptions.Asynchronous);
            await using (stream.ConfigureAwait(false))
            {
                await writeContent(stream, cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }
}
