namespace FileConversionLibrary.Exceptions;

/// <summary>
/// Thrown by the file-based <see cref="FileConverter"/> methods when reading, converting or writing fails;
/// the original error is the <see cref="Exception.InnerException"/>.
/// </summary>
public class FileConversionException : Exception
{
    /// <summary>Creates the exception with a message.</summary>
    /// <param name="message">What failed.</param>
    public FileConversionException(string message) : base(message)
    {
    }

    /// <summary>Creates the exception with a message and its cause.</summary>
    /// <param name="message">What failed.</param>
    /// <param name="innerException">The original error.</param>
    public FileConversionException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
