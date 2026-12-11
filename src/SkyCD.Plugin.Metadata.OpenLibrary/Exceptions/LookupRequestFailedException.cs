using System;

namespace SkyCD.Plugin.Metadata.OpenLibrary.Exceptions;

public sealed class LookupRequestFailedException(string? sourceUrl, Exception innerException)
    : MetadataLookupException($"The source could not complete the metadata lookup. {innerException.GetType().Name}: {innerException.Message}", sourceUrl, innerException);
