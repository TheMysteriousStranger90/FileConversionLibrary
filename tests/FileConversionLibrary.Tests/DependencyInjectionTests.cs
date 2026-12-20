using FileConversionLibrary.Interfaces;
using FileConversionLibrary.Models;
using Microsoft.Extensions.DependencyInjection;

namespace FileConversionLibrary.Tests;

public sealed class DependencyInjectionTests
{
    private sealed class RecordingHandler : IExceptionHandler
    {
        public List<Exception> Received { get; } = [];

        public void Handle(Exception exception) => Received.Add(exception);
    }

    private static readonly CsvData Data = new() { Headers = ["a", "b"], Rows = [["1", "x"]] };

    [Fact]
    public void AddFileConverter_Resolve_ReturnsOneSharedInstance()
    {
        using var provider = new ServiceCollection().AddFileConverter().BuildServiceProvider();

        var first = provider.GetRequiredService<FileConverter>();
        var second = provider.GetRequiredService<FileConverter>();

        Assert.Same(first, second);
    }

    [Fact]
    public void AddFileConverter_ResolvedConverter_Converts()
    {
        using var provider = new ServiceCollection().AddFileConverter().BuildServiceProvider();

        var json = provider.GetRequiredService<FileConverter>().ConvertCsvToJson(Data);

        Assert.Contains("\"b\": \"x\"", json);
    }

    [Fact]
    public void AddFileConverter_WithRegisteredExceptionHandler_NotifiesIt()
    {
        var handler = new RecordingHandler();
        using var provider = new ServiceCollection()
            .AddSingleton<IExceptionHandler>(handler)
            .AddFileConverter()
            .BuildServiceProvider();
        var converter = provider.GetRequiredService<FileConverter>();

        Assert.Throws<ArgumentException>(() => converter.ConvertCsvToJson(new CsvData()));

        Assert.Single(handler.Received);
    }

    [Fact]
    public void AddFileConverter_WithoutExceptionHandler_StillResolves()
    {
        using var provider = new ServiceCollection().AddFileConverter().BuildServiceProvider();

        Assert.Throws<ArgumentException>(
            () => provider.GetRequiredService<FileConverter>().ConvertCsvToJson(new CsvData()));
    }

    [Fact]
    public void AddFileConverter_CalledTwice_RegistersOnce()
    {
        var services = new ServiceCollection();

        services.AddFileConverter().AddFileConverter();

        Assert.Single(services, d => d.ServiceType == typeof(FileConverter));
    }

    [Fact]
    public void AddFileConverter_ExistingRegistration_IsKept()
    {
        var own = new FileConverter();
        var services = new ServiceCollection().AddSingleton(own);

        using var provider = services.AddFileConverter().BuildServiceProvider();

        Assert.Same(own, provider.GetRequiredService<FileConverter>());
    }

    [Fact]
    public void AddFileConverter_NullServices_ThrowsArgumentNullException()
    {
        IServiceCollection services = null!;

        Assert.Throws<ArgumentNullException>(() => services.AddFileConverter());
    }
}
