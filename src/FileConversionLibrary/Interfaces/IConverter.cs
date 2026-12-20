namespace FileConversionLibrary.Interfaces;

/// <summary>Converts one data representation into another.</summary>
/// <typeparam name="TInput">The source data type.</typeparam>
/// <typeparam name="TOutput">The result type.</typeparam>
public interface IConverter<TInput, TOutput>
{
    /// <summary>Converts <paramref name="input"/>.</summary>
    /// <param name="input">The data to convert.</param>
    /// <param name="options">A converter-specific option bag, or <see langword="null"/> for the defaults.</param>
    /// <returns>The converted data.</returns>
    TOutput Convert(TInput input, object? options = null);
}
