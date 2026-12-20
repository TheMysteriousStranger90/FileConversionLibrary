using System.Globalization;

namespace FileConversionLibrary.Converters.Internal;

/// <summary>
/// "Generated" stamps are always UTC and culture-invariant, so the same input produces the same output on
/// any machine; a <see cref="TimeProvider"/> makes them testable.
/// </summary>
internal static class GeneratedTimestamp
{
    /// <summary>Machine-readable ISO 8601 UTC stamp for XML/YAML metadata, e.g. 2026-12-20T07:33:00Z.</summary>
    internal static string ForData(TimeProvider timeProvider) =>
        ValueParser.FormatIsoDate(timeProvider.GetUtcNow().UtcDateTime);

    /// <summary>Human-readable stamp for PDF and Word documents, e.g. "Generated on: 2026-12-20 07:33:00 UTC".</summary>
    internal static string ForDocument(TimeProvider timeProvider) =>
        "Generated on: " +
        timeProvider.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
        " UTC";
}
