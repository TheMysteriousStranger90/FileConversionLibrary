namespace FileConversionLibrary.Tests;

/// <summary>
/// Tests that redirect the process-wide <see cref="Console"/> writers run alone, after the parallel tests.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ConsoleRedirection
{
    public const string Name = "Console";
}
