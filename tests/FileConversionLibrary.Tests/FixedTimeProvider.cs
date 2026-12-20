namespace FileConversionLibrary.Tests;

/// <summary>A clock that always reports the same instant, so "generated" stamps can be asserted exactly.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv");
}
