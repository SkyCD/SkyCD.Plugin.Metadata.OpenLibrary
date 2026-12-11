using System;

namespace SkyCD.Plugin.Metadata.OpenLibrary.Exceptions;

public abstract class MetadataLookupException(string message, string? sourceUrl, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string? SourceUrl { get; } = sourceUrl;
}
