namespace FileConversionLibrary.Interfaces;

/// <summary>
/// Receives every failed conversion (once per failure) before the exception reaches the caller, for logging or
/// telemetry. Register one in dependency injection or pass it to the <see cref="FileConverter"/> constructor.
/// </summary>
public interface IExceptionHandler
{
    /// <summary>Called with the exception of a failed conversion; the exception is rethrown afterwards.</summary>
    /// <param name="exception">The original error.</param>
    void Handle(Exception exception);
}
