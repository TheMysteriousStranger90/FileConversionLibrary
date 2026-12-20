using FileConversionLibrary;
using FileConversionLibrary.Interfaces;
using Microsoft.Extensions.DependencyInjection.Extensions;

// Extension methods for IServiceCollection live in this namespace so they show up without an extra using,
// as recommended for library authors.
namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers FileConversionLibrary services in an <see cref="IServiceCollection"/>.</summary>
public static class FileConversionServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="FileConverter"/> as a singleton (it is stateless and safe to share across threads).
    /// If an <see cref="IExceptionHandler"/> is registered, the converter notifies it once per failed conversion.
    /// An existing <see cref="FileConverter"/> registration is kept, so calling this more than once is harmless.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The same <paramref name="services"/>, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddFileConverter(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(provider => new FileConverter(provider.GetService<IExceptionHandler>()));
        return services;
    }
}
