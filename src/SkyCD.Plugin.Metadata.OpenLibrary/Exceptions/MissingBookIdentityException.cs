namespace SkyCD.Plugin.Metadata.OpenLibrary.Exceptions;

public sealed class MissingBookIdentityException()
    : MetadataLookupException("Missing ISBN or title and author.", null);
