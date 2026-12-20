using FileConversionLibrary.Interfaces;

namespace FileConversionLibrary.Exceptions;

/// <summary>
/// Writes the message of every failure (and of its inner exception) to the console. Not used by default since 1.9;
/// pass it to the <see cref="FileConverter"/> constructor to get the 1.8 console output back.
/// </summary>
public class ConsoleExceptionHandler : IExceptionHandler
{
    /// <inheritdoc/>
    public void Handle(Exception exception)
    {
        Console.WriteLine($"Error: {exception.Message}");
        if (exception.InnerException != null)
        {
            Console.WriteLine($"Inner error: {exception.InnerException.Message}");
        }
    }
}
