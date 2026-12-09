using System;

namespace SkyCD.Plugin.Metadata.OpenLibrary.Parsing;

internal static class LookupText
{
    internal static bool Same(string? left, string? right) => !string.IsNullOrWhiteSpace(left) &&
        !string.IsNullOrWhiteSpace(right) && string.Equals(Normalize(left), Normalize(right),
            StringComparison.OrdinalIgnoreCase);

    internal static string Normalize(string value) => string.Join(' ',
        value.Normalize().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
