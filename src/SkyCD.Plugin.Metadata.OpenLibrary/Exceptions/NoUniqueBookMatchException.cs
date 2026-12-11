namespace SkyCD.Plugin.Metadata.OpenLibrary.Exceptions;

public sealed class NoUniqueBookMatchException(string? sourceUrl)
    : MetadataLookupException("No unique book match.", sourceUrl);
